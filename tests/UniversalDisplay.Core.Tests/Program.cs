using System.Buffers.Binary;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using UniversalDisplay.Core;

var cases = new (string Name, Func<Task> Test)[]
{
    ("frames have stable bytes and enforce limits", Frames),
    ("wrong pin and unknown credentials fail before approval", Authentication),
    ("invitation is single-use and denial creates no trust", Denial),
    ("closing a pending pairing cancels approval and preserves trust", CanceledPairing),
    ("independent displays, mute, clear, resume and revoke", IndependentDisplays),
    ("trust and profiles survive a registry restart", Persistence)
};
int failures = 0;
foreach (var (name, test) in cases)
{
    try { await test().WaitAsync(TimeSpan.FromSeconds(20)); Console.WriteLine($"PASS {name}"); }
    catch (Exception exception) { failures++; Console.Error.WriteLine($"FAIL {name}: {exception}"); }
}
Console.WriteLine($"{cases.Length - failures}/{cases.Length} passed");
return failures == 0 ? 0 : 1;

static async Task Frames()
{
    using var stream = new MemoryStream();
    await WireProtocol.WriteAsync(stream, new WireMessage(MessageType.Image, [0xFF, 0xD8]));
    Check(stream.ToArray().SequenceEqual(new byte[] { 4, 0, 0, 0, 2, 0xFF, 0xD8 }), "frame bytes changed");
    stream.Position = 0;
    var received = await WireProtocol.ReadAsync(stream);
    Check(received is { Type: MessageType.Image, Payload.Length: 2 }, "image round trip");
    Check(await WireProtocol.ReadAsync(stream) is null, "clean end of stream");
    var oversized = new byte[5];
    oversized[0] = 4;
    BinaryPrimitives.WriteUInt32BigEndian(oversized.AsSpan(1), 8_388_609);
    await MustThrow<InvalidDataException>(() => WireProtocol.ReadAsync(new MemoryStream(oversized)).AsTask());
    await MustThrow<InvalidDataException>(() => WireProtocol.ReadAsync(new MemoryStream(new byte[] { 77, 0, 0, 0, 0 })).AsTask());
    await MustThrow<EndOfStreamException>(() => WireProtocol.ReadAsync(new MemoryStream(new byte[] { 4, 0, 0, 0, 2, 0xFF })).AsTask());
    await MustThrow<InvalidDataException>(() => WireProtocol.WriteAsync(new MemoryStream(), new WireMessage(MessageType.Audio, [1, 2, 3])).AsTask());
}

static async Task Authentication()
{
    var approvals = 0;
    using var certificate = CreateCertificate();
    await using var server = new DisplayServer(certificate, new DeviceRegistry(),
        (_, _) => { Interlocked.Increment(ref approvals); return Task.FromResult(true); });
    server.Diagnostic += Console.WriteLine;
    int port = server.StartListener(IPAddress.Loopback, 0, "USB");
    await MustThrow<AuthenticationException>(async () =>
    {
        await using var _ = await Peer.Connect(port, Secret.Create());
    });
    await using var peer = await Peer.Connect(port, server.CertificatePin);
    await peer.Hello(Guid.NewGuid(), credential: Secret.Create());
    Check((await peer.Next()).Type == MessageType.Rejected, "unknown credentials granted a session");
    Check(approvals == 0 && server.Devices.Count == 0, "untrusted client triggered approval or appeared in registry");
}

static async Task Denial()
{
    using var certificate = CreateCertificate();
    await using var server = new DisplayServer(certificate, new DeviceRegistry(), (_, _) => Task.FromResult(false));
    server.Diagnostic += Console.WriteLine;
    int port = server.StartListener(IPAddress.Loopback, 0, "USB");
    string invite = SecretFrom(server.CreateInvitation(IPAddress.Loopback, port));
    await using var original = await Peer.Connect(port, server.CertificatePin);
    await original.Hello(Guid.NewGuid(), invite: invite);
    Check((await original.Next()).Type == MessageType.PairingRequired, "first connection lacked confirmation");
    Check((await original.Next()).Type == MessageType.Rejected, "denied pairing proceeded");
    await using var reuse = await Peer.Connect(port, server.CertificatePin);
    await reuse.Hello(Guid.NewGuid(), invite: invite);
    Check((await reuse.Next()).Type == MessageType.Rejected, "consumed invite reused");
    Check(server.Devices.Count == 0, "denied peer persisted");
}

static async Task CanceledPairing()
{
    var id = Guid.NewGuid();
    string existing = Secret.Create();
    var registry = new DeviceRegistry();
    registry.Trust(id, Peer.Capabilities(), existing);
    var decision = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
    var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var dismissed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    using var certificate = CreateCertificate();
    await using var server = new DisplayServer(certificate, registry, async (_, token) =>
    {
        opened.TrySetResult();
        try { return await decision.Task.WaitAsync(token); }
        finally { if (token.IsCancellationRequested) dismissed.TrySetResult(); }
    });
    int port = server.StartListener(IPAddress.Loopback, 0, "USB");
    var peer = await Peer.Connect(port, server.CertificatePin);
    await using (peer)
    {
        string invite = SecretFrom(server.CreateInvitation(IPAddress.Loopback, port));
        await peer.Hello(id, invite: invite);
        Check((await peer.Next()).Type == MessageType.PairingRequired, "pairing prompt was missing");
        await opened.Task.WaitAsync(TimeSpan.FromSeconds(2));
    }
    await dismissed.Task.WaitAsync(TimeSpan.FromSeconds(2));
    decision.TrySetResult(true);
    Check(registry.Authenticate(id, existing), "disconnected peer changed previously trusted credentials");
    Check(!server.Devices.Single().Connected, "disconnected peer was registered");
}

static async Task IndependentDisplays()
{
    using var certificate = CreateCertificate();
    int approvals = 0;
    await using var server = new DisplayServer(certificate, new DeviceRegistry(),
        (request, _) =>
        {
            Check(request.Capabilities.Width == 1440 && request.Capabilities.Height == 720, "reported dimensions were replaced");
            Interlocked.Increment(ref approvals);
            return Task.FromResult(true);
        });
    server.Diagnostic += Console.WriteLine;
    int port = server.StartListener(IPAddress.Loopback, 0, "USB");
    int wifiPort = server.StartListener(IPAddress.Loopback, 0, "Wi-Fi");
    var firstId = Guid.NewGuid();
    var secondId = Guid.NewGuid();
    await using var first = await Peer.Connect(port, server.CertificatePin);
    await using var second = await Peer.Connect(wifiPort, server.CertificatePin);
    string firstCredential = await Pair(first, server, port, firstId);
    _ = await Pair(second, server, wifiPort, secondId);
    await Eventually(() => server.Devices.Count(device => device.Connected) == 2);
    Check(server.Devices.Single(device => device.Id == secondId).Transport == "Wi-Fi", "listener transport not reported");

    byte[] firstFrame = [0xFF, 0xD8, 1, 0xFF, 0xD9];
    byte[] secondFrame = [0xFF, 0xD8, 2, 0xFF, 0xD9];
    server.SetImage(firstId, firstFrame);
    server.SetImage(secondId, secondFrame);
    Check((await first.Next()).Payload.SequenceEqual(firstFrame), "wrong first image");
    Check((await second.Next()).Payload.SequenceEqual(secondFrame), "wrong second image");
    server.SendAudio(firstId, [0, 0, 0, 0]);
    server.SetAudioEnabled(firstId, true);
    server.SendAudio(firstId, [1, 0, 1, 0]);
    Check((await first.Next()).Payload.SequenceEqual(new byte[] { 1, 0, 1, 0 }), "audio was misrouted or sent before permission");
    server.SetAudioEnabled(firstId, false);
    Check((await first.Next()).Type == MessageType.AudioReset, "muting did not flush audio");
    server.Clear(secondId);
    Check((await second.Next()).Type == MessageType.Clear, "display did not clear");

    await first.DisposeAsync();
    await Eventually(() => server.Devices.Single(device => device.Id == firstId).Connected == false);
    await using var resumed = await Peer.Connect(port, server.CertificatePin);
    await resumed.Hello(firstId, credential: firstCredential);
    Check((await resumed.Next()).Type == MessageType.Accepted, "resume required re-pairing");
    Check((await resumed.Next()).Payload.SequenceEqual(firstFrame), "resume lost the static frame");
    Check(approvals == 2, "resume requested extra approval");
    server.Revoke(firstId);
    await using var revoked = await Peer.Connect(port, server.CertificatePin);
    await revoked.Hello(firstId, credential: firstCredential);
    Check((await revoked.Next()).Type == MessageType.Rejected, "revoked credentials were accepted");
}

static Task Persistence()
{
    var path = Path.Combine(Path.GetTempPath(), $"ud-test-{Guid.NewGuid():N}.json");
    try
    {
        var registry = new DeviceRegistry(path);
        var id = Guid.NewGuid();
        string credential = Secret.Create();
        registry.Trust(id, Peer.Capabilities(), credential);
        registry.SaveProfile(id, new DeviceProfile(Fit: "Crop", Rotation: 90, ResumeContent: true, LastContent: "sample.png"));
        var restarted = new DeviceRegistry(path);
        Check(restarted.Authenticate(id, credential), "credential lost");
        Check(!File.ReadAllText(path).Contains(credential, StringComparison.Ordinal), "stored raw credential");
        var profile = restarted.GetProfile(id);
        Check(profile is { Fit: "Crop", Rotation: 90, ResumeContent: true, LastContent: "sample.png" }, "profile lost");
        restarted.Revoke(id);
        Check(!new DeviceRegistry(path).Authenticate(id, credential), "revoke was not persisted");
    }
    finally { File.Delete(path); }
    return Task.CompletedTask;
}

static string SecretFrom(string invitation) => invitation.Split(':')[4];

static async Task<string> Pair(Peer peer, DisplayServer server, int port, Guid id)
{
    await peer.Hello(id, invite: SecretFrom(server.CreateInvitation(IPAddress.Loopback, port)));
    Check((await peer.Next()).Type == MessageType.PairingRequired, "missing pairing notice");
    var accepted = await peer.Next();
    Check(accepted.Type == MessageType.Accepted, "pairing failed");
    using var payload = JsonDocument.Parse(accepted.Payload);
    return payload.RootElement.GetProperty("credential").GetString()!;
}

static X509Certificate2 CreateCertificate()
{
    byte[] data = HostCertificate.CreatePkcs12();
    try { return HostCertificate.LoadPkcs12(data); }
    finally { CryptographicOperations.ZeroMemory(data); }
}

static async Task Eventually(Func<bool> condition)
{
    using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(4));
    while (!condition()) await Task.Delay(20, deadline.Token);
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static async Task MustThrow<T>(Func<Task> run) where T : Exception
{
    try { await run(); }
    catch (T) { return; }
    throw new InvalidOperationException($"Expected {typeof(T).Name}");
}

sealed class Peer(TcpClient socket, SslStream stream) : IAsyncDisposable
{
    public static async Task<Peer> Connect(int port, string pin)
    {
        var socket = new TcpClient();
        await socket.ConnectAsync(IPAddress.Loopback, port);
        var stream = new SslStream(socket.GetStream(), leaveInnerStreamOpen: false, (_, cert, _, _) =>
            cert is not null && Secret.Encode(SHA256.HashData(cert.GetRawCertData())) == pin);
        try
        {
            await stream.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
            {
                TargetHost = "Universal Display", EnabledSslProtocols = SslProtocols.Tls12
            });
            return new Peer(socket, stream);
        }
        catch { await stream.DisposeAsync(); socket.Dispose(); throw; }
    }

    public static DeviceCapabilities Capabilities() => DeviceCapabilities.Parse(JsonSerializer.SerializeToElement(new
    {
        manufacturer = "Fixture", model = "Display", width = 1440, height = 720, apiLevel = 24
    }));

    public ValueTask Hello(Guid id, string? invite = null, string? credential = null) =>
        WireProtocol.WriteAsync(stream, WireMessage.Json(MessageType.Hello,
            new { version = 1, deviceId = id, invite, credential, capabilities = Capabilities().Data }));

    public async Task<WireMessage> Next()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (await WireProtocol.ReadAsync(stream, timeout.Token) is { } message)
        {
            if (message.Type != MessageType.Ping) return message;
            await WireProtocol.WriteAsync(stream, new WireMessage(MessageType.Pong, message.Payload), timeout.Token);
        }
        throw new EndOfStreamException();
    }

    public async ValueTask DisposeAsync()
    {
        await stream.DisposeAsync();
        socket.Dispose();
    }
}
