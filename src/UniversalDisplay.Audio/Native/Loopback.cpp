#include <windows.h>
#include <audioclient.h>
#include <audioclientactivationparams.h>
#include <mmdeviceapi.h>
#include <wrl.h>

#include <algorithm>
#include <cstring>
#include <memory>
#include <new>
#include <utility>

namespace
{
using namespace Microsoft::WRL;

constexpr UINT32 SampleRate = 48000;
constexpr UINT32 BytesPerFrame = 4;
constexpr UINT32 MaximumChunkFrames = 4800;
constexpr DWORD ActivationTimeoutMs = 10000;
constexpr DWORD EndpointCheckMs = 1000;
using PcmCallback = BOOL (WINAPI*)(const BYTE*, int);

struct CloseKernelHandle
{
    void operator()(HANDLE handle) const noexcept { CloseHandle(handle); }
};

using KernelHandle = std::unique_ptr<void, CloseKernelHandle>;

bool StopRequested(HANDLE stop, HANDLE process) noexcept
{
    return WaitForSingleObject(stop, 0) == WAIT_OBJECT_0 ||
        (process && WaitForSingleObject(process, 0) == WAIT_OBJECT_0);
}

HRESULT WaitForReady(HANDLE ready, HANDLE stop, HANDLE process, DWORD timeout) noexcept
{
    const HANDLE handles[] = { stop, process ? process : ready, ready };
    const DWORD count = process ? 3 : 2;
    const DWORD result = WaitForMultipleObjects(count, handles, FALSE, timeout);
    if (result == WAIT_FAILED) return HRESULT_FROM_WIN32(GetLastError());
    if (result == WAIT_TIMEOUT) return HRESULT_FROM_WIN32(ERROR_TIMEOUT);
    return result == WAIT_OBJECT_0 + count - 1 ? S_OK : S_FALSE;
}

class ProcessActivation final : public RuntimeClass<RuntimeClassFlags<ClassicCom>, FtmBase,
    IActivateAudioInterfaceCompletionHandler>
{
public:
    ProcessActivation(DWORD processId, KernelHandle ready) noexcept : ready_(std::move(ready))
    {
        processParams_.ActivationType = AUDIOCLIENT_ACTIVATION_TYPE_PROCESS_LOOPBACK;
        processParams_.ProcessLoopbackParams.TargetProcessId = processId;
        processParams_.ProcessLoopbackParams.ProcessLoopbackMode = PROCESS_LOOPBACK_MODE_INCLUDE_TARGET_PROCESS_TREE;

        // The async completion handler owns the parameter storage and event even after a canceled wait.
        activationParams_.vt = VT_BLOB;
        activationParams_.blob.cbSize = sizeof(processParams_);
        activationParams_.blob.pBlobData = reinterpret_cast<BYTE*>(&processParams_);
    }

    STDMETHODIMP ActivateCompleted(IActivateAudioInterfaceAsyncOperation* operation) noexcept override
    {
        ComPtr<IUnknown> activated;
        HRESULT activationResult = E_UNEXPECTED;
        result_ = operation->GetActivateResult(&activationResult, activated.GetAddressOf());
        if (SUCCEEDED(result_)) result_ = activationResult;
        if (SUCCEEDED(result_)) result_ = activated ? activated.As(&client_) : E_NOINTERFACE;
        SetEvent(ready_.get());
        return S_OK;
    }

    PROPVARIANT* Params() noexcept { return &activationParams_; }
    HANDLE Ready() const noexcept { return ready_.get(); }

    HRESULT TakeClient(ComPtr<IAudioClient>& client) noexcept
    {
        client = std::move(client_);
        return result_;
    }

private:
    KernelHandle ready_;
    AUDIOCLIENT_ACTIVATION_PARAMS processParams_{};
    PROPVARIANT activationParams_{};
    ComPtr<IAudioClient> client_;
    HRESULT result_ = E_UNEXPECTED;
};

HRESULT ActivateProcess(DWORD processId, HANDLE process, HANDLE stop, ComPtr<IAudioClient>& client) noexcept
{
    KernelHandle ready(CreateEventW(nullptr, TRUE, FALSE, nullptr));
    if (!ready) return HRESULT_FROM_WIN32(GetLastError());
    auto handler = Make<ProcessActivation>(processId, std::move(ready));
    if (!handler) return E_OUTOFMEMORY;

    ComPtr<IActivateAudioInterfaceAsyncOperation> activation;
    HRESULT result = ActivateAudioInterfaceAsync(VIRTUAL_AUDIO_DEVICE_PROCESS_LOOPBACK, __uuidof(IAudioClient),
        handler->Params(), handler.Get(), activation.GetAddressOf());
    if (FAILED(result)) return result;
    result = WaitForReady(handler->Ready(), stop, process, ActivationTimeoutMs);
    return result == S_OK ? handler->TakeClient(client) : result;
}

HRESULT ActivateEndpoint(ComPtr<IAudioClient>& client) noexcept
{
    ComPtr<IMMDeviceEnumerator> enumerator;
    HRESULT result = CoCreateInstance(__uuidof(MMDeviceEnumerator), nullptr, CLSCTX_INPROC_SERVER,
        IID_PPV_ARGS(enumerator.GetAddressOf()));
    if (FAILED(result)) return result;

    ComPtr<IMMDevice> endpoint;
    result = enumerator->GetDefaultAudioEndpoint(eRender, eMultimedia, endpoint.GetAddressOf());
    if (FAILED(result)) return result;
    return endpoint->Activate(__uuidof(IAudioClient), CLSCTX_INPROC_SERVER, nullptr,
        reinterpret_cast<void**>(client.GetAddressOf()));
}

HRESULT DrainPackets(IAudioCaptureClient& capture, BYTE* packet, UINT32 capacity, HANDLE stop, HANDLE process,
    PcmCallback publish) noexcept
{
    while (!StopRequested(stop, process))
    {
        BYTE* data = nullptr;
        UINT32 frames = 0;
        DWORD flags = 0;
        HRESULT result = capture.GetBuffer(&data, &frames, &flags, nullptr, nullptr);
        if (FAILED(result)) return result;
        if (frames == 0) return S_OK;
        if (frames > capacity)
        {
            capture.ReleaseBuffer(0);
            return E_UNEXPECTED;
        }

        const auto length = static_cast<size_t>(frames) * BytesPerFrame;
        if (flags & AUDCLNT_BUFFERFLAGS_SILENT) std::memset(packet, 0, length);
        else std::memcpy(packet, data, length);
        result = capture.ReleaseBuffer(frames);
        if (FAILED(result)) return result;

        // Release the WASAPI buffer before running consumer code. A single engine packet may span multiple callbacks.
        for (UINT32 frame = 0; frame < frames;)
        {
            const UINT32 count = std::min(MaximumChunkFrames, frames - frame);
            if (StopRequested(stop, process) ||
                !publish(packet + static_cast<size_t>(frame) * BytesPerFrame, static_cast<int>(count * BytesPerFrame)))
                return S_FALSE;
            frame += count;
        }
    }
    return S_FALSE;
}

HRESULT ReadAudio(DWORD processId, HANDLE process, HANDLE stop, PcmCallback publish) noexcept
{
    KernelHandle ready(CreateEventW(nullptr, FALSE, FALSE, nullptr));
    if (!ready) return HRESULT_FROM_WIN32(GetLastError());

    ComPtr<IAudioClient> client;
    HRESULT result = process ? ActivateProcess(processId, process, stop, client) : ActivateEndpoint(client);
    if (result != S_OK || StopRequested(stop, process)) return result;

    const WAVEFORMATEX format{ WAVE_FORMAT_PCM, 2, SampleRate, SampleRate * BytesPerFrame, BytesPerFrame, 16, 0 };
    constexpr DWORD flags = AUDCLNT_STREAMFLAGS_LOOPBACK | AUDCLNT_STREAMFLAGS_EVENTCALLBACK |
        AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM | AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY;
    result = client->Initialize(AUDCLNT_SHAREMODE_SHARED, flags, 0, 0, &format, nullptr);
    if (FAILED(result)) return result;

    UINT32 bufferFrames = 0;
    result = client->GetBufferSize(&bufferFrames);
    if (FAILED(result)) return result;
    auto buffer = std::unique_ptr<BYTE[]>(new (std::nothrow) BYTE[static_cast<size_t>(bufferFrames) * BytesPerFrame]);
    if (!buffer) return E_OUTOFMEMORY;

    ComPtr<IAudioCaptureClient> capture;
    result = client->GetService(IID_PPV_ARGS(capture.GetAddressOf()));
    if (FAILED(result)) return result;
    result = client->SetEventHandle(ready.get());
    if (FAILED(result)) return result;
    if (StopRequested(stop, process)) return S_FALSE;
    result = client->Start();
    if (FAILED(result)) return result;

    for (;;)
    {
        // Recheck a quiet endpoint periodically so invalidation can surface even if it stops signaling.
        result = WaitForReady(ready.get(), stop, process, process ? INFINITE : EndpointCheckMs);
        if (result != S_OK && result != HRESULT_FROM_WIN32(ERROR_TIMEOUT)) break;
        result = DrainPackets(*capture.Get(), buffer.get(), bufferFrames, stop, process, publish);
        if (result != S_OK) break;
    }
    client->Stop();
    return result;
}
}

extern "C" __declspec(dllexport) HRESULT WINAPI RunLoopbackAudio(DWORD processId, HANDLE stopEvent, PcmCallback publish) noexcept
{
    KernelHandle process;
    if (processId != 0)
    {
        process.reset(OpenProcess(SYNCHRONIZE, FALSE, processId));
        if (!process) return HRESULT_FROM_WIN32(GetLastError());
    }
    if (StopRequested(stopEvent, process.get())) return S_FALSE;

    HRESULT result = CoInitializeEx(nullptr, COINIT_MULTITHREADED | COINIT_DISABLE_OLE1DDE);
    if (FAILED(result)) return result;
    result = ReadAudio(processId, process.get(), stopEvent, publish);
    CoUninitialize();
    return result;
}
