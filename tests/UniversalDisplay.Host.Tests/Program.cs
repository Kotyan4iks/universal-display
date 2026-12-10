using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using UniversalDisplay.Core;
using UniversalDisplay.Host;

string fixture = Path.Combine(Path.GetTempPath(), $"ud-image-test-{Guid.NewGuid():N}.png");
try
{
    byte[] pixels = [
        0, 0, 255, 255, 0, 0, 255, 255, 255, 0, 0, 255, 255, 0, 0, 255,
        0, 0, 255, 255, 0, 0, 255, 255, 255, 0, 0, 255, 255, 0, 0, 255];
    var bitmap = BitmapSource.Create(4, 2, 96, 96, PixelFormats.Bgra32, null, pixels, 16);
    var encoder = new PngBitmapEncoder();
    encoder.Frames.Add(BitmapFrame.Create(bitmap));
    using (var stream = File.Create(fixture)) encoder.Save(stream);

    var size = new OutputSize(16, 16);
    var fit = Decode(await Task.Run(() => StillImage.Render(fixture, size, new DeviceProfile())));
    Check(fit.PixelWidth == 16 && fit.PixelHeight == 16, "output dimensions");
    Check(Pixel(fit, 2, 0) == Colors.Black && Pixel(fit, 2, 7) == Colors.Red, "fit bars or source color");
    var crop = Decode(StillImage.Render(fixture, size, new DeviceProfile(Fit: "Crop")));
    Check(Pixel(crop, 2, 0) == Colors.Red && Pixel(crop, 13, 0) == Colors.Blue, "crop does not fill the target");
    var rotated = Decode(StillImage.Render(fixture, size, new DeviceProfile(Rotation: 90, Background: "#00FF00")));
    Check(Pixel(rotated, 0, 2) == Colors.Lime && Pixel(rotated, 7, 2) == Colors.Red &&
        Pixel(rotated, 7, 13) == Colors.Blue, "clockwise rotation or background");
    var alpha = Decode(StillImage.Render(fixture, size, new DeviceProfile(Fit: "Stretch", Opacity: 0.5)));
    Check(Pixel(alpha, 2, 2).R is >= 126 and <= 129, "opacity");

    var report = DeviceCapabilities.Parse(System.Text.Json.JsonSerializer.SerializeToElement(new { width = 720, height = 1440 }));
    Check(OutputSize.For(report) == new OutputSize(720, 1440), "phone orientation");
    Check(OutputSize.For(DeviceCapabilities.Parse(System.Text.Json.JsonSerializer.SerializeToElement(
        new { width = 7680, height = 4320 }))) == new OutputSize(1920, 1080), "output budget");

    var devices = AdbLink.ParseDeviceList("List of devices attached\r\n12345 device product:redmi model:Redmi_5\r\n" +
        "dev2 unauthorized usb:3-1\r\nemulator-5554 offline\r\n");
    Check(devices.Count == 3 && devices[0].State == "device" && devices[0].Model == "Redmi 5" &&
        devices[1].State == "unauthorized" && devices[2].State == "offline", "ADB inventory parsing");
    const string invite = "ud1:192.0.2.20:43117:AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA:AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAE";
    byte[] qr = PairingQr.Encode(invite);
    var code = Decode(qr);
    Check(code.PixelWidth >= 100 && code.PixelWidth == code.PixelHeight && Pixel(code, 1, 1) == Colors.White,
        "QR dimension or quiet zone");
    if (args is [var path]) File.WriteAllBytes(path, qr);
    VerifyProfileLease();
    Console.WriteLine("PASS 9 checks for image sizing, composition, ADB inventory, QR generation and profile locking");
    return 0;
}
catch (Exception error)
{
    Console.Error.WriteLine(error);
    return 1;
}
finally { File.Delete(fixture); }

static BitmapSource Decode(byte[] png)
{
    using var input = new MemoryStream(png);
    return BitmapFrame.Create(input, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
}

static Color Pixel(BitmapSource bitmap, int x, int y)
{
    var converted = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
    var sample = new byte[4];
    converted.CopyPixels(new System.Windows.Int32Rect(x, y, 1, 1), sample, 4, 0);
    return Color.FromArgb(sample[3], sample[2], sample[1], sample[0]);
}

static void Check(bool condition, string test)
{
    if (!condition) throw new InvalidOperationException(test);
}

static void VerifyProfileLease()
{
    var directory = Directory.CreateTempSubdirectory("ud-profile-test-");
    try
    {
        using (var original = new HostFiles(directory.FullName))
        {
            try
            {
                using var duplicate = new HostFiles(directory.FullName);
                throw new InvalidOperationException("The same Host profile can be opened twice.");
            }
            catch (IOException error) when ((error.InnerException as IOException)?.HResult is int hresult &&
                (hresult & 0xffff) is 32 or 33) { }
        }
        using var restarted = new HostFiles(directory.FullName);
    }
    finally
    {
        File.Delete(Path.Combine(directory.FullName, "host.lock"));
        directory.Delete();
    }
}
