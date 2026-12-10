using System.Diagnostics;
using System.IO;
using UniversalDisplay.Capture;
using UniversalDisplay.Core;
using UniversalDisplay.Media;
using MediaPlayer = UniversalDisplay.Media.MediaPlayer;

namespace UniversalDisplay.Host;

internal sealed record SourceOptions(int FrameRate, int Quality, int SlideSeconds, bool Repeat, double Speed)
{
    public static SourceOptions Default { get; } = new(24, 80, 10, true, 1);
}

internal sealed record Presentation(string[] Files, string? ActivePath, OutputSize Size,
    string Status, string? Error, bool Paused, bool SingleStill, SourceOptions Options, CaptureSource? Capture);

internal sealed record CaptureSource(CaptureTarget Target, CaptureOptions Options);

internal sealed class ContentController(DisplayServer server, SessionAudio audio) : IAsyncDisposable
{
    private readonly object gate = new();
    private readonly Dictionary<Guid, Job> jobs = new();
    private readonly HashSet<Task> tasks = new();
    private readonly SemaphoreSlim renderSlots = new(2);

    public event Action<Guid>? Changed;

    public Presentation? Get(Guid id)
    {
        lock (gate)
        {
            return jobs.TryGetValue(id, out var job)
                ? new Presentation(job.Files, job.ActivePath, job.Size, job.Status, job.Error,
                    job.Controls.IsPaused, job.SingleStill, job.Options, job.Capture)
                : null;
        }
    }

    public void Start(Guid id, string[] paths, OutputSize size, DeviceProfile profile, SourceOptions options)
    {
        if (paths.Length == 0) return;
        StartJob(id, new Job(paths, size, profile, options));
    }

    public void StartCapture(Guid id, CaptureSource capture, OutputSize size, DeviceProfile profile, SourceOptions options) =>
        StartJob(id, new Job([], size, profile, options) { Capture = capture });

    private void StartJob(Guid id, Job job)
    {
        lock (gate)
        {
            CancelCurrent(id);
            audio.Disable(id, AudioSource.Application);
            server.Clear(id);
            jobs[id] = job;
            var task = Task.Run(() => RunAsync(id, job));
            tasks.Add(task);
            _ = task.ContinueWith(completed => { lock (gate) tasks.Remove(completed); },
                CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }
        Changed?.Invoke(id);
    }

    public void SetControls(Guid id, bool paused, SourceOptions options)
    {
        lock (gate)
        {
            if (!jobs.TryGetValue(id, out var job)) return;
            job.Options = options;
            job.Controls.IsPaused = paused;
            job.Controls.Speed = options.Speed;
            job.Controls.Loop = job.Files.Length == 1 && options.Repeat;
            if (paused || options.Speed != 1) audio.ResetFile(id);
        }
        Changed?.Invoke(id);
    }

    public bool CanSendPointer(Guid id)
    {
        lock (gate) return jobs.TryGetValue(id, out var job) && job.Controls.CanSendPointer;
    }

    public void SendPointer(Guid id, MediaPointerAction action, double x, double y)
    {
        lock (gate)
            if (jobs.TryGetValue(id, out var job)) job.Controls.TrySendPointer(action, x, y);
    }

    public void Stop(Guid id)
    {
        lock (gate)
        {
            CancelCurrent(id);
            audio.Disable(id);
            server.Clear(id);
        }
        Changed?.Invoke(id);
    }

    private void CancelCurrent(Guid id)
    {
        if (jobs.Remove(id, out var old) && old.Running) old.Cancellation.Cancel();
    }

    private async Task RunAsync(Guid id, Job job)
    {
        var token = job.Cancellation.Token;
        try
        {
            if (job.Capture is { } capture)
            {
                SetStatus(id, job, "Capturing");
                await WindowsCapture.StreamAsync(capture.Target, job.Size.Width, job.Size.Height, job.Options.FrameRate,
                    job.Options.Quality, capture.Options, pixels => Publish(id, job, pixels, false), token).ConfigureAwait(false);
                SetStatus(id, job, "Completed");
                return;
            }
            int index = 0;
            do
            {
                foreach (string file in job.Files)
                {
                    token.ThrowIfCancellationRequested();
                    bool motion = MediaPlayer.Supports(file);
                    lock (gate)
                    {
                        if (!IsCurrent(id, job)) return;
                        job.ActivePath = file;
                        job.SingleStill = !motion && job.Files.Length == 1;
                        job.Status = motion ? "Playing" : "Showing";
                        audio.ResetFile(id);
                    }
                    Changed?.Invoke(id);

                    if (motion)
                    {
                        var output = new MediaOutput(job.Size.Width, job.Size.Height, job.Options.Quality, job.Options.FrameRate);
                        await MediaPlayer.PlayAsync(file, output, job.Controls, pixels => Publish(id, job, pixels, false),
                            pcm => PublishAudio(id, job, pcm), token).ConfigureAwait(false);
                    }
                    else
                    {
                        await renderSlots.WaitAsync(token).ConfigureAwait(false);
                        byte[] image;
                        try
                        {
                            image = Path.GetExtension(file).Equals(".svg", StringComparison.OrdinalIgnoreCase)
                                ? await MediaPlayer.RenderSvgAsync(file, new MediaOutput(job.Size.Width, job.Size.Height), token).ConfigureAwait(false)
                                : StillImage.Render(file, job.Size, job.Profile);
                        }
                        finally { renderSlots.Release(); }
                        Publish(id, job, image, true);
                        if (job.SingleStill) return;
                        if (index + 1 < job.Files.Length || job.Options.Repeat)
                            await SlideshowDelayAsync(job, token).ConfigureAwait(false);
                    }
                    index++;
                }
                index = 0;
            } while (job.Options.Repeat && job.Files.Length > 1);
            SetStatus(id, job, "Completed");
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception exception) when (exception is IOException or InvalidDataException or TimeoutException or
            NotSupportedException or ArgumentException or InvalidOperationException or UnauthorizedAccessException or
            System.ComponentModel.Win32Exception or System.Runtime.InteropServices.COMException or DllNotFoundException or
            EntryPointNotFoundException or BadImageFormatException)
        {
            SetStatus(id, job, "Error", exception.Message);
        }
        finally
        {
            lock (gate)
            {
                job.Running = false;
                job.Cancellation.Dispose();
                if (jobs.GetValueOrDefault(id) == job)
                {
                    audio.ResetFile(id);
                    if (job.Capture is not null) audio.Disable(id, AudioSource.Application);
                }
            }
        }
    }

    private static async Task SlideshowDelayAsync(Job job, CancellationToken token)
    {
        double remaining = job.Options.SlideSeconds;
        while (remaining > 0)
        {
            long start = Stopwatch.GetTimestamp();
            await Task.Delay(TimeSpan.FromSeconds(Math.Min(remaining, 0.1)), token).ConfigureAwait(false);
            if (!job.Controls.IsPaused) remaining -= Stopwatch.GetElapsedTime(start).TotalSeconds;
        }
    }

    private bool IsCurrent(Guid id, Job job) => jobs.GetValueOrDefault(id) == job && !job.Cancellation.IsCancellationRequested;

    private void SetStatus(Guid id, Job job, string status, string? error = null)
    {
        lock (gate)
        {
            if (!IsCurrent(id, job)) return;
            job.Status = status;
            job.Error = error;
        }
        Changed?.Invoke(id);
    }

    private void Publish(Guid id, Job job, byte[] bytes, bool still)
    {
        lock (gate)
        {
            if (!IsCurrent(id, job)) return;
            if (still) server.SetImage(id, bytes);
            else server.SetFrame(id, bytes);
        }
    }

    private void PublishAudio(Guid id, Job job, byte[] bytes)
    {
        lock (gate)
        {
            if (IsCurrent(id, job) && !job.Controls.IsPaused) audio.PublishFile(id, bytes);
        }
    }

    public async ValueTask DisposeAsync()
    {
        Task[] waiting;
        lock (gate)
        {
            foreach (var job in jobs.Values)
                if (job.Running) job.Cancellation.Cancel();
            jobs.Clear();
            waiting = [.. tasks];
        }
        await Task.WhenAll(waiting).ConfigureAwait(false);
        renderSlots.Dispose();
    }

    private sealed class Job(string[] files, OutputSize size, DeviceProfile profile, SourceOptions options)
    {
        public string[] Files { get; } = files;
        public CaptureSource? Capture { get; init; }
        public OutputSize Size { get; } = size;
        public DeviceProfile Profile { get; set; } = profile;
        public volatile SourceOptions Options = options;
        public CancellationTokenSource Cancellation { get; } = new();
        public MediaControls Controls { get; } = new() { Loop = files.Length == 1 && options.Repeat, Speed = options.Speed };
        public string? ActivePath { get; set; }
        public string Status { get; set; } = "Loading";
        public string? Error { get; set; }
        public bool Running { get; set; } = true;
        public bool SingleStill { get; set; }
    }
}
