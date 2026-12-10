using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace UniversalDisplay.Capture;

public sealed record CaptureTarget(nint Handle, string Title, int ProcessId, bool Monitor);

public enum CaptureScale
{
    Fit,
    Crop,
    Stretch
}

/// <summary>Source rectangle in fractions of the selected window or display, measured from its top left.</summary>
public readonly record struct CaptureRegion(double X, double Y, double Width, double Height);

public sealed record CaptureOptions(CaptureScale Scale = CaptureScale.Fit, bool IncludeCursor = true,
    CaptureRegion? Region = null);

public static class WindowsCapture
{
    private const int MaximumImageBytes = 8 * 1024 * 1024;
    private static readonly CaptureOptions DefaultOptions = new();
    private static readonly CaptureRegion FullRegion = new(0, 0, 1, 1);

    public static IReadOnlyList<CaptureTarget> EnumerateWindows() => CaptureTargets.EnumerateWindows();

    public static IReadOnlyList<CaptureTarget> EnumerateMonitors() => CaptureTargets.EnumerateMonitors();

    public static Task StreamAsync(CaptureTarget target, int width, int height, int framesPerSecond, int jpegQuality,
        Action<byte[]> onImage, CancellationToken cancellationToken) =>
        StreamAsync(target, width, height, framesPerSecond, jpegQuality, DefaultOptions, onImage, cancellationToken);

    /// <summary>Streams JPEG updates on a capture worker. The callback runs synchronously and receives its own byte array.</summary>
    public static Task StreamAsync(CaptureTarget target, int width, int height, int framesPerSecond, int jpegQuality,
        CaptureOptions options, Action<byte[]> onImage, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(onImage);
        if (target.Handle == 0 || (!target.Monitor && target.ProcessId <= 0))
            throw new ArgumentException("Select an available window or display.", nameof(target));
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(width, 4096);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(height, 4096);
        ArgumentOutOfRangeException.ThrowIfLessThan(framesPerSecond, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(framesPerSecond, 120);
        ArgumentOutOfRangeException.ThrowIfLessThan(jpegQuality, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(jpegQuality, 100);
        if (!Enum.IsDefined(options.Scale)) throw new ArgumentOutOfRangeException(nameof(options));
        var region = options.Region ?? FullRegion;
        if (!(region.X is >= 0 and < 1 && region.Y is >= 0 and < 1 && region.Width > 0 && region.Height > 0 &&
              region.X + region.Width <= 1 && region.Y + region.Height <= 1))
            throw new ArgumentException("The capture region must be a nonempty rectangle inside the source.", nameof(options));
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 18362) || RuntimeInformation.ProcessArchitecture != Architecture.X64)
            throw new PlatformNotSupportedException("Windows capture requires an x64 Host on Windows 10 version 1903 or later.");
        if (!options.IncludeCursor && !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
            throw new PlatformNotSupportedException("Hiding the captured cursor requires Windows 10 version 2004 or later.");

        var settings = new NativeSettings(width, height, framesPerSecond, jpegQuality,
            (int)options.Scale, options.IncludeCursor ? 1 : 0, region.X, region.Y, region.Width, region.Height);
        return Task.Factory.StartNew(() => Stream(target, settings, onImage, cancellationToken), cancellationToken,
            TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    private static void Stream(CaptureTarget target, NativeSettings settings, Action<byte[]> onImage, CancellationToken token)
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
                if (length is < 4 or > MaximumImageBytes)
                    throw new InvalidDataException("The captured JPEG exceeds the supported image size.");
                var image = GC.AllocateUninitializedArray<byte>(length);
                Marshal.Copy(bytes, image, 0, length);
                onImage(image);
                return 1;
            }
            catch (Exception error)
            {
                callbackFailure = ExceptionDispatchInfo.Capture(error);
                return 0;
            }
        }

        var detail = new StringBuilder(512);
        int result;
        try
        {
            result = RunCapture(target.Handle, target.Monitor ? 1 : 0, target.ProcessId,
                settings, stop.SafeWaitHandle, Publish, detail, detail.Capacity);
        }
        catch (Exception error) when (error is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
        {
            throw new InvalidOperationException("The Windows capture component could not load. Rebuild the Host with the MSVC x64 toolset.", error);
        }

        token.ThrowIfCancellationRequested();
        callbackFailure?.Throw();
        if (result < 0)
            throw new InvalidOperationException(detail.Length == 0 ? $"Windows capture failed (0x{result:X8})." : detail.ToString());
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct NativeSettings(int Width, int Height, int FramesPerSecond, int Quality,
        int Scale, int IncludeCursor, double X, double Y, double RegionWidth, double RegionHeight);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int FrameCallback(nint bytes, int length);

    [DllImport("UniversalDisplay.Capture.Native.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.System32)]
    private static extern int RunCapture(nint target, int monitor, int expectedProcess, in NativeSettings settings,
        SafeWaitHandle stopEvent, FrameCallback publish, [Out] StringBuilder error, int errorCapacity);
}
