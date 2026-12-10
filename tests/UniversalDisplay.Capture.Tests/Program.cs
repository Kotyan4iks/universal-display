using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading.Channels;
using UniversalDisplay.Capture;

namespace UniversalDisplay.Capture.Tests;

internal static class Program
{
    private const int Width = 360;
    private const int Height = 240;
    private static readonly Color Green = Color.FromArgb(25, 190, 75);
    private static readonly Color Blue = Color.FromArgb(45, 80, 212);
    private static readonly Color Red = Color.FromArgb(207, 45, 70);
    private static readonly Color Yellow = Color.FromArgb(205, 178, 30);

    [STAThread]
    private static int Main(string[] args)
    {
        bool monitor = args is ["--monitor"];
        if (args.Length != 0 && !monitor)
        {
            Console.Error.WriteLine("Usage: UniversalDisplay.Capture.Tests [--monitor]");
            return 2;
        }

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        int exitCode = 1;
        using var application = new ApplicationContext();
        using var fixture = new FixtureWindow();
        if (monitor)
        {
            fixture.FormBorderStyle = FormBorderStyle.None;
            fixture.TopMost = true;
            fixture.Bounds = Screen.PrimaryScreen!.Bounds;
        }
        fixture.Show();
        fixture.BeginInvoke(async () =>
        {
            try
            {
                if (monitor) await CaptureMonitorAsync(fixture);
                else await CaptureWindowAsync(fixture);
                exitCode = 0;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error);
            }
            finally
            {
                application.ExitThread();
            }
        });
        Application.Run(application);
        return exitCode;
    }

    private static async Task CaptureWindowAsync(FixtureWindow fixture)
    {
        CaptureTarget target = WindowsCapture.EnumerateWindows().Single(item => item.Handle == fixture.Handle);
        Require(target.ProcessId == Environment.ProcessId && target.Title == fixture.Text && !target.Monitor,
            "The intended fixture window was not returned by enumeration.");

        await CheckCanceledCaptureAsync(target, fixture);
        await CheckCropAsync(target, fixture);

        using var stop = new CancellationTokenSource();
        var frames = new ObservedFrames();
        var stream = WindowsCapture.StreamAsync(target, Width, Height, 24, 85, frames.Add, stop.Token);
        try
        {
            using (var first = await frames.ReadColorAsync(Green, stream))
                Require(Near(first.GetPixel(10, Height / 2), Color.Black), "Tall window was not fitted with side bars.");
            Console.WriteLine("Window: selected handle, expected JPEG, and fit observed.");

            using var cover = new FixtureWindow { Text = "Universal Display occlusion fixture", TopMost = true };
            cover.Bounds = Rectangle.Inflate(fixture.Bounds, 12, 12);
            cover.BackColor = Red;
            cover.Show();
            cover.Activate();
            await Task.Delay(150);
            bool foregroundObserved = GetForegroundWindow() == cover.Handle;
            fixture.BackColor = Blue;
            using (await frames.ReadColorAsync(Blue, stream)) { }
            Console.WriteLine($"Window: new pixels observed while covered. Cover foreground: {foregroundObserved}.");
            cover.Hide();

            fixture.ClientSize = new Size(700, 360);
            fixture.BackColor = Red;
            using (var resized = await frames.ReadColorAsync(Red, stream))
            {
                Require(Near(resized.GetPixel(Width / 2, 5), Color.Black), "Wide window was not fitted with top bars.");
                Require(Near(resized.GetPixel(10, Height / 2), Red), "The resized frame carried stale side bars.");
            }
            Console.WriteLine("Window: resize updated pixels and fit without restarting the stream.");

            fixture.WindowState = FormWindowState.Minimized;
            await Task.Delay(250);
            int beforeMinimize = frames.Count;
            fixture.BackColor = Green;
            await Task.Delay(550);
            Require(!stream.IsCompleted && frames.Count == beforeMinimize, "Frames arrived after the window was minimized.");
            fixture.WindowState = FormWindowState.Normal;
            fixture.BackColor = Yellow;
            using (await frames.ReadColorAsync(Yellow, stream)) { }
            Console.WriteLine("Window: capture paused while minimized and resumed after restore.");

            fixture.Close();
            try
            {
                await stream.WaitAsync(TimeSpan.FromSeconds(7));
                throw new InvalidDataException("Closing the source did not report the capture closure.");
            }
            catch (InvalidOperationException failure) when (failure.Message.Contains("closed", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine("Window: source closure ended the stream with a diagnostic.");
            }
        }
        finally
        {
            stop.Cancel();
            await WaitForStopAsync(stream);
        }
    }

    private static async Task CheckCanceledCaptureAsync(CaptureTarget target, FixtureWindow fixture)
    {
        using var stop = new CancellationTokenSource();
        var frames = new ObservedFrames();
        var stream = WindowsCapture.StreamAsync(target, Width, Height, 24, 85, frames.Add, stop.Token);
        try
        {
            using (await frames.ReadColorAsync(Green, stream)) { }
            stop.Cancel();
            await WaitForStopAsync(stream);
            Require(stream.IsCanceled, "Cancellation did not produce a canceled capture task.");
            int stopped = frames.Count;
            fixture.BackColor = Blue;
            await Task.Delay(150);
            Require(stopped == frames.Count, "A canceled stream published another frame.");
            fixture.BackColor = Green;
            Console.WriteLine("Window: cancellation ended delivery.");
        }
        finally
        {
            stop.Cancel();
            await WaitForStopAsync(stream);
        }
    }

    private static async Task CaptureMonitorAsync(FixtureWindow fixture)
    {
        Require(fixture.Bounds == Screen.FromHandle(fixture.Handle).Bounds && fixture.TopMost && fixture.Visible,
            "The dedicated fixture must cover the selected monitor before capture starts.");
        var bounds = fixture.Bounds;
        Require(WindowFromPoint(new Point(bounds.Left + 4, bounds.Top + 4)) == fixture.Handle &&
            WindowFromPoint(new Point(bounds.Right - 5, bounds.Top + 4)) == fixture.Handle &&
            WindowFromPoint(new Point(bounds.Left + 4, bounds.Bottom - 5)) == fixture.Handle &&
            WindowFromPoint(new Point(bounds.Right - 5, bounds.Bottom - 5)) == fixture.Handle,
            "The test monitor must be covered by the dedicated fixture at every corner.");
        nint monitor = MonitorFromWindow(fixture.Handle, 0);
        CaptureTarget target = WindowsCapture.EnumerateMonitors().Single(item => item.Handle == monitor);
        Require(target.Monitor && target.ProcessId == 0, "The intended monitor was not returned by enumeration.");

        using var stop = new CancellationTokenSource();
        var frames = new ObservedFrames();
        var stream = WindowsCapture.StreamAsync(target, Width, Height, 24, 85, frames.Add, stop.Token);
        try
        {
            using (await frames.ReadColorAsync(Green, stream)) { }
            fixture.BackColor = Blue;
            using (await frames.ReadColorAsync(Blue, stream)) { }
            Console.WriteLine("Monitor: selected display delivered both full-screen fixture colors.");
        }
        finally
        {
            stop.Cancel();
            await WaitForStopAsync(stream);
        }
    }

    private static async Task CheckCropAsync(CaptureTarget target, FixtureWindow fixture)
    {
        using var right = new Panel { Dock = DockStyle.Right, BackColor = Blue, Width = fixture.ClientSize.Width / 2 };
        fixture.Controls.Add(right);
        using var stop = new CancellationTokenSource();
        var frames = new ObservedFrames();
        var options = new CaptureOptions(CaptureScale.Crop, IncludeCursor: false, new CaptureRegion(0.65, 0.2, 0.25, 0.6));
        var stream = WindowsCapture.StreamAsync(target, Width, Height, 24, 85, options, frames.Add, stop.Token);
        try
        {
            using var cropped = await frames.ReadColorAsync(Blue, stream);
            Require(Near(cropped.GetPixel(10, Height / 2), Blue) && Near(cropped.GetPixel(Width - 11, Height / 2), Blue),
                "The region did not fill the output with pixels from the selected half of the source.");
            Console.WriteLine("Window: normalized source region and centered fill observed.");
        }
        finally
        {
            stop.Cancel();
            await WaitForStopAsync(stream);
        }
    }

    private static async Task WaitForStopAsync(Task stream)
    {
        try { await stream.WaitAsync(TimeSpan.FromSeconds(7)); }
        catch (OperationCanceledException) when (stream.IsCanceled) { }
        catch (InvalidOperationException) when (stream.IsFaulted) { }
    }

    private static bool Near(Color actual, Color wanted) => Math.Abs(actual.R - wanted.R) <= 25 &&
        Math.Abs(actual.G - wanted.G) <= 25 && Math.Abs(actual.B - wanted.B) <= 25;

    private static void Require(bool expected, string message)
    {
        if (!expected) throw new InvalidDataException(message);
    }

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern nint MonitorFromWindow(nint window, uint flags);

    [DllImport("user32.dll")]
    private static extern nint WindowFromPoint(Point position);

    private sealed class FixtureWindow : Form
    {
        public FixtureWindow()
        {
            Text = "Universal Display capture fixture";
            StartPosition = FormStartPosition.Manual;
            Location = new Point(50, 80);
            ClientSize = new Size(350, 480);
            BackColor = Green;
        }
    }

    private sealed class ObservedFrames
    {
        private readonly Channel<byte[]> queue = Channel.CreateBounded<byte[]>(new BoundedChannelOptions(1)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleWriter = true
        });
        private int count;

        public int Count => Volatile.Read(ref count);

        public void Add(byte[] image)
        {
            Interlocked.Increment(ref count);
            queue.Writer.TryWrite(image);
        }

        public async Task<Bitmap> ReadColorAsync(Color color, Task stream)
        {
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(7));
            Color last = Color.Empty;
            try
            {
                while (true)
                {
                    var reading = queue.Reader.ReadAsync(deadline.Token).AsTask();
                    if (await Task.WhenAny(reading, stream) == stream)
                    {
                        await stream;
                        throw new InvalidDataException("Capture ended before the expected frame.");
                    }
                    using var bytes = new MemoryStream(await reading);
                    using var decoded = new Bitmap(bytes);
                    Require(decoded.RawFormat.Guid == ImageFormat.Jpeg.Guid, "Frame was not a JPEG.");
                    Require(decoded.Width == Width && decoded.Height == Height, "JPEG size did not match the requested size.");
                    last = decoded.GetPixel(Width / 2, Height / 2);
                    if (Near(last, color)) return new Bitmap(decoded);
                }
            }
            catch (OperationCanceledException) when (deadline.IsCancellationRequested)
            {
                throw new TimeoutException($"No matching frame arrived. Expected {color}, last center pixel {last}, total frames {Count}.");
            }
        }
    }
}
