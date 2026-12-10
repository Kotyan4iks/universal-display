using System.Buffers.Binary;
using UniversalDisplay.Audio;

namespace UniversalDisplay.Audio.Tests;

internal static class Program
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(8);

    private static async Task<int> Main(string[] args)
    {
        try
        {
            if (args is ["--fixture", var mode, var left, var right])
                return await ToneFixture.PlayAsync(mode, int.Parse(left), int.Parse(right));

            await CheckContractsAsync();
            if (args is []) await CheckProcessTreeAsync();
            else if (args is ["--endpoint"]) await CheckEndpointAsync();
            else if (args is not ["--contracts"])
            {
                Console.Error.WriteLine("Usage: UniversalDisplay.Audio.Tests [--contracts|--endpoint]");
                return 2;
            }
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    private static async Task CheckContractsAsync()
    {
        using var stop = new CancellationTokenSource();
        stop.Cancel();
        var stream = LoopbackAudio.StreamAsync(null,
            _ => throw new InvalidDataException("Canceled audio delivered data."), stop.Token);
        await RequireCanceledAsync(stream);

        try
        {
            await LoopbackAudio.StreamAsync(0, _ => { }, CancellationToken.None);
            throw new InvalidDataException("PID zero was accepted as an audio process.");
        }
        catch (ArgumentOutOfRangeException error) when (error.ParamName == "processId") { }

        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 20348))
        {
            try
            {
                await LoopbackAudio.StreamAsync(Environment.ProcessId, _ => { }, CancellationToken.None).WaitAsync(Deadline);
                throw new InvalidDataException("Process capture was accepted on an unsupported Windows build.");
            }
            catch (PlatformNotSupportedException) { }
            Console.WriteLine("Audio contracts: pre-cancellation, PID validation, and unsupported process capture.");
            return;
        }

        try
        {
            await LoopbackAudio.StreamAsync(int.MaxValue,
                _ => throw new InvalidDataException("An absent process produced audio."), CancellationToken.None)
                .WaitAsync(Deadline);
            throw new InvalidDataException("An absent process was accepted as an audio source.");
        }
        catch (InvalidOperationException error) when (error.InnerException?.HResult == unchecked((int)0x80070057)) { }
        Console.WriteLine("Audio contracts: pre-cancellation, PID validation, and absent-process rejection.");
    }

    private static async Task CheckProcessTreeAsync()
    {
        await using var selected = await ToneFixture.StartAsync("tree", 1000, 2000);
        await using var other = await ToneFixture.StartAsync("tone", 1500, 2500);
        using var selectedStop = new CancellationTokenSource();
        using var otherStop = new CancellationTokenSource();
        var selectedProbe = new ToneProbe(1000, 2000, 1500);
        var otherProbe = new ToneProbe(1500, 2500, 1000);
        var selectedStream = LoopbackAudio.StreamAsync(selected.Id, selectedProbe.Observe, selectedStop.Token);
        var otherStream = LoopbackAudio.StreamAsync(other.Id, otherProbe.Observe, otherStop.Token);
        try
        {
            await Task.WhenAll(selectedProbe.WaitForToneAsync(selectedStream), otherProbe.WaitForToneAsync(otherStream));
            Console.WriteLine("Process loopback: two simultaneous scopes delivered their own stereo tones, including the selected child process.");

            otherStop.Cancel();
            await RequireCanceledAsync(otherStream);
            int stopped = otherProbe.Packets;
            await Task.Delay(150);
            Require(!other.HasExited, "The tone fixture exited before cancellation was verified.");
            Require(stopped == otherProbe.Packets, "A stopped stream delivered additional PCM.");
            Console.WriteLine("Process loopback: cancellation stopped delivery while the source still played.");

            Require(!selected.HasExited && !selectedStream.IsCompleted, "The selected source exited before it was stopped.");
            await selected.StopAsync();
            await selectedStream.WaitAsync(Deadline);
            Console.WriteLine("Process loopback: selected process exit stopped capture.");
        }
        finally
        {
            selectedStop.Cancel();
            otherStop.Cancel();
            await Task.WhenAll(ObserveEndAsync(selectedStream), ObserveEndAsync(otherStream));
        }
    }

    private static async Task CheckEndpointAsync()
    {
        await using var fixture = await ToneFixture.StartAsync("tone", 1000, 2000);
        using var stop = new CancellationTokenSource();
        var probe = new ToneProbe(1000, 2000, null);
        var stream = LoopbackAudio.StreamAsync(null, probe.Observe, stop.Token);
        try
        {
            await probe.WaitForToneAsync(stream);
            stop.Cancel();
            await RequireCanceledAsync(stream);
            Console.WriteLine("Endpoint loopback: the default render mix contained the generated stereo tone and capture stopped on cancellation.");
        }
        finally
        {
            stop.Cancel();
            await ObserveEndAsync(stream);
        }
    }

    private static async Task RequireCanceledAsync(Task stream)
    {
        await ObserveEndAsync(stream);
        Require(stream.IsCanceled, "Canceling loopback did not produce a canceled task.");
    }

    private static async Task ObserveEndAsync(Task stream)
    {
        try { await stream.WaitAsync(Deadline); }
        catch (OperationCanceledException) when (stream.IsCanceled) { }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidDataException(message);
    }

    private sealed class ToneProbe(int left, int right, int? excluded)
    {
        private readonly TaskCompletionSource heard = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int packets;

        public int Packets => Volatile.Read(ref packets);

        public void Observe(byte[] pcm)
        {
            Require(pcm.Length is > 0 and <= 19_200 && pcm.Length % 4 == 0,
                "The audio packet is outside the wire format bounds.");
            Interlocked.Increment(ref packets);
            if (pcm.Length < 960) return;

            double leftTone = Amplitude(pcm, 0, left);
            double rightTone = Amplitude(pcm, 2, right);
            if (leftTone < 12 || rightTone < 12) return;
            Require(leftTone > 4 * Amplitude(pcm, 0, right) && rightTone > 4 * Amplitude(pcm, 2, left),
                "The two fixture tones did not remain in their respective stereo channels.");
            if (excluded is { } otherFrequency)
                Require(leftTone > 4 * Amplitude(pcm, 0, otherFrequency), "Audio from the other process leaked into the selection.");
            heard.TrySetResult();
        }

        public async Task WaitForToneAsync(Task stream)
        {
            Task first = await Task.WhenAny(heard.Task, stream).WaitAsync(Deadline);
            if (first != stream) return;
            await stream;
            throw new InvalidDataException("Capture ended before the generated stereo tone arrived.");
        }

        private static double Amplitude(ReadOnlySpan<byte> pcm, int channelOffset, int frequency)
        {
            double sine = 0;
            double cosine = 0;
            int frames = pcm.Length / 4;
            for (int frame = 0; frame < frames; frame++)
            {
                int sample = BinaryPrimitives.ReadInt16LittleEndian(pcm[(4 * frame + channelOffset)..]);
                (double sin, double cos) = Math.SinCos(Math.Tau * frequency * frame / 48_000);
                sine += sample * sin;
                cosine += sample * cos;
            }
            return 2 * Math.Sqrt(sine * sine + cosine * cosine) / frames;
        }
    }
}
