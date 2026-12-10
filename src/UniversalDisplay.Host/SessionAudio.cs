using System.Buffers.Binary;
using System.IO;
using UniversalDisplay.Audio;
using UniversalDisplay.Core;

namespace UniversalDisplay.Host;

internal enum AudioSource { File, Application, System }

internal sealed class SessionAudio(DisplayServer server, Action<string> diagnostic) : IAsyncDisposable
{
    private readonly object gate = new();
    private readonly Dictionary<Guid, Route> routes = new();
    private readonly HashSet<Task> work = new();
    private bool disposed;
    public event Action<Guid>? Changed;

    public bool IsActive(Guid id)
    {
        lock (gate) return routes.ContainsKey(id) && server.IsAudioEnabled(id);
    }

    public void Enable(Guid id, AudioSource source, double volume, int? processId)
    {
        if (source == AudioSource.Application && processId is null)
            throw new ArgumentException("Select a captured application window first.", nameof(processId));
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            DisableRoute(id);
            var route = new Route(source, volume);
            routes.Add(id, route);
            server.SetAudioEnabled(id, true);
            if (route.Stop is not null)
            {
                var task = Task.Run(() => CaptureAsync(id, route, processId));
                work.Add(task);
                _ = task.ContinueWith(completed => { lock (gate) work.Remove(completed); },
                    CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            }
        }
        Changed?.Invoke(id);
    }

    public void Disable(Guid id, AudioSource? only = null)
    {
        lock (gate)
        {
            if (!routes.TryGetValue(id, out var active) || (only.HasValue && active.Source != only)) return;
            DisableRoute(id);
        }
        Changed?.Invoke(id);
    }

    public void UpdateVolume(Guid id, double volume)
    {
        lock (gate)
            if (routes.TryGetValue(id, out var route)) route.Volume = volume;
    }

    public void PublishFile(Guid id, byte[] pcm)
    {
        lock (gate)
            if (routes.GetValueOrDefault(id) is { Source: AudioSource.File } route) Send(id, route, pcm);
    }

    public void ResetFile(Guid id)
    {
        lock (gate)
            if (routes.GetValueOrDefault(id)?.Source == AudioSource.File) server.ResetAudio(id);
    }

    private async Task CaptureAsync(Guid id, Route route, int? processId)
    {
        var stop = route.Stop!;
        try
        {
            await LoopbackAudio.StreamAsync(processId, pcm =>
            {
                lock (gate)
                    if (routes.GetValueOrDefault(id) == route) Send(id, route, pcm);
            }, stop.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        catch (Exception exception) when (exception is InvalidOperationException or InvalidDataException or
            IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            diagnostic(exception.Message);
        }
        finally
        {
            bool current;
            lock (gate)
            {
                current = routes.GetValueOrDefault(id) == route;
                if (current)
                {
                    routes.Remove(id);
                    server.SetAudioEnabled(id, false);
                }
                stop.Dispose();
            }
            if (current) Changed?.Invoke(id);
        }
    }

    private void DisableRoute(Guid id)
    {
        if (!routes.Remove(id, out var route)) return;
        server.SetAudioEnabled(id, false);
        route.Stop?.Cancel();
    }

    private void Send(Guid id, Route route, byte[] pcm)
    {
        double volume = Math.Clamp(route.Volume, 0, 1);
        if (volume < 1)
        {
            var samples = pcm.AsSpan();
            for (int position = 0; position < samples.Length; position += 2)
            {
                short sample = BinaryPrimitives.ReadInt16LittleEndian(samples[position..]);
                BinaryPrimitives.WriteInt16LittleEndian(samples[position..], (short)Math.Round(sample * volume));
            }
        }
        server.SendAudio(id, pcm);
    }

    public async ValueTask DisposeAsync()
    {
        Task[] waiting;
        lock (gate)
        {
            disposed = true;
            foreach (var id in routes.Keys.ToArray()) DisableRoute(id);
            waiting = [.. work];
        }
        await Task.WhenAll(waiting).ConfigureAwait(false);
    }

    private sealed class Route(AudioSource source, double volume)
    {
        public AudioSource Source { get; } = source;
        public double Volume { get; set; } = volume;
        public CancellationTokenSource? Stop { get; } = source == AudioSource.File ? null : new();
    }
}
