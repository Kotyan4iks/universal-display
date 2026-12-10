using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using UniversalDisplay.Core;

namespace UniversalDisplay.Host;

public readonly record struct OutputSize(int Width, int Height)
{
    public static OutputSize For(DeviceCapabilities capabilities)
    {
        int width = capabilities.Width ?? 1280;
        int height = capabilities.Height ?? 720;
        double scale = Math.Min(1, 1920d / Math.Max(width, height));
        return new OutputSize(Math.Max(1, (int)Math.Round(width * scale)), Math.Max(1, (int)Math.Round(height * scale)));
    }
}

public static class StillImage
{
    private const long MaximumInputBytes = 128 * 1024 * 1024;
    private const long MaximumSourcePixels = 64_000_000;

    public static byte[] Render(string path, OutputSize size, DeviceProfile profile)
    {
        if (size.Width is < 1 or > 1920 || size.Height is < 1 or > 1920)
            throw new ArgumentOutOfRangeException(nameof(size));
        using var input = File.OpenRead(path);
        if (input.Length is 0 or > MaximumInputBytes)
            throw new InvalidDataException("The selected image is empty or over 128 MiB.");
        var decoder = BitmapDecoder.Create(input, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnDemand);
        var source = decoder.Frames.FirstOrDefault() ?? throw new InvalidDataException("The file contains no raster image.");
        if ((long)source.PixelWidth * source.PixelHeight > MaximumSourcePixels)
            throw new InvalidDataException("The source exceeds 64 megapixels.");

        int degrees = ((profile.Rotation % 360) + 360) % 360;
        double sine = Math.Abs(Math.Sin(degrees * Math.PI / 180));
        double cosine = Math.Abs(Math.Cos(degrees * Math.PI / 180));
        double rotatedWidth = cosine * source.PixelWidth + sine * source.PixelHeight;
        double rotatedHeight = sine * source.PixelWidth + cosine * source.PixelHeight;
        double x = size.Width / rotatedWidth;
        double y = size.Height / rotatedHeight;
        double uniformScale = profile.Fit == "Crop" ? Math.Max(x, y) : Math.Min(x, y);
        double zoom = Math.Clamp(profile.Zoom, 0.1, 4);
        var frame = new DrawingVisual();
        using (var context = frame.RenderOpen())
        {
            var canvas = new Rect(0, 0, size.Width, size.Height);
            context.DrawRectangle(new SolidColorBrush(ParseColor(profile.Background)), null, canvas);
            context.PushClip(new RectangleGeometry(canvas));
            context.PushTransform(new TranslateTransform(size.Width / 2d + profile.OffsetX, size.Height / 2d + profile.OffsetY));
            context.PushTransform(new ScaleTransform(
                (profile.Fit == "Stretch" ? x : uniformScale) * zoom,
                (profile.Fit == "Stretch" ? y : uniformScale) * zoom));
            context.PushTransform(new RotateTransform(degrees));
            context.PushOpacity(Math.Clamp(profile.Opacity, 0, 1));
            context.DrawImage(source, new Rect(-source.PixelWidth / 2d, -source.PixelHeight / 2d, source.PixelWidth, source.PixelHeight));
            context.Pop();
            context.Pop();
            context.Pop();
            context.Pop();
            context.Pop();
        }

        var result = new RenderTargetBitmap(size.Width, size.Height, 96, 96, PixelFormats.Pbgra32);
        result.Render(frame);
        using var output = new MemoryStream();
        Encode(new PngBitmapEncoder(), result, output);
        if (output.Length > WireProtocol.MaximumImageBytes)
        {
            output.SetLength(0);
            Encode(new JpegBitmapEncoder { QualityLevel = 92 }, result, output);
        }
        return output.ToArray();
    }

    private static Color ParseColor(string color)
    {
        if (color.Length == 7 && color[0] == '#' &&
            int.TryParse(color.AsSpan(1), System.Globalization.NumberStyles.HexNumber, null, out int rgb))
            return Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        return Colors.Black;
    }

    private static void Encode(BitmapEncoder encoder, BitmapSource source, Stream output)
    {
        encoder.Frames.Add(BitmapFrame.Create(source));
        encoder.Save(output);
    }
}
