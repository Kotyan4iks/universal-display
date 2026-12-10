using System.Security.Cryptography;
using System.Text.Json;

namespace UniversalDisplay.Core;

public sealed class DeviceCapabilities
{
    public JsonElement Data { get; }
    public string Manufacturer => GetText("manufacturer");
    public string Model => GetText("model");
    public string AndroidVersion => GetText("androidVersion");
    public string Title
    {
        get
        {
            string model = string.Join(' ', new[] { Manufacturer, Model }.Where(value => value.Length > 0));
            string name = GetText("name");
            return name.Length > 0 ? name : model.Length > 0 ? model : "Android";
        }
    }
    public int? Width => Integer("width", 1, 16_384);
    public int? Height => Integer("height", 1, 16_384);
    public int? BatteryPercent => Integer("batteryPercent", 0, 100);
    public double? RefreshHz =>
        Data.TryGetProperty("refreshHz", out var value) && value.ValueKind == JsonValueKind.Number &&
        value.TryGetDouble(out double hz) && hz is > 0 and <= 1_000 ? hz : null;

    private DeviceCapabilities(JsonElement data) => Data = data.Clone();

    public static DeviceCapabilities Parse(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Object) throw new InvalidDataException("Capabilities must be a JSON object.");
        return new DeviceCapabilities(data);
    }

    public string GetText(string name) =>
        Data.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? new string(value.GetString()!.Where(character => !char.IsControl(character)).Take(128).ToArray()).Trim()
            : "";

    private int? Integer(string name, int min, int max) =>
        Data.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number &&
        value.TryGetInt32(out int parsed) && parsed >= min && parsed <= max ? parsed : null;
}

public sealed record DeviceProfile(
    string Fit = "Fit",
    int Rotation = 0,
    double Zoom = 1,
    int OffsetX = 0,
    int OffsetY = 0,
    string Background = "#000000",
    double Opacity = 1,
    double Volume = 1,
    bool ResumeContent = false,
    string? LastContent = null,
    int FrameRate = 24,
    int Quality = 80,
    int SlideSeconds = 10,
    bool Repeat = true,
    double Speed = 1,
    string AudioSource = "File");

public sealed record RegisteredDevice(Guid Id, string CredentialHash, JsonElement Capabilities,
    DeviceProfile Profile, DateTimeOffset LastSeen);

public sealed class DeviceRegistry
{
    private readonly object gate = new();
    private readonly string? path;
    private Dictionary<Guid, RegisteredDevice> devices;

    public DeviceRegistry(string? path = null)
    {
        this.path = path is null ? null : Path.GetFullPath(path);
        devices = this.path is not null && File.Exists(this.path)
            ? JsonSerializer.Deserialize<Dictionary<Guid, RegisteredDevice>>(File.ReadAllBytes(this.path), WireProtocol.JsonOptions)
                ?? throw new InvalidDataException("The device registry is empty.")
            : [];
    }

    public IReadOnlyList<RegisteredDevice> List()
    {
        lock (gate) return [.. devices.Values];
    }

    public bool Contains(Guid id)
    {
        lock (gate) return devices.ContainsKey(id);
    }

    public DeviceProfile GetProfile(Guid id)
    {
        lock (gate) return devices.GetValueOrDefault(id)?.Profile ?? new DeviceProfile();
    }

    public bool Authenticate(Guid id, string credential)
    {
        if (!Secret.TryDecode(credential, out byte[] raw)) return false;
        lock (gate)
        {
            return devices.TryGetValue(id, out var device) &&
                Secret.TryDecode(device.CredentialHash, out var hash) &&
                CryptographicOperations.FixedTimeEquals(hash, SHA256.HashData(raw));
        }
    }

    public void Trust(Guid id, DeviceCapabilities capabilities, string credential)
    {
        if (!Secret.TryDecode(credential, out var raw)) throw new ArgumentException("Invalid credential.", nameof(credential));
        lock (gate)
        {
            var profile = devices.GetValueOrDefault(id)?.Profile ?? new DeviceProfile();
            var device = new RegisteredDevice(id, Secret.Encode(SHA256.HashData(raw)), capabilities.Data, profile, DateTimeOffset.UtcNow);
            Persist(new(devices) { [id] = device });
        }
    }

    public void UpdateCapabilities(Guid id, DeviceCapabilities capabilities)
    {
        lock (gate)
        {
            if (!devices.TryGetValue(id, out var device)) return;
            if (JsonElement.DeepEquals(device.Capabilities, capabilities.Data) &&
                DateTimeOffset.UtcNow - device.LastSeen < TimeSpan.FromMinutes(1)) return;
            Persist(new(devices) { [id] = device with { Capabilities = capabilities.Data, LastSeen = DateTimeOffset.UtcNow } });
        }
    }

    public void SaveProfile(Guid id, DeviceProfile profile)
    {
        lock (gate)
        {
            if (devices.TryGetValue(id, out var device))
                Persist(new(devices) { [id] = device with { Profile = profile } });
        }
    }

    public bool Revoke(Guid id)
    {
        lock (gate)
        {
            var next = new Dictionary<Guid, RegisteredDevice>(devices);
            if (!next.Remove(id)) return false;
            Persist(next);
            return true;
        }
    }

    private void Persist(Dictionary<Guid, RegisteredDevice> next)
    {
        if (path is not null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            string temp = path + ".tmp";
            try
            {
                File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(next, WireProtocol.JsonOptions));
                File.Move(temp, path, overwrite: true);
            }
            finally { File.Delete(temp); }
        }
        devices = next;
    }
}
