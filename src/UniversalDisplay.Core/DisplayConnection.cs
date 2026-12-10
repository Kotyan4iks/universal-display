using System.Buffers.Binary;
using System.Diagnostics;

namespace UniversalDisplay.Core;

internal sealed class DisplayConnection : IDisposable
{
    private readonly Stream stream;
    private readonly object gate = new();
    private readonly CancellationTokenSource lifetime;
    private readonly SemaphoreSlim wake = new(0, 1);
    private readonly Queue<WireMessage> audio = new();
    private WireMessage? pendingImage;
    private WireMessage? pendingPing;
    private bool resetAudio;
    private bool previousWasImage;
    private long lastPing;
    private long rttTicks;
    private long sentBytes;
    private long droppedFrames;

    public Guid Id { get; }
    public string Transport { get; }
    public long SentBytes => Interlocked.Read(ref sentBytes);
    public long DroppedFrames => Interlocked.Read(ref droppedFrames);
    public double? RoundTripMs
    {
        get
        {
            long ticks = Interlocked.Read(ref rttTicks);
            return ticks > 0 ? TimeSpan.FromTicks(ticks).TotalMilliseconds : null;
        }
    }

    public DisplayConnection(Guid id, string transport, Stream stream, CancellationToken parent)
    {
        Id = id;
        Transport = transport;
        this.stream = stream;
        lifetime = CancellationTokenSource.CreateLinkedTokenSource(parent);
    }

    public void SetImage(byte[] bytes)
    {
        lock (gate)
        {
            if (lifetime.IsCancellationRequested) return;
            if (pendingImage is { Type: MessageType.Image }) Interlocked.Increment(ref droppedFrames);
            if (pendingImage is { Type: MessageType.Clear }) resetAudio = true;
            pendingImage = new WireMessage(MessageType.Image, bytes);
            Signal();
        }
    }

    public void Clear()
    {
        lock (gate)
        {
            if (lifetime.IsCancellationRequested) return;
            audio.Clear();
            pendingImage = WireMessage.Empty(MessageType.Clear);
            Signal();
        }
    }

    public void SendAudio(byte[] bytes)
    {
        lock (gate)
        {
            if (lifetime.IsCancellationRequested) return;
            if (audio.Count >= 8) audio.Dequeue();
            audio.Enqueue(new WireMessage(MessageType.Audio, bytes));
            Signal();
        }
    }

    public void ResetAudio()
    {
        lock (gate)
        {
            if (lifetime.IsCancellationRequested) return;
            audio.Clear();
            resetAudio = true;
            Signal();
        }
    }

    private void Signal()
    {
        if (wake.CurrentCount == 0) wake.Release();
    }

    private WireMessage? Take()
    {
        lock (gate)
        {
            if (resetAudio)
            {
                resetAudio = false;
                return WireMessage.Empty(MessageType.AudioReset);
            }
            if (pendingPing is { } ping)
            {
                pendingPing = null;
                return ping;
            }
            if (pendingImage is { } frame && (!previousWasImage || audio.Count == 0 || frame.Type == MessageType.Clear))
            {
                pendingImage = null;
                previousWasImage = frame.Type == MessageType.Image;
                return frame;
            }
            previousWasImage = false;
            return audio.TryDequeue(out var audioFrame) ? audioFrame : null;
        }
    }

    public async Task RunAsync(Action<DeviceCapabilities> onCapabilities)
    {
        var reader = ReadAsync(onCapabilities, lifetime.Token);
        var writer = WriteAsync(lifetime.Token);
        var heartbeat = HeartbeatAsync(lifetime.Token);
        await Task.WhenAny(reader, writer, heartbeat).ConfigureAwait(false);
        Stop();
        await Task.WhenAll(reader, writer, heartbeat).ConfigureAwait(false);
    }

    private async Task ReadAsync(Action<DeviceCapabilities> onCapabilities, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(18));
            var message = await WireProtocol.ReadAsync(stream, timeout.Token).ConfigureAwait(false);
            if (message is null) return;
            switch (message.Value.Type)
            {
                case MessageType.Pong:
                    long sent = BinaryPrimitives.ReadInt64BigEndian(message.Value.Payload);
                    if (sent == Interlocked.Read(ref lastPing))
                        Interlocked.Exchange(ref rttTicks, Stopwatch.GetElapsedTime(sent).Ticks);
                    break;
                case MessageType.Capabilities:
                    using (var json = System.Text.Json.JsonDocument.Parse(message.Value.Payload,
                        new System.Text.Json.JsonDocumentOptions { MaxDepth = 16 }))
                    {
                        onCapabilities(DeviceCapabilities.Parse(json.RootElement));
                    }
                    break;
                default:
                    throw new InvalidDataException("Unexpected message from the client.");
            }
        }
    }

    private async Task WriteAsync(CancellationToken token)
    {
        while (true)
        {
            await wake.WaitAsync(token).ConfigureAwait(false);
            while (Take() is { } message)
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(TimeSpan.FromSeconds(10));
                await WireProtocol.WriteAsync(stream, message, timeout.Token).ConfigureAwait(false);
                Interlocked.Add(ref sentBytes, message.Payload.Length + 5);
            }
        }
    }

    private async Task HeartbeatAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
        {
            var payload = new byte[8];
            long sent = Stopwatch.GetTimestamp();
            BinaryPrimitives.WriteInt64BigEndian(payload, sent);
            lock (gate)
            {
                if (lifetime.IsCancellationRequested) return;
                Interlocked.Exchange(ref lastPing, sent);
                pendingPing = new WireMessage(MessageType.Ping, payload);
                Signal();
            }
        }
    }

    public void Stop()
    {
        lock (gate) lifetime.Cancel();
    }

    public void Dispose()
    {
        lock (gate)
        {
            lifetime.Cancel();
            wake.Dispose();
            lifetime.Dispose();
        }
    }
}
