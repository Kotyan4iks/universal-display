using System.Buffers;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.WebSockets;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace UniversalDisplay.Media;

internal sealed class EdgeSession : IAsyncDisposable
{
    private static readonly JsonSerializerOptions WireOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
    private readonly DirectoryInfo _profile;
    private readonly Process _edge;
    private readonly ClientWebSocket _socket;
    private readonly CancellationTokenRegistration _lifetime;
    private readonly ConcurrentDictionary<int, TaskCompletionSource<JsonElement>> _pending = new();
    private readonly SemaphoreSlim _writer = new(1, 1);
    private readonly Task _receiver;
    private int _nextId;
    private int _stopped;

    private EdgeSession(DirectoryInfo profile, Process edge, ClientWebSocket socket, CancellationToken token)
    {
        _profile = profile;
        _edge = edge;
        _socket = socket;
        _lifetime = token.Register(_socket.Abort);
        _receiver = ReadMessagesAsync();
    }

    public Action<JsonElement>? OnEvent { get; set; }

    public static async Task<EdgeSession> StartAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var executable = MediaTools.FindEdge();
        var profile = Directory.CreateTempSubdirectory("UniversalDisplay-Flash-");
        var socket = new ClientWebSocket();
        socket.Options.Proxy = new WebProxy();
        Process? edge = null;
        try
        {
            var start = new ProcessStartInfo(executable)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                WorkingDirectory = Path.GetDirectoryName(executable)!
            };
            foreach (var argument in new[]
            {
                "--headless", "--no-first-run", "--no-default-browser-check",
                "--disable-features=HttpsUpgrades,msEdgeSidebarV2", "--disable-background-networking",
                "--disable-component-update", "--disable-extensions", "--disable-sync", "--disable-default-apps",
                "--disable-quic", "--deny-permission-prompts", "--mute-audio", "--disable-gpu",
                "--force-webrtc-ip-handling-policy=disable_non_proxied_udp",
                "--host-resolver-rules=MAP * ~NOTFOUND", "--proxy-server=http://universaldisplay-egress.invalid:80",
                "--proxy-bypass-list=<-loopback>", "--remote-debugging-address=127.0.0.1", "--remote-debugging-port=0",
                $"--user-data-dir={profile.FullName}", "about:blank"
            })
                start.ArgumentList.Add(argument);

            edge = Process.Start(start) ?? throw new InvalidOperationException("Could not start Microsoft Edge.");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            var address = await WaitForEndpointAsync(edge, profile.FullName, timeout.Token).ConfigureAwait(false);
            await socket.ConnectAsync(address, timeout.Token).ConfigureAwait(false);
            return new EdgeSession(profile, edge, socket, token);
        }
        catch (OperationCanceledException ex) when (!token.IsCancellationRequested)
        {
            CleanFailedStart(edge, socket, profile);
            throw new TimeoutException("Microsoft Edge did not open its isolated control endpoint.", ex);
        }
        catch
        {
            CleanFailedStart(edge, socket, profile);
            throw;
        }
    }

    public async Task<JsonElement> SendAsync(string method, object? arguments, string? session, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (_receiver.IsCompleted)
            throw new InvalidOperationException("The private Edge connection closed.");
        var id = Interlocked.Increment(ref _nextId);
        var command = JsonSerializer.SerializeToUtf8Bytes(
            new { id, method, @params = arguments, sessionId = session }, WireOptions);
        var reply = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[id] = reply;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            await _writer.WaitAsync(timeout.Token).ConfigureAwait(false);
            try
            {
                await _socket.SendAsync(command.AsMemory(), WebSocketMessageType.Text, true, timeout.Token)
                    .ConfigureAwait(false);
            }
            finally
            {
                _writer.Release();
            }

            var message = await reply.Task.WaitAsync(timeout.Token).ConfigureAwait(false);
            if (message.TryGetProperty("error", out var error))
                throw new InvalidOperationException($"Edge could not run {method}: {error.GetProperty("message").GetString()}");
            return message.GetProperty("result");
        }
        catch (Exception ex) when (ex is IOException or WebSocketException)
        {
            token.ThrowIfCancellationRequested();
            throw new InvalidOperationException($"Microsoft Edge closed its connection during {method}.", ex);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new TimeoutException($"Microsoft Edge did not respond to {method}.");
        }
        finally
        {
            _pending.TryRemove(id, out _);
        }
    }

    public void Stop()
    {
        if (Interlocked.Exchange(ref _stopped, 1) != 0)
            return;
        _socket.Abort();
        StopProcess(_edge);
    }

    public async ValueTask DisposeAsync()
    {
        _lifetime.Dispose();
        Stop();
        await _receiver.ConfigureAwait(false);
        _socket.Dispose();
        _writer.Dispose();
        _edge.WaitForExit(2000);
        _edge.Dispose();
        TryRemoveProfile(_profile);
    }

    private static async Task<Uri> WaitForEndpointAsync(Process edge, string profile, CancellationToken token)
    {
        var endpointFile = Path.Combine(profile, "DevToolsActivePort");
        while (true)
        {
            token.ThrowIfCancellationRequested();
            if (edge.HasExited)
                throw new InvalidOperationException("Microsoft Edge exited before enabling isolated Flash playback.");

            var lines = File.Exists(endpointFile)
                ? await File.ReadAllLinesAsync(endpointFile, token).ConfigureAwait(false)
                : [];
            const string browserPath = "/devtools/browser/";
            if (lines.Length >= 2 &&
                int.TryParse(lines[0], NumberStyles.None, CultureInfo.InvariantCulture, out var port) &&
                port is >= 1 and <= 65535 && lines[1].StartsWith(browserPath, StringComparison.Ordinal) &&
                Guid.TryParseExact(lines[1].AsSpan(browserPath.Length), "D", out var browserId))
            {
                return new Uri($"ws://127.0.0.1:{port}{browserPath}{browserId:D}");
            }

            await Task.Delay(30, token).ConfigureAwait(false);
        }
    }

    private async Task ReadMessagesAsync()
    {
        Exception? error = null;
        try
        {
            var buffer = new byte[64 * 1024];
            var message = new ArrayBufferWriter<byte>();
            while (_socket.State == WebSocketState.Open)
            {
                var packet = await _socket.ReceiveAsync(buffer.AsMemory(), CancellationToken.None).ConfigureAwait(false);
                if (packet.MessageType == WebSocketMessageType.Close)
                    break;
                if (packet.MessageType != WebSocketMessageType.Text)
                    throw new InvalidDataException("Edge DevTools sent an invalid response.");
                message.Write(buffer.AsSpan(0, packet.Count));
                if (message.WrittenCount > 16 * 1024 * 1024)
                    throw new InvalidDataException("An Edge DevTools response exceeded the size limit.");
                if (!packet.EndOfMessage)
                    continue;

                using var json = JsonDocument.Parse(message.WrittenMemory);
                var root = json.RootElement;
                if (root.TryGetProperty("id", out var id))
                {
                    if (_pending.TryGetValue(id.GetInt32(), out var reply))
                        reply.TrySetResult(root.Clone());
                }
                else
                {
                    OnEvent?.Invoke(root);
                }
                message.ResetWrittenCount();
            }
        }
        catch (Exception ex) when (ex is IOException or WebSocketException or ObjectDisposedException or
            JsonException or OperationCanceledException)
        {
            error = ex;
        }
        finally
        {
            foreach (var pending in _pending.Values)
                pending.TrySetException(new IOException("The private Edge connection closed.", error));
        }
    }

    private static void CleanFailedStart(Process? edge, ClientWebSocket socket, DirectoryInfo profile)
    {
        socket.Dispose();
        if (edge is not null)
        {
            StopProcess(edge);
            edge.WaitForExit(2000);
            edge.Dispose();
        }
        TryRemoveProfile(profile);
    }

    private static void StopProcess(Process process)
    {
        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException) { }
        catch (Win32Exception) when (process.HasExited) { }
    }

    private static void TryRemoveProfile(DirectoryInfo profile)
    {
        try { profile.Delete(recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
