using System.Buffers.Binary;
using System.Diagnostics;

namespace UniversalDisplay.Media;

public sealed record MediaOutput(int Width, int Height, int JpegQuality = 80, int FrameRate = 24);

public enum MediaPointerAction { Move, Press, Release }

internal readonly record struct MediaPointer(MediaPointerAction Action, double X, double Y);

public sealed class MediaControls
{
    private readonly object _gate = new();
    private bool _paused;
    private volatile bool _loop = true;
    private double _speed = 1;
    private long _lastTick = Stopwatch.GetTimestamp();
    private double _playbackSeconds;
    private bool _acceptsPointer;
    private readonly List<MediaPointer> _pointerEvents = [];

    public bool IsPaused
    {
        get { lock (_gate) return _paused; }
        set
        {
            lock (_gate)
            {
                UpdateClock();
                _paused = value;
                if (value)
                    _pointerEvents.Clear();
            }
        }
    }

    public bool Loop
    {
        get => _loop;
        set => _loop = value;
    }

    public double Speed
    {
        get { lock (_gate) return _speed; }
        set
        {
            if (!double.IsFinite(value) || value is < 0.25 or > 4)
                throw new ArgumentOutOfRangeException(nameof(value), "Playback speed must be from 0.25 to 4.");
            lock (_gate)
            {
                UpdateClock();
                _speed = value;
            }
        }
    }

    public bool CanSendPointer
    {
        get { lock (_gate) return _acceptsPointer && !_paused; }
    }

    /// <summary>Queues a pointer event from the PC in normalized coordinates of the rendered frame.</summary>
    public bool TrySendPointer(MediaPointerAction action, double x, double y)
    {
        if (!Enum.IsDefined(action) || !double.IsFinite(x) || !double.IsFinite(y) || x is < 0 or > 1 || y is < 0 or > 1)
            return false;
        lock (_gate)
        {
            if (!_acceptsPointer || _paused)
                return false;

            var input = new MediaPointer(action, x, y);
            if (action == MediaPointerAction.Move && _pointerEvents.Count > 0 &&
                _pointerEvents[^1].Action == MediaPointerAction.Move)
            {
                _pointerEvents[^1] = input;
                return true;
            }

            if (_pointerEvents.Count == 32)
            {
                if (action != MediaPointerAction.Release)
                    return false;
                // A delivered press must be able to end even after a stalled renderer.
                _pointerEvents.Clear();
            }

            _pointerEvents.Add(input);
            return true;
        }
    }

    internal void SetPointerEnabled(bool permitted)
    {
        lock (_gate)
        {
            _acceptsPointer = permitted;
            _pointerEvents.Clear();
        }
    }

    internal MediaPointer[] TakePointerEvents()
    {
        lock (_gate)
        {
            if (_pointerEvents.Count == 0)
                return [];
            var pending = _pointerEvents.ToArray();
            _pointerEvents.Clear();
            return pending;
        }
    }

    internal double PlaybackSeconds
    {
        get
        {
            lock (_gate)
            {
                UpdateClock();
                return _playbackSeconds;
            }
        }
    }

    internal async Task WaitUntilAsync(double target, CancellationToken cancellationToken)
    {
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsPaused && PlaybackSeconds >= target)
                return;
            await Task.Delay(10, cancellationToken).ConfigureAwait(false);
        }
    }

    private void UpdateClock()
    {
        var now = Stopwatch.GetTimestamp();
        if (!_paused)
            _playbackSeconds += Stopwatch.GetElapsedTime(_lastTick, now).TotalSeconds * _speed;
        _lastTick = now;
    }
}

public static class MediaPlayer
{
    internal const int MaximumImageBytes = 8 * 1024 * 1024;
    private static readonly Dictionary<string, string> Demuxers = new(StringComparer.OrdinalIgnoreCase)
    {
        [".gif"] = "gif",
        [".apng"] = "apng",
        [".mp4"] = "mov",
        [".m4v"] = "mov",
        [".mov"] = "mov",
        [".mkv"] = "matroska",
        [".webm"] = "matroska",
        [".avi"] = "avi",
        [".wmv"] = "asf",
        [".mpg"] = "mpeg",
        [".mpeg"] = "mpeg",
        [".ts"] = "mpegts",
        [".m2ts"] = "mpegts",
        [".ogv"] = "ogg",
        [".flv"] = "flv"
    };

    public static bool Supports(string path) => GetDemuxer(path) is not null;

    public static Task PlayAsync(string path, MediaOutput output, MediaControls controls, Action<byte[]> onImage,
        Action<byte[]>? onAudio, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(controls);
        ArgumentNullException.ThrowIfNull(onImage);
        ValidateOutput(output);
        var source = GetLocalFile(path);
        var demuxer = GetDemuxer(source) ?? throw new NotSupportedException("This media file type is unsupported.");
        if (demuxer == "swf")
            return Task.Run(() => FlashPlayback.PlayAsync(source, output, controls, onImage, cancellationToken),
                cancellationToken);
        return Task.Run(() => FfmpegPlayback.PlayAsync(source, demuxer, output, controls, onImage, onAudio,
            cancellationToken), cancellationToken);
    }

    public static Task<byte[]> RenderSvgAsync(string path, MediaOutput output, CancellationToken cancellationToken)
    {
        ValidateOutput(output);
        var source = GetLocalFile(path);
        if (!".svg".Equals(Path.GetExtension(source), StringComparison.OrdinalIgnoreCase))
            throw new NotSupportedException("Static vector playback requires a local .svg file.");
        return Task.Run(() => FfmpegPlayback.RenderSvgAsync(source, output, cancellationToken), cancellationToken);
    }

    private static void ValidateOutput(MediaOutput output)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (output.Width is < 1 or > 8192 || output.Height is < 1 or > 8192 ||
            (long)output.Width * output.Height > 16_777_216)
            throw new ArgumentOutOfRangeException(nameof(output), "Playback dimensions exceed the render limits.");
        if (output.JpegQuality is < 1 or > 100 || output.FrameRate is < 1 or > 120)
            throw new ArgumentOutOfRangeException(nameof(output), "Set JPEG quality to 1–100 and frame rate to 1–120.");
    }

    private static string GetLocalFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var source = Path.GetFullPath(path);
        if (source.Length < 3 || source[1] != ':' || source.AsSpan(2).Contains(':') ||
            new DriveInfo(source[..3]).DriveType == DriveType.Network)
            throw new NotSupportedException("Playback requires a regular file on a local drive.");
        if (!File.Exists(source))
            throw new FileNotFoundException("The selected media file does not exist.", source);
        return source;
    }

    private static string? GetDemuxer(string path)
    {
        var extension = Path.GetExtension(path);
        if (extension is null)
            return null;
        if (extension.Equals(".png", StringComparison.OrdinalIgnoreCase))
            return IsAnimatedPng(path) ? "apng" : null;
        if (extension.Equals(".webp", StringComparison.OrdinalIgnoreCase))
            return IsAnimatedWebp(path) ? "webp_anim" : null;
        if (extension.Equals(".swf", StringComparison.OrdinalIgnoreCase))
            return "swf";
        return Demuxers.GetValueOrDefault(extension);
    }

    private static bool IsAnimatedPng(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            Span<byte> header = stackalloc byte[8];
            stream.ReadExactly(header);
            if (BinaryPrimitives.ReadUInt64BigEndian(header) != 0x89504E470D0A1A0A)
                return false;

            var fileLength = stream.Length;
            while (stream.Position + header.Length <= fileLength)
            {
                stream.ReadExactly(header);
                var length = BinaryPrimitives.ReadUInt32BigEndian(header);
                var chunkType = header[4..];
                if (chunkType.SequenceEqual("acTL"u8))
                    return length == 8 && stream.Position + length + 4 <= fileLength;
                if (chunkType.SequenceEqual("IDAT"u8) || chunkType.SequenceEqual("IEND"u8))
                    return false;
                if (stream.Position + length + 4 > fileLength)
                    return false;
                stream.Position += length + 4;
            }
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }

        return false;
    }

    private static bool IsAnimatedWebp(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            Span<byte> header = stackalloc byte[21];
            stream.ReadExactly(header);
            return header[..4].SequenceEqual("RIFF"u8) &&
                header[8..16].SequenceEqual("WEBPVP8X"u8) &&
                BinaryPrimitives.ReadUInt32LittleEndian(header[16..]) == 10 &&
                (header[20] & 0x02) != 0;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}
