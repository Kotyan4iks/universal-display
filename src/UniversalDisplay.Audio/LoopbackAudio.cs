using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace UniversalDisplay.Audio;

public static class LoopbackAudio
{
    private const int MaximumPacketBytes = 19_200;
    private const int BytesPerFrame = 4;

    /// <summary>
    /// Streams stereo signed 16-bit little-endian PCM at 48 kHz from the selected process tree or default render endpoint.
    /// The callback runs synchronously on a capture worker and receives its own array. Process exit ends the stream.
    /// </summary>
    public static Task StreamAsync(int? processId, Action<byte[]> onPcm, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(onPcm);
        if (processId is <= 0) throw new ArgumentOutOfRangeException(nameof(processId));
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 15063) || RuntimeInformation.ProcessArchitecture != Architecture.X64)
            throw new PlatformNotSupportedException("Windows loopback requires an x64 Host on Windows 10 version 1703 or later.");
        if (processId.HasValue && !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 20348))
            throw new PlatformNotSupportedException("Process loopback requires Windows build 20348 or later.");

        return Task.Factory.StartNew(() => Stream(processId, onPcm, cancellationToken), cancellationToken,
            TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    private static void Stream(int? processId, Action<byte[]> onPcm, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var stop = new EventWaitHandle(false, EventResetMode.ManualReset);
        using var registration = token.UnsafeRegister(static (state, _) => ((EventWaitHandle)state!).Set(), stop);
        ExceptionDispatchInfo? callbackFailure = null;

        int Publish(nint bytes, int length)
        {
            if (token.IsCancellationRequested) return 0;
            try
            {
                if (length is <= 0 or > MaximumPacketBytes || length % BytesPerFrame != 0)
                    throw new InvalidDataException("Windows loopback returned an invalid PCM packet size.");
                var pcm = GC.AllocateUninitializedArray<byte>(length);
                Marshal.Copy(bytes, pcm, 0, length);
                onPcm(pcm);
                return 1;
            }
            catch (Exception error)
            {
                callbackFailure = ExceptionDispatchInfo.Capture(error);
                return 0;
            }
        }

        int result;
        try { result = RunLoopbackAudio(processId ?? 0, stop.SafeWaitHandle, Publish); }
        catch (Exception error) when (error is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
        {
            throw new InvalidOperationException("The Windows audio component could not load. Rebuild the Host with the MSVC x64 toolset.", error);
        }

        token.ThrowIfCancellationRequested();
        callbackFailure?.Throw();
        if (result < 0)
        {
            string source = processId is { } pid ? $"process {pid}" : "the default render endpoint";
            throw new InvalidOperationException($"Windows loopback for {source} failed (0x{result:X8}).",
                Marshal.GetExceptionForHR(result, new IntPtr(-1)));
        }
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int PcmCallback(nint bytes, int length);

    [DllImport("UniversalDisplay.Audio.Native.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.System32)]
    private static extern int RunLoopbackAudio(int processId, SafeWaitHandle stopEvent, PcmCallback publish);
}
