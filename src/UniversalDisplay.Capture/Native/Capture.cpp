#include <Windows.h>
#include <d3d11_4.h>
#include <strsafe.h>
#include <windows.graphics.capture.interop.h>
#include <windows.graphics.directx.direct3d11.interop.h>
#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.Graphics.Capture.h>
#include <winrt/Windows.Graphics.DirectX.Direct3D11.h>
#include <algorithm>
#include <chrono>
#include <cmath>
#include <memory>
#include "CaptureSettings.h"
#include "JpegEncoder.h"

namespace
{
    using winrt::Windows::Graphics::SizeInt32;
    using namespace winrt::Windows::Graphics::Capture;
    using winrt::Windows::Graphics::DirectX::DirectXPixelFormat;
    using winrt::Windows::Graphics::DirectX::Direct3D11::IDirect3DDevice;
    using Windows::Graphics::DirectX::Direct3D11::IDirect3DDxgiInterfaceAccess;
    using Clock = std::chrono::steady_clock;
    using FrameCallback = int (WINAPI*)(BYTE const*, int);

    constexpr auto CapturePixelFormat = DirectXPixelFormat::B8G8R8A8UIntNormalized;
    constexpr int FramePoolSlots = 2;
    constexpr int MaximumImageBytes = 8 * 1024 * 1024;

    struct Apartment
    {
        Apartment() { winrt::init_apartment(winrt::apartment_type::multi_threaded); }
        ~Apartment() { winrt::uninit_apartment(); }
    };

    template <typename T>
    struct CloseOnExit
    {
        T const& item;
        ~CloseOnExit()
        {
            try { item.Close(); }
            catch (...) { }
        }
    };

    winrt::handle MakeEvent(BOOL manualReset)
    {
        winrt::handle event{CreateEventW(nullptr, manualReset, FALSE, nullptr)};
        if (!event) winrt::throw_last_error();
        return event;
    }

    struct Signals
    {
        winrt::handle closed = MakeEvent(TRUE);
        winrt::handle frameReady = MakeEvent(FALSE);
    };

    struct MappedTexture
    {
        ID3D11DeviceContext* context;
        ID3D11Texture2D* texture;
        D3D11_MAPPED_SUBRESOURCE mapped{};

        MappedTexture(ID3D11DeviceContext* sourceContext, ID3D11Texture2D* sourceTexture)
            : context(sourceContext), texture(sourceTexture)
        {
            winrt::check_hresult(context->Map(texture, 0, D3D11_MAP_READ, 0, &mapped));
        }

        ~MappedTexture() { context->Unmap(texture, 0); }
        MappedTexture(MappedTexture const&) = delete;
        MappedTexture& operator=(MappedTexture const&) = delete;
    };

    struct GlobalBuffer
    {
        HGLOBAL handle;
        BYTE const* bytes;

        explicit GlobalBuffer(IStream* stream) : handle(nullptr), bytes(nullptr)
        {
            winrt::check_hresult(GetHGlobalFromStream(stream, &handle));
            bytes = static_cast<BYTE const*>(GlobalLock(handle));
            if (!bytes) winrt::throw_last_error();
        }

        ~GlobalBuffer() { GlobalUnlock(handle); }
        GlobalBuffer(GlobalBuffer const&) = delete;
        GlobalBuffer& operator=(GlobalBuffer const&) = delete;
    };

    bool IsTargetPresent(HANDLE target, bool monitor, DWORD expectedProcess)
    {
        if (monitor)
        {
            MONITORINFO information{sizeof(MONITORINFO)};
            return GetMonitorInfoW(static_cast<HMONITOR>(target), &information) != FALSE;
        }
        DWORD process = 0;
        return GetWindowThreadProcessId(static_cast<HWND>(target), &process) != 0 && process == expectedProcess;
    }

    void CheckTargetPresent(HANDLE target, bool monitor, DWORD expectedProcess)
    {
        if (!IsTargetPresent(target, monitor, expectedProcess))
            throw winrt::hresult_error(RO_E_CLOSED, L"The selected window or display closed.");
    }

    bool CaptureCanContinue(DWORD waitResult)
    {
        if (waitResult == WAIT_OBJECT_0) return false;
        if (waitResult == WAIT_OBJECT_0 + 1)
            throw winrt::hresult_error(RO_E_CLOSED, L"The selected window or display closed.");
        if (waitResult == WAIT_FAILED) winrt::throw_last_error();
        return true;
    }

    bool WaitForFrame(HANDLE stop, Signals const& signals, Clock::time_point earliest,
        HANDLE target, bool monitor, DWORD expectedProcess)
    {
        HANDLE events[] = {stop, signals.closed.get(), signals.frameReady.get()};
        auto delay = std::chrono::ceil<std::chrono::milliseconds>(earliest - Clock::now());
        if (delay.count() > 0 && !CaptureCanContinue(WaitForMultipleObjects(2, events, FALSE, static_cast<DWORD>(delay.count()))))
            return false;
        for (;;)
        {
            DWORD result = WaitForMultipleObjects(3, events, FALSE, 500);
            if (result != WAIT_TIMEOUT) return CaptureCanContinue(result);
            // Some window lifecycles stop producing frames before WGC delivers its Closed event.
            CheckTargetPresent(target, monitor, expectedProcess);
        }
    }

    GraphicsCaptureItem CreateItem(HANDLE target, bool monitor, DWORD expectedProcess)
    {
        auto factory = winrt::get_activation_factory<GraphicsCaptureItem, IGraphicsCaptureItemInterop>();
        GraphicsCaptureItem item{nullptr};
        if (monitor)
        {
            if (!IsTargetPresent(target, monitor, expectedProcess))
                throw winrt::hresult_error(E_INVALIDARG, L"The selected display is no longer active.");
            winrt::check_hresult(factory->CreateForMonitor(static_cast<HMONITOR>(target),
                winrt::guid_of<GraphicsCaptureItem>(), winrt::put_abi(item)));
        }
        else
        {
            HWND window = static_cast<HWND>(target);
            if (!IsTargetPresent(target, monitor, expectedProcess) || !IsWindowVisible(window))
                throw winrt::hresult_error(E_INVALIDARG, L"The selected window is no longer available. Refresh the window list.");
            winrt::check_hresult(factory->CreateForWindow(window, winrt::guid_of<GraphicsCaptureItem>(), winrt::put_abi(item)));
        }
        return item;
    }

    void CheckSourceSize(SizeInt32 size)
    {
        if (size.Width <= 0 || size.Height <= 0)
            throw winrt::hresult_error(E_INVALIDARG, L"The capture source has no visible size. Restore the window or display.");
        if (size.Width > D3D11_REQ_TEXTURE2D_U_OR_V_DIMENSION || size.Height > D3D11_REQ_TEXTURE2D_U_OR_V_DIMENSION ||
            static_cast<int64_t>(size.Width) * size.Height > 64'000'000)
            throw winrt::hresult_error(E_INVALIDARG, L"The capture source exceeds the supported texture size.");
    }

    D3D11_BOX ReadbackArea(SizeInt32 size, CaptureSettings const& settings)
    {
        auto left = std::min(static_cast<UINT>(size.Width - 1), static_cast<UINT>(std::floor(settings.x * size.Width)));
        auto top = std::min(static_cast<UINT>(size.Height - 1), static_cast<UINT>(std::floor(settings.y * size.Height)));
        auto right = std::min(static_cast<UINT>(size.Width),
            static_cast<UINT>(std::ceil((settings.x + settings.regionWidth) * size.Width)));
        auto bottom = std::min(static_cast<UINT>(size.Height),
            static_cast<UINT>(std::ceil((settings.y + settings.regionHeight) * size.Height)));
        right = std::max(right, left + 1);
        bottom = std::max(bottom, top + 1);
        if (settings.scale == CaptureScale::Crop)
        {
            UINT width = right - left;
            UINT height = bottom - top;
            double targetAspect = double(settings.width) / settings.height;
            UINT cropWidth = std::clamp(static_cast<UINT>(std::lround(height * targetAspect)), 1u, width);
            UINT cropHeight = std::clamp(static_cast<UINT>(std::lround(width / targetAspect)), 1u, height);
            left += (width - cropWidth) / 2;
            top += (height - cropHeight) / 2;
            right = left + cropWidth;
            bottom = top + cropHeight;
        }
        return {left, top, 0, right, bottom, 1};
    }

    winrt::com_ptr<ID3D11Texture2D> CreateReadbackTexture(ID3D11Device* device, D3D11_BOX const& region)
    {
        D3D11_TEXTURE2D_DESC description{};
        description.Width = region.right - region.left;
        description.Height = region.bottom - region.top;
        description.MipLevels = description.ArraySize = 1;
        description.Format = DXGI_FORMAT_B8G8R8A8_UNORM;
        description.SampleDesc.Count = 1;
        description.Usage = D3D11_USAGE_STAGING;
        description.CPUAccessFlags = D3D11_CPU_ACCESS_READ;
        winrt::com_ptr<ID3D11Texture2D> texture;
        winrt::check_hresult(device->CreateTexture2D(&description, nullptr, texture.put()));
        return texture;
    }

    bool PublishJpeg(IStream* stream, FrameCallback publish)
    {
        STATSTG statistics{};
        winrt::check_hresult(stream->Stat(&statistics, STATFLAG_NONAME));
        if (statistics.cbSize.QuadPart < 4 || statistics.cbSize.QuadPart > MaximumImageBytes)
            throw winrt::hresult_error(E_FAIL, L"The JPEG exceeds the image limit. Lower the output size or quality.");
        GlobalBuffer buffer(stream);
        return publish(buffer.bytes, static_cast<int>(statistics.cbSize.QuadPart)) != 0;
    }

    void StartSession(GraphicsCaptureSession const& session, CaptureSettings const& settings)
    {
        if (!settings.includeCursor) session.IsCursorCaptureEnabled(false);
        session.StartCapture();
    }

    void Capture(HANDLE target, bool monitor, DWORD expectedProcess, CaptureSettings const& settings,
        HANDLE stop, FrameCallback publish, wchar_t const*& operation)
    {
        Apartment apartment;
        if (!GraphicsCaptureSession::IsSupported())
            throw winrt::hresult_error(E_NOTIMPL, L"The current Windows session or graphics hardware does not support Windows Graphics Capture.");

        operation = L"Selecting the Windows capture source failed";
        auto item = CreateItem(target, monitor, expectedProcess);
        auto signals = std::make_shared<Signals>();
        auto closedRevoker = item.Closed(winrt::auto_revoke, [signals](auto const&, auto const&)
        {
            SetEvent(signals->closed.get());
        });
        SizeInt32 poolSize = item.Size();
        CheckSourceSize(poolSize);

        operation = L"Creating the Direct3D capture device failed";
        winrt::com_ptr<ID3D11Device> device;
        winrt::com_ptr<ID3D11DeviceContext> context;
        winrt::check_hresult(D3D11CreateDevice(nullptr, D3D_DRIVER_TYPE_HARDWARE, nullptr, D3D11_CREATE_DEVICE_BGRA_SUPPORT,
            nullptr, 0, D3D11_SDK_VERSION, device.put(), nullptr, context.put()));
        context.as<ID3D11Multithread>()->SetMultithreadProtected(TRUE);
        auto dxgiDevice = device.as<IDXGIDevice>();
        winrt::com_ptr<::IInspectable> inspectable;
        winrt::check_hresult(CreateDirect3D11DeviceFromDXGIDevice(dxgiDevice.get(), inspectable.put()));
        auto graphicsDevice = inspectable.as<IDirect3DDevice>();

        operation = L"Starting the Windows capture session failed";
        auto pool = Direct3D11CaptureFramePool::CreateFreeThreaded(graphicsDevice, CapturePixelFormat, FramePoolSlots, poolSize);
        CloseOnExit poolCleanup{pool};
        auto session = pool.CreateCaptureSession(item);
        CloseOnExit sessionCleanup{session};
        auto watchFrames = [&signals](Direct3D11CaptureFramePool const& source)
        {
            return source.FrameArrived(winrt::auto_revoke, [signals](auto const&, auto const&)
            {
                SetEvent(signals->frameReady.get());
            });
        };
        auto frameRevoker = watchFrames(pool);
        StartSession(session, settings);

        operation = L"Creating the Windows JPEG encoder failed";
        JpegEncoder encoder(settings);
        D3D11_BOX region = ReadbackArea(poolSize, settings);
        auto readback = CreateReadbackTexture(device.get(), region);
        auto period = std::chrono::ceil<Clock::duration>(std::chrono::duration<double>(1.0 / settings.framesPerSecond));
        auto earliest = Clock::now();

        operation = L"Reading the captured pixels failed";
        while (WaitForFrame(stop, *signals, earliest, target, monitor, expectedProcess))
        {
            auto frame = pool.TryGetNextFrame();
            if (auto newer = pool.TryGetNextFrame())
            {
                if (frame) frame.Close();
                frame = std::move(newer);
            }
            if (!frame) continue;

            auto size = frame.ContentSize();
            if ((!monitor && IsIconic(static_cast<HWND>(target))) || size.Width <= 0 || size.Height <= 0)
            {
                frame.Close();
                continue;
            }
            if (size.Width != poolSize.Width || size.Height != poolSize.Height)
            {
                frame.Close();
                CheckSourceSize(size);
                // A fresh capture session delivers the resized source even when it stays static.
                operation = L"Reopening the capture source after a resize failed";
                frameRevoker.revoke();
                session.Close();
                pool.Close();
                pool = Direct3D11CaptureFramePool::CreateFreeThreaded(graphicsDevice, CapturePixelFormat, FramePoolSlots, size);
                session = pool.CreateCaptureSession(item);
                frameRevoker = watchFrames(pool);
                StartSession(session, settings);
                poolSize = size;
                region = ReadbackArea(poolSize, settings);
                readback = CreateReadbackTexture(device.get(), region);
                operation = L"Reading the captured pixels failed";
                continue;
            }

            winrt::com_ptr<ID3D11Texture2D> capturedTexture;
            auto access = frame.Surface().as<IDirect3DDxgiInterfaceAccess>();
            winrt::check_hresult(access->GetInterface(IID_PPV_ARGS(capturedTexture.put())));
            context->CopySubresourceRegion(readback.get(), 0, 0, 0, 0, capturedTexture.get(), 0, &region);
            frame.Close();

            operation = L"Encoding the captured JPEG failed";
            winrt::com_ptr<IStream> jpeg;
            {
                MappedTexture pixels(context.get(), readback.get());
                jpeg = encoder.Encode(region.right - region.left, region.bottom - region.top,
                    pixels.mapped.RowPitch, static_cast<BYTE*>(pixels.mapped.pData));
            }
            HANDLE closeEvents[] = {stop, signals->closed.get()};
            if (!CaptureCanContinue(WaitForMultipleObjects(2, closeEvents, FALSE, 0))) return;
            CheckTargetPresent(target, monitor, expectedProcess);
            if (!monitor && IsIconic(static_cast<HWND>(target))) continue;
            earliest = Clock::now() + period;
            if (!PublishJpeg(jpeg.get(), publish)) return;
            operation = L"Reading the captured pixels failed";
        }
    }

    void WriteError(wchar_t* buffer, int capacity, wchar_t const* operation, wchar_t const* detail, HRESULT result)
    {
        if (buffer && capacity > 0)
            StringCchPrintfW(buffer, static_cast<size_t>(capacity), L"%ls. %ls (0x%08lX)", operation, detail,
                static_cast<unsigned long>(result));
    }
}

extern "C" __declspec(dllexport) HRESULT WINAPI RunCapture(HANDLE target, int monitor, DWORD expectedProcess,
    CaptureSettings const* settings, HANDLE stop, FrameCallback publish, wchar_t* error, int errorCapacity) noexcept
{
    wchar_t const* operation = L"Initializing Windows Graphics Capture failed";
    try
    {
        if (!target || !settings || !stop || !publish)
            throw winrt::hresult_invalid_argument(L"Invalid capture settings or target.");
        Capture(target, monitor != 0, expectedProcess, *settings, stop, publish, operation);
        return S_OK;
    }
    catch (winrt::hresult_error const& failure)
    {
        if (failure.code() == RO_E_CLOSED) operation = L"Windows capture ended";
        WriteError(error, errorCapacity, operation, failure.message().c_str(), failure.code());
        return failure.code();
    }
    catch (std::bad_alloc const&)
    {
        WriteError(error, errorCapacity, operation, L"The capture worker ran out of memory.", E_OUTOFMEMORY);
        return E_OUTOFMEMORY;
    }
    catch (...)
    {
        WriteError(error, errorCapacity, operation, L"The capture worker stopped unexpectedly.", E_FAIL);
        return E_FAIL;
    }
}
