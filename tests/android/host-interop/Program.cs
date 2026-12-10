using System.Diagnostics;
using System.Net;
using UniversalDisplay.Core;

using var certificate = HostCertificate.LoadPkcs12(HostCertificate.CreatePkcs12());
int approvals = 0;
await using var server = new DisplayServer(certificate, new DeviceRegistry(), (request, _) =>
{
    Require(request.Capabilities.Width == 1280 && request.Capabilities.Height == 720 && request.Capabilities.Data.GetProperty("apiLevel").GetInt32() == 24, "Initial client capabilities did not reach approval");
    Interlocked.Increment(ref approvals);
    return Task.FromResult(true);
});
int port = server.StartListener(IPAddress.Loopback, 0, "USB");
var start = new ProcessStartInfo(args[0]) { RedirectStandardInput = true, RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
start.ArgumentList.Add("-cp");
start.ArgumentList.Add(args[1]);
start.ArgumentList.Add("org.universaldisplay.client.JavaClientCheck");
using var client = Process.Start(start) ?? throw new Exception("Java fixture did not launch");
try
{
    await client.StandardInput.WriteLineAsync(server.CreateInvitation(IPAddress.Loopback, port));
    await Phase("paired");
    await Until(() => server.Devices.Count == 1 && server.Devices[0].Capabilities.Width == 720);
    var id = server.Devices.Single().Id;
    byte[] image = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jRioAAAAASUVORK5CYII=");
    server.SetImage(id, image);
    await Phase("image-and-heartbeat");
    await Until(() => server.Devices.Single().RoundTripMs is not null);
    server.SetAudioEnabled(id, true);
    server.SendAudio(id, [2, 0, 3, 0]);
    await Phase("pcm");
    server.SetAudioEnabled(id, false);
    await Phase("audio-reset");
    server.Clear(id);
    await Phase("clear");
    await Until(() => !server.Devices.Single().Connected);
    server.SetImage(id, image);
    await client.StandardInput.WriteLineAsync("resume");
    await Phase("resumed-and-replayed");
    Require(approvals == 1, "Trusted resume triggered a second pairing request");
    Require(server.Revoke(id), "Host did not revoke the fixture client");
    await Phase("revoked");
    await client.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(6));
    Require(client.ExitCode == 0, "Java fixture exited unsuccessfully");
    Console.WriteLine("PASS real C# DisplayServer ↔ Android Java transport: approval, capability update, PNG, Ping/Pong, PCM, reset, clear, replay on trusted resume, revoke");
}
finally
{
    if (!client.HasExited) client.Kill();
}

async Task Phase(string expected)
{
    string? line = await client.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(10));
    Require(line == expected, $"Expected the Java fixture phase {expected}");
}

static async Task Until(Func<bool> ready)
{
    using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
    while (!ready()) await Task.Delay(20, deadline.Token);
}

static void Require(bool observed, string failure)
{
    if (!observed) throw new InvalidOperationException(failure);
}
