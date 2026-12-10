using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Xml;

namespace UniversalDisplay.Media;

internal static class FfmpegPlayback
{
    private const int SampleRate = 48_000;
    private const int AudioFrameSize = 4;
    private const int AudioPacketSize = SampleRate * AudioFrameSize / 50;
    internal const string JpegBoundary = "universaldisplay";

    public static async Task PlayAsync(string path, string demuxer, MediaOutput output, MediaControls controls,
        Action<byte[]> onImage, Action<byte[]>? onAudio, CancellationToken cancellationToken)
    {
        var ffmpeg = MediaTools.FindFfmpeg(demuxer == "webp_anim");
        var isAnimation = demuxer is "gif" or "apng" or "webp_anim";
        if (onAudio is not null && (isAnimation || !await HasAudioAsync(ffmpeg, path, demuxer, cancellationToken)
            .ConfigureAwait(false)))
            onAudio = null;

        do
        {
            await PlayPassAsync(ffmpeg, path, demuxer, output, controls, onImage, onAudio,
                cancellationToken).ConfigureAwait(false);
        }
        while (controls.Loop);
    }

    public static async Task<byte[]> RenderSvgAsync(string path, MediaOutput output, CancellationToken cancellationToken)
    {
        using var source = File.OpenRead(path);
        const int maximumSvgBytes = 16 * 1024 * 1024;
        if (source.Length is 0 or > maximumSvgBytes)
            throw new InvalidDataException("A static SVG must be nonempty and no larger than 16 MiB.");
        using var xml = XmlReader.Create(source, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = maximumSvgBytes
        });
        try
        {
            if (xml.MoveToContent() != XmlNodeType.Element || xml.LocalName != "svg" ||
                xml.NamespaceURI != "http://www.w3.org/2000/svg")
                throw new InvalidDataException("The selected file is not an SVG document.");
        }
        catch (XmlException ex)
        {
            throw new InvalidDataException("Could not read the SVG document.", ex);
        }

        using var decoder = StartImageDecoder(MediaTools.FindFfmpeg(false), path, "svg_pipe", output);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        using var stopDecoder = timeout.Token.Register(decoder.Stop);
        var images = new MultipartJpegReader(decoder.Output);
        try
        {
            var result = await images.ReadAsync(timeout.Token).ConfigureAwait(false)
                ?? await MissingImageAsync(decoder, "svg_pipe", timeout.Token).ConfigureAwait(false);
            await decoder.CheckExitAsync(timeout.Token).ConfigureAwait(false);
            return result;
        }
        catch (Exception ex) when (timeout.IsCancellationRequested && ex is IOException or OperationCanceledException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new TimeoutException("FFmpeg did not render the SVG within 15 seconds.");
        }
    }

    private static async Task<bool> HasAudioAsync(string ffmpeg, string path, string demuxer,
        CancellationToken cancellationToken)
    {
        using var probe = DecoderProcess.Start(MediaTools.FindFfprobe(ffmpeg), [
            "-v", "error", "-select_streams", "a:0", "-show_entries", "stream=index",
            "-of", "csv=p=0", .. InputArguments(path, demuxer)
        ]);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        using var cancelProbe = timeout.Token.Register(probe.Stop);
        using var reader = new StreamReader(probe.Output);
        try
        {
            var answer = await reader.ReadLineAsync(timeout.Token).ConfigureAwait(false);
            await probe.CheckExitAsync(timeout.Token).ConfigureAwait(false);
            return int.TryParse(answer?.Split(',')[0], NumberStyles.None, CultureInfo.InvariantCulture, out _);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("FFprobe did not identify the audio track within 30 seconds.");
        }
    }

    private static async Task PlayPassAsync(string ffmpeg, string path, string demuxer,
        MediaOutput output, MediaControls controls, Action<byte[]> onImage, Action<byte[]>? onAudio,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var video = StartImageDecoder(ffmpeg, path, demuxer, output);
        using var audio = onAudio is null ? null : DecoderProcess.Start(ffmpeg, [
            "-hide_banner", "-nostdin", "-loglevel", "error", "-xerror", "-filter_threads", "1",
            "-threads", "2", .. InputArguments(path, demuxer),
            "-map", "0:a:0", "-vn", "-sn", "-dn",
            "-af", "aresample=48000:async=1:first_pts=0",
            "-ac", "2", "-ar", "48000", "-c:a", "pcm_s16le", "-f", "s16le", "pipe:1"
        ]);
        using var pass = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        pass.CancelAfter(TimeSpan.FromSeconds(30));
        using var stopVideo = pass.Token.Register(video.Stop);
        using var stopAudio = audio is null ? default : pass.Token.Register(audio.Stop);
        var images = new MultipartJpegReader(video.Output);
        byte[] firstImage;
        byte[]? firstAudio;
        try
        {
            firstImage = await images.ReadAsync(pass.Token).ConfigureAwait(false)
                ?? await MissingImageAsync(video, demuxer, pass.Token).ConfigureAwait(false);
            firstAudio = audio is null ? null : await ReadAudioAsync(audio.Output, pass.Token).ConfigureAwait(false);
            pass.CancelAfter(Timeout.InfiniteTimeSpan);
        }
        catch (Exception ex) when (pass.IsCancellationRequested && ex is IOException or OperationCanceledException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new TimeoutException("FFmpeg did not decode an initial frame within 30 seconds.");
        }

        var start = controls.PlaybackSeconds;
        var videoTask = SendFramesAsync(video, images, firstImage, start, output.FrameRate, controls, onImage, pass.Token);
        var audioTask = audio is not null && onAudio is not null
            ? SendAudioAsync(audio, firstAudio, start, controls, onAudio, pass.Token)
            : Task.CompletedTask;
        var firstFinished = await Task.WhenAny(videoTask, audioTask).ConfigureAwait(false);
        if (!firstFinished.IsCompletedSuccessfully)
            await pass.CancelAsync().ConfigureAwait(false);
        try
        {
            await Task.WhenAll(videoTask, audioTask).ConfigureAwait(false);
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw;
        }
    }

    private static DecoderProcess StartImageDecoder(string ffmpeg, string path, string demuxer, MediaOutput output)
    {
        var svg = demuxer == "svg_pipe";
        var quality = 2 + (int)Math.Round((100 - output.JpegQuality) * 29 / 99.0);
        var pace = svg ? "" : FormattableString.Invariant($"fps={output.FrameRate}:start_time=0,");
        var flattenAlpha = demuxer is "gif" or "apng" or "webp_anim" or "svg_pipe"
            ? "format=gbrap,premultiply=inplace=1:planes=7,"
            : "";
        var filters = FormattableString.Invariant(
            $"{pace}{flattenAlpha}scale={output.Width}:{output.Height}:force_original_aspect_ratio=decrease:reset_sar=1,pad={output.Width}:{output.Height}:(ow-iw)/2:(oh-ih)/2");

        // The SVG decoder passes bytes to librsvg without a base URL, disabling file references.
        string[] inputSizing = svg ? [
            "-c:v", "librsvg", "-width", output.Width.ToString(CultureInfo.InvariantCulture),
            "-height", output.Height.ToString(CultureInfo.InvariantCulture)
        ] : [];
        string[] outputCount = svg ? ["-frames:v", "1"] : [];
        return DecoderProcess.Start(ffmpeg, [
            "-hide_banner", "-nostdin", "-loglevel", "error", "-xerror", "-filter_threads", "1",
            "-max_alloc", "268435456", "-max_pixels", "67108864", "-threads", "2", .. inputSizing,
            .. InputArguments(path, demuxer), "-map", "0:V:0", "-an", "-sn", "-dn", "-vf", filters, .. outputCount,
            "-threads", "1", "-c:v", "mjpeg", "-pix_fmt", "yuvj444p",
            "-q:v", quality.ToString(CultureInfo.InvariantCulture), "-f", "mpjpeg", "-boundary_tag", JpegBoundary, "pipe:1"
        ]);
    }

    private static async Task<byte[]> MissingImageAsync(DecoderProcess video, string demuxer, CancellationToken token)
    {
        try
        {
            await video.CheckExitAsync(token).ConfigureAwait(false);
        }
        catch (InvalidDataException ex) when (demuxer == "webp_anim")
        {
            throw new InvalidDataException(
                "Could not decode WebP playback. Animated WebP requires FFmpeg with the webp_anim demuxer.",
                ex);
        }
        throw new InvalidDataException("The selected media contains no decodable video frames.");
    }

    private static async Task SendFramesAsync(DecoderProcess decoder, MultipartJpegReader images, byte[] first,
        double start, int fps, MediaControls controls, Action<byte[]> onImage, CancellationToken token)
    {
        var index = 0L;
        for (byte[]? image = first; image is not null; image = await images.ReadAsync(token).ConfigureAwait(false))
        {
            await controls.WaitUntilAsync(start + (double)index / fps, token).ConfigureAwait(false);
            onImage(image);
            index++;
        }
        await decoder.CheckExitAsync(token).ConfigureAwait(false);
        await controls.WaitUntilAsync(start + (double)index / fps, token).ConfigureAwait(false);
    }

    private static async Task SendAudioAsync(DecoderProcess decoder, byte[]? first, double start,
        MediaControls controls, Action<byte[]> onAudio, CancellationToken token)
    {
        var index = 0L;
        for (var pcm = first; pcm is not null; pcm = await ReadAudioAsync(decoder.Output, token).ConfigureAwait(false))
        {
            var scheduled = start + (double)index / (SampleRate * AudioFrameSize);
            await controls.WaitUntilAsync(scheduled, token).ConfigureAwait(false);
            // The wire stream carries fixed-rate samples. Skip stale data and mute while speed differs from 1x.
            if (controls.Speed == 1 && controls.PlaybackSeconds - scheduled < 0.1)
                onAudio(pcm);
            index += pcm.Length;
        }
        await decoder.CheckExitAsync(token).ConfigureAwait(false);
        await controls.WaitUntilAsync(start + (double)index / (SampleRate * AudioFrameSize), token).ConfigureAwait(false);
    }

    private static async Task<byte[]?> ReadAudioAsync(Stream stream, CancellationToken token)
    {
        var buffer = new byte[AudioPacketSize];
        var count = await stream.ReadAtLeastAsync(buffer, buffer.Length, false, token)
            .ConfigureAwait(false);
        if (count == 0)
            return null;
        if (count % AudioFrameSize != 0)
            throw new InvalidDataException("FFmpeg delivered a partial stereo sample.");
        return count == buffer.Length ? buffer : buffer[..count];
    }

    private static string[] InputArguments(string path, string demuxer)
    {
        var options = new List<string> { "-protocol_whitelist", "file", "-f", demuxer };
        if (demuxer is "gif" or "apng" or "webp_anim")
        {
            // Loop at the host boundary so the control is authoritative for every source format.
            options.AddRange(["-ignore_loop", "1"]);
        }
        if (demuxer == "mov")
            options.AddRange(["-enable_drefs", "0", "-use_absolute_path", "0"]);
        options.AddRange(["-i", path]);
        return [.. options];
    }
}

internal sealed class DecoderProcess : IDisposable
{
    private readonly Process _process;
    private readonly Task<string> _errors;
    private readonly string _name;

    private DecoderProcess(Process process)
    {
        _process = process;
        _errors = ReadErrorsAsync(process.StandardError);
        _name = Path.GetFileNameWithoutExtension(process.StartInfo.FileName);
    }

    public Stream Output => _process.StandardOutput.BaseStream;

    public static DecoderProcess Start(string executable, IEnumerable<string> arguments)
    {
        var settings = new ProcessStartInfo(executable)
        {
            WorkingDirectory = Path.GetDirectoryName(executable)!,
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var argument in arguments)
            settings.ArgumentList.Add(argument);
        return new DecoderProcess(Process.Start(settings) ??
            throw new InvalidOperationException($"Could not start {Path.GetFileName(executable)}."));
    }

    public async Task CheckExitAsync(CancellationToken token)
    {
        await _process.WaitForExitAsync(token).ConfigureAwait(false);
        var errors = await _errors.WaitAsync(token).ConfigureAwait(false);
        if (_process.ExitCode != 0)
            throw new InvalidDataException($"{_name} failed to decode the media: {errors.Trim()}");
    }

    public void Stop()
    {
        try
        {
            if (!_process.HasExited)
                _process.Kill();
        }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception) when (_process.HasExited) { }
    }

    public void Dispose()
    {
        try
        {
            Stop();
            _process.WaitForExit(2000);
        }
        finally
        {
            _process.Dispose();
        }
    }

    private static async Task<string> ReadErrorsAsync(StreamReader stream)
    {
        const int maximumLength = 4096;
        var result = new StringBuilder();
        var buffer = new char[1024];
        int count;
        while ((count = await stream.ReadAsync(buffer).ConfigureAwait(false)) > 0)
        {
            result.Append(buffer, 0, count);
            if (result.Length > maximumLength)
                result.Remove(0, result.Length - maximumLength);
        }
        return result.ToString();
    }
}
