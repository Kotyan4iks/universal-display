using System.Globalization;
using System.Text;

namespace UniversalDisplay.Media;

internal sealed class MultipartJpegReader(Stream stream)
{
    private readonly byte[] _buffer = new byte[16 * 1024];
    private int _position;
    private int _length;

    public async Task<byte[]?> ReadAsync(CancellationToken token)
    {
        string? boundary;
        do
        {
            boundary = await ReadLineAsync(token).ConfigureAwait(false);
        }
        while (boundary == "");

        if (boundary is null || boundary == $"--{FfmpegPlayback.JpegBoundary}--")
            return null;
        if (boundary != $"--{FfmpegPlayback.JpegBoundary}")
            throw new InvalidDataException("FFmpeg delivered an invalid JPEG boundary.");

        var contentType = await ReadLineAsync(token).ConfigureAwait(false);
        if (contentType is null)
            return null; // FFmpeg's multipart muxer leaves a final bare boundary.
        var sizeHeader = await ReadLineAsync(token).ConfigureAwait(false);
        var separator = await ReadLineAsync(token).ConfigureAwait(false);
        const string sizePrefix = "Content-length: ";
        if (!contentType.Equals("Content-type: image/jpeg", StringComparison.OrdinalIgnoreCase) ||
            sizeHeader?.StartsWith(sizePrefix, StringComparison.OrdinalIgnoreCase) != true ||
            !int.TryParse(sizeHeader.AsSpan(sizePrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture,
                out var size) || size is < 4 or > MediaPlayer.MaximumImageBytes || separator != "")
            throw new InvalidDataException("FFmpeg delivered a malformed JPEG or one exceeding the 8 MiB frame limit.");

        var frame = GC.AllocateUninitializedArray<byte>(size);
        var buffered = Math.Min(size, _length - _position);
        _buffer.AsSpan(_position, buffered).CopyTo(frame);
        _position += buffered;
        await stream.ReadExactlyAsync(frame.AsMemory(buffered), token).ConfigureAwait(false);
        if (frame[0] != 0xff || frame[1] != 0xd8 || frame[^2] != 0xff || frame[^1] != 0xd9)
            throw new InvalidDataException("FFmpeg delivered an incomplete JPEG.");
        return frame;
    }

    private async Task<string?> ReadLineAsync(CancellationToken token)
    {
        var line = new StringBuilder();
        while (line.Length < 160)
        {
            if (_position == _length)
            {
                _position = 0;
                _length = await stream.ReadAsync(_buffer, token).ConfigureAwait(false);
                if (_length == 0)
                    return line.Length == 0 ? null : throw new InvalidDataException("Truncated JPEG header.");
            }

            var next = _buffer[_position++];
            if (next == '\n')
                return line.ToString().TrimEnd('\r');
            line.Append((char)next);
        }

        throw new InvalidDataException("FFmpeg delivered an oversized JPEG header.");
    }
}
