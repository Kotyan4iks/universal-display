using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using UniversalDisplay.Media;
using MediaPlayer = UniversalDisplay.Media.MediaPlayer;

if (args.Length == 0)
    throw new ArgumentException("Pass the full path to ffmpeg.exe as the first argument.");
var fixtureEncoder = Path.GetFullPath(args[0]);
Environment.SetEnvironmentVariable("UNIVERSAL_DISPLAY_FFMPEG", fixtureEncoder);

var fixtureDirectory = Path.Combine(Path.GetTempPath(), "UniversalDisplayMediaTests", Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(fixtureDirectory);
try
{
    WriteFrame(Path.Combine(fixtureDirectory, "frame0.ppm"), [230, 15, 20]);
    WriteFrame(Path.Combine(fixtureDirectory, "frame1.ppm"), [10, 25, 235]);
    var gif = await GenerateAsync("motion.gif", "-f", "gif");
    var apng = await GenerateAsync("motion.apng", "-f", "apng");
    var animatedPng = Path.Combine(fixtureDirectory, "motion.png");
    File.Copy(apng, animatedPng);
    var staticPng = await GenerateAsync("still.png", "-frames:v", "1", "-f", "image2");
    Require(MediaPlayer.Supports(animatedPng), "APNG is recognized with a .png filename");
    Require(!MediaPlayer.Supports(staticPng), "ordinary PNG stays in the still-image path");
    Require(!MediaPlayer.Supports("content.txt"), "unsupported source is declined");

    await CheckSvgAsync(fixtureDirectory, staticPng);
    await CheckAnimationAsync(gif, "GIF");
    await CheckAnimationAsync(animatedPng, "APNG");
    if (!args.Contains("--skip-webp", StringComparer.Ordinal))
    {
        var webp = await GenerateAsync("motion.webp", "-c:v", "libwebp_anim", "-lossless", "1");
        await CheckAnimationAsync(webp, "animated WebP");
    }

    await CheckPauseLoopAndCancellationAsync(gif);
    var movie = await GenerateAsync("motion.mp4", "-c:v", "mpeg4", "-c:a", "aac", "-b:a", "96k",
        "-shortest", "-movflags", "+faststart");
    await CheckVideoAsync(movie);

    var invalid = Path.Combine(fixtureDirectory, "not-a-video.mp4");
    File.Copy(gif, invalid);
    await RequireThrowsAsync<InvalidDataException>(() => MediaPlayer.PlayAsync(invalid, new(64, 48),
        new() { Loop = false }, _ => throw new Exception("Mislabeled GIF produced a video frame"), null,
        new CancellationTokenSource(TimeSpan.FromSeconds(10)).Token));
    Console.WriteLine("PASS  Mislabeled input is declined");

    if (!args.Contains("--skip-swf", StringComparer.Ordinal))
    {
        var moviePath = Path.Combine(fixtureDirectory, "motion.swf");
        SwfFixture.Write(moviePath);
        Require(MediaPlayer.Supports(moviePath), "Flash is recognized as a host-rendered file");
        Console.WriteLine($"Timeline SWF SHA-256 {Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(moviePath)))}");
        await CheckAnimationAsync(moviePath, "isolated offscreen SWF");
        await CheckPauseLoopAndCancellationAsync(moviePath);
        var compressed = Path.Combine(fixtureDirectory, "compressed.swf");
        CompressFlash(moviePath, compressed);
        await CheckAnimationAsync(compressed, "zlib-compressed SWF");
        var interactive = Path.Combine(fixtureDirectory, "button.swf");
        SwfFixture.Write(interactive, interactive: true);
        Console.WriteLine($"Interactive SWF SHA-256 {Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(interactive)))}");
        await CheckFlashPointerAsync(interactive);
    }
}
finally
{
    Directory.Delete(fixtureDirectory, recursive: true);
}

async Task<string> GenerateAsync(string name, params string[] arguments)
{
    var start = new ProcessStartInfo(fixtureEncoder)
    {
        UseShellExecute = false,
        CreateNoWindow = true,
        RedirectStandardError = true,
        WorkingDirectory = fixtureDirectory
    };
    foreach (var arg in new[] { "-nostdin", "-y", "-hide_banner", "-loglevel", "error", "-filter_threads", "1",
        "-framerate", "3", "-i", "frame%d.ppm" })
        start.ArgumentList.Add(arg);
    if (name.EndsWith(".mp4", StringComparison.Ordinal))
    {
        foreach (var arg in new[] { "-f", "lavfi", "-i", "sine=f=440:r=48000:d=0.67", "-map", "0:v", "-map", "1:a" })
            start.ArgumentList.Add(arg);
    }
    foreach (var arg in arguments)
        start.ArgumentList.Add(arg);
    start.ArgumentList.Add("-threads");
    start.ArgumentList.Add("1");
    start.ArgumentList.Add(name);

    using var process = Process.Start(start) ?? throw new Exception("Could not start fixture encoder.");
    var error = process.StandardError.ReadToEndAsync();
    await process.WaitForExitAsync();
    Require(process.ExitCode == 0, $"fixture encoding for {name} succeeds: {await error}");
    return Path.Combine(fixtureDirectory, name);
}

static void WriteFrame(string path, byte[] rgb)
{
    using var stream = File.Create(path);
    stream.Write(Encoding.ASCII.GetBytes("P6\n16 12\n255\n"));
    for (var index = 0; index < 16 * 12; index++)
        stream.Write(rgb);
}

static void CompressFlash(string input, string output)
{
    var bytes = File.ReadAllBytes(input);
    bytes[0] = (byte)'C';
    using var file = File.Create(output);
    file.Write(bytes.AsSpan(0, 8));
    using var compressor = new ZLibStream(file, CompressionLevel.SmallestSize);
    compressor.Write(bytes.AsSpan(8));
}

static async Task CheckAnimationAsync(string path, string format)
{
    using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
    var colors = new List<string>();
    await MediaPlayer.PlayAsync(path, new(65, 49, 80, 12), new() { Loop = false },
        image => colors.Add(CenterColor(image, 65, 49)), null, deadline.Token);
    Require(colors.Count >= 2 && colors[0] == "red" && colors[^1] == "blue",
        $"{format} produced red then blue JPEG frames (received {string.Join(", ", colors)})");
    Console.WriteLine($"PASS  {format} changes frames");
}

static async Task CheckPauseLoopAndCancellationAsync(string path)
{
    using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
    var controls = new MediaControls();
    var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var looped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var colors = new ConcurrentQueue<string>();
    var seenBlue = false;
    var wraps = 0;
    var playback = MediaPlayer.PlayAsync(path, new(64, 48, 80, 12), controls, image =>
    {
        var color = CenterColor(image, 64, 48);
        colors.Enqueue(color);
        if (ready.Task.IsCompleted == false)
        {
            controls.IsPaused = true;
            ready.SetResult();
        }
        if (color == "blue")
            seenBlue = true;
        if (seenBlue && color == "red")
        {
            seenBlue = false;
            if (++wraps == 2)
                looped.TrySetResult();
        }
    }, null, deadline.Token);
    await ready.Task.WaitAsync(deadline.Token);
    await Task.Delay(TimeSpan.FromMilliseconds(380), deadline.Token);
    Require(colors.Count == 1, "pause retains the current frame");
    controls.Speed = 2;
    controls.IsPaused = false;
    await looped.Task.WaitAsync(deadline.Token);
    deadline.Cancel();
    await RequireThrowsAsync<OperationCanceledException>(() => playback);
    var delivered = colors.Count;
    await Task.Delay(100);
    Require(delivered == colors.Count, "cancellation ends frame delivery");
    Console.WriteLine($"PASS  {Path.GetExtension(path)} pause, resume, two loop boundaries, and cancellation");
}

static async Task CheckVideoAsync(string path)
{
    using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
    var colors = new List<string>();
    var audio = new List<byte[]>();
    await MediaPlayer.PlayAsync(path, new(64, 48, 80, 12), new() { Loop = false },
        image => colors.Add(CenterColor(image, 64, 48)), audio.Add, deadline.Token);
    Require(colors.Count >= 2 && colors[0] == "red" && colors[^1] == "blue", "MP4 produces changing frames");
    Require(audio.Count > 10 && audio.All(chunk => chunk.Length is > 0 and <= 19200 && chunk.Length % 4 == 0),
        "video audio uses bounded, stereo-sample-aligned PCM chunks");
    var pcmSize = audio.Sum(chunk => chunk.Length);
    Require(pcmSize is > 115200 and < 153600, "PCM duration matches the 0.67 second audio fixture at 48 kHz");
    Require(audio.SelectMany(chunk => chunk).Any(sample => sample != 0), "PCM carries the input sine tone");
    Console.WriteLine("PASS  MP4 video and 48 kHz stereo s16le PCM");
}

static async Task CheckSvgAsync(string directory, string externalFile)
{
    using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
    var file = Path.Combine(directory, "static.svg");
    await File.WriteAllTextAsync(file, $$"""
        <svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink"
             width="64" height="48" viewBox="0 0 64 48">
          <rect id="surface" width="64" height="48" fill="#0a19eb" />
          <image width="64" height="48" xlink:href="{{new Uri(externalFile).AbsoluteUri}}" />
          <script>document.getElementById('surface').setAttribute('fill', '#e60f14');</script>
        </svg>
        """, deadline.Token);
    var image = await MediaPlayer.RenderSvgAsync(file, new(65, 49), deadline.Token);
    Require(CenterColor(image, 65, 49) == "blue", "SVG shows its own rectangle without loading the local image or script");
    Console.WriteLine("PASS  Static SVG ignores local-file references and scripts");
}

static async Task CheckFlashPointerAsync(string path)
{
    using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
    var controls = new MediaControls();
    var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var clicked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    Require(!controls.TrySendPointer(MediaPointerAction.Press, 0.5, 0.5), "unbound controls withhold pointer input");
    var playback = MediaPlayer.PlayAsync(path, new(64, 48, 80, 12), controls, image =>
    {
        var color = CenterColor(image, 64, 48);
        if (color == "red")
            ready.TrySetResult();
        if (color == "blue")
            clicked.TrySetResult();
    }, null, deadline.Token);
    await ready.Task.WaitAsync(deadline.Token);
    await Task.Delay(TimeSpan.FromMilliseconds(350), deadline.Token);
    Require(!clicked.Task.IsCompleted, "AVM1 reaches its blue frame only through the button");
    Require(!controls.TrySendPointer(MediaPointerAction.Press, -0.5, 0.5), "off-frame input is rejected");
    Require(controls.TrySendPointer(MediaPointerAction.Move, 0.5, 0.5), "Flash accepts local pointer movement");
    Require(controls.TrySendPointer(MediaPointerAction.Press, 0.5, 0.5), "Flash accepts the local pointer press");
    Require(controls.TrySendPointer(MediaPointerAction.Release, 0.5, 0.5), "Flash accepts the local pointer release");
    await clicked.Task.WaitAsync(deadline.Token);
    deadline.Cancel();
    await RequireThrowsAsync<OperationCanceledException>(() => playback);
    Require(!controls.TrySendPointer(MediaPointerAction.Press, 0.5, 0.5), "stopping Flash detaches pointer input");
    Console.WriteLine("PASS  PC pointer activates an AVM1 Flash button");
}

static string CenterColor(byte[] jpeg, int width, int height)
{
    Require(jpeg.Length is > 3 and <= 8 * 1024 * 1024, "JPEG fits the image frame limit");
    Require(jpeg[0] == 0xff && jpeg[1] == 0xd8 && jpeg[^2] == 0xff && jpeg[^1] == 0xd9, "complete JPEG frame");
    using var stream = new MemoryStream(jpeg, writable: false);
    var bitmap = new JpegBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
    Require(bitmap.PixelWidth == width && bitmap.PixelHeight == height, "rendered image matches the requested dimensions");
    var rgb = new FormatConvertedBitmap(bitmap, PixelFormats.Rgb24, null, 0);
    var pixel = new byte[3];
    rgb.CopyPixels(new System.Windows.Int32Rect(width / 2, height / 2, 1, 1), pixel, 3, 0);
    if (pixel[0] > 170 && pixel[2] < 60)
        return "red";
    if (pixel[2] > 170 && pixel[0] < 60)
        return "blue";
    return "other";
}

static async Task RequireThrowsAsync<T>(Func<Task> action) where T : Exception
{
    try
    {
        await action();
    }
    catch (T)
    {
        return;
    }
    throw new Exception($"Expected {typeof(T).Name}.");
}

static void Require(bool expected, string message)
{
    if (!expected)
        throw new Exception($"FAIL  {message}");
}
