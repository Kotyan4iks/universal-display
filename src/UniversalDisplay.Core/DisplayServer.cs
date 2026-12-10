using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;

namespace UniversalDisplay.Core;

public sealed record PairingRequest(Guid Id, DeviceCapabilities Capabilities, string Transport, IPAddress RemoteAddress);

public sealed record DeviceSnapshot(Guid Id, DeviceCapabilities Capabilities, DeviceProfile Profile,
    string? Transport, DateTimeOffset LastSeen, double? RoundTripMs, long SentBytes, long DroppedFrames)
{
    public bool Connected => Transport is not null;
}

public sealed record SessionMetrics(string Transport, double? RoundTripMs, long SentBytes, long DroppedFrames);

public sealed class DisplayServer : IAsyncDisposable
{
    private readonly object gate = new();
    private readonly X509Certificate2 certificate;
    private readonly DeviceRegistry registry;
    private readonly Func<PairingRequest, CancellationToken, Task<bool>> approve;
    private readonly CancellationTokenSource lifetime = new();
    private readonly SemaphoreSlim connectionLimit = new(24);
    private readonly Dictionary<string, Listener> listeners = new();
    private readonly List<Listener> retiredListeners = new();
    private readonly Dictionary<string, Invitation> invitations = new();
    private readonly Dictionary<Guid, DisplayConnection> sessions = new();
    private readonly Dictionary<Guid, Output> outputs = new();
    private readonly HashSet<Task> connections = new();
    private bool disposed;

    public string CertificatePin { get; }
    public event Action? Changed;
    public event Action<string>? Diagnostic;

    public DisplayServer(X509Certificate2 certificate, DeviceRegistry registry,
        Func<PairingRequest, CancellationToken, Task<bool>> approve)
    {
        this.certificate = certificate;
        this.registry = registry;
        this.approve = approve;
        CertificatePin = Secret.Encode(SHA256.HashData(certificate.RawData));
    }

    public IReadOnlyList<DeviceSnapshot> Devices
    {
        get
        {
            lock (gate)
            {
                return registry.List().Select(device =>
                {
                    var session = sessions.GetValueOrDefault(device.Id);
                    return new DeviceSnapshot(device.Id, DeviceCapabilities.Parse(device.Capabilities), device.Profile,
                        session?.Transport, device.LastSeen, session?.RoundTripMs, session?.SentBytes ?? 0, session?.DroppedFrames ?? 0);
                }).ToArray();
            }
        }
    }

    public int StartListener(IPAddress address, int port, string transport)
    {
        if (transport is not ("USB" or "Wi-Fi")) throw new ArgumentOutOfRangeException(nameof(transport));
        if (address.AddressFamily != AddressFamily.InterNetwork || address.Equals(IPAddress.Any))
            throw new ArgumentException("Select a specific IPv4 interface.", nameof(address));
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (listeners.ContainsKey(transport)) throw new InvalidOperationException("The listener is already running.");
            var socket = new TcpListener(address, port) { ExclusiveAddressUse = true };
            socket.Start(16);
            var listener = new Listener(socket, transport, lifetime.Token);
            listeners.Add(transport, listener);
            listener.Work = AcceptAsync(listener);
            return listener.Endpoint.Port;
        }
    }

    public void StopListener(string transport)
    {
        lock (gate)
        {
            if (!listeners.Remove(transport, out var listener)) return;
            listener.Stop();
            retiredListeners.Add(listener);
            RemoveInvalidInvitations(DateTimeOffset.UtcNow);
        }
    }

    public string CreateInvitation(IPAddress address, int port)
    {
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            var endpoint = new IPEndPoint(address, port);
            var listener = listeners.Values.SingleOrDefault(value => value.Endpoint.Equals(endpoint))
                ?? throw new InvalidOperationException("The address is not listening.");
            var now = DateTimeOffset.UtcNow;
            RemoveInvalidInvitations(now);
            if (invitations.Count >= 12)
                invitations.Remove(invitations.MinBy(entry => entry.Value.Expires).Key);
            string value = Secret.Create();
            invitations.Add(value, new Invitation(listener, now.AddMinutes(5)));
            return FormattableString.Invariant($"ud1:{address}:{port}:{CertificatePin}:{value}");
        }
    }

    private void RemoveInvalidInvitations(DateTimeOffset now)
    {
        foreach (var key in invitations.Where(entry => entry.Value.Expires <= now ||
                 entry.Value.Listener.Token.IsCancellationRequested).Select(entry => entry.Key).ToArray())
            invitations.Remove(key);
    }

    public byte[]? GetImage(Guid id)
    {
        lock (gate) return outputs.GetValueOrDefault(id)?.Image;
    }

    public SessionMetrics? GetMetrics(Guid id)
    {
        lock (gate) return sessions.GetValueOrDefault(id) is { } session
            ? new SessionMetrics(session.Transport, session.RoundTripMs, session.SentBytes, session.DroppedFrames)
            : null;
    }

    public void SetImage(Guid id, byte[] bytes) => PublishImage(id, bytes, deduplicate: true);

    public void SetFrame(Guid id, byte[] bytes) => PublishImage(id, bytes, deduplicate: false);

    private void PublishImage(Guid id, byte[] bytes, bool deduplicate)
    {
        if (bytes.Length is 0 or > WireProtocol.MaximumImageBytes) throw new ArgumentException("Invalid image size.", nameof(bytes));
        lock (gate)
        {
            if (disposed || !registry.Contains(id)) return;
            var output = GetOutput(id);
            if (deduplicate && output.Image is { } current && current.AsSpan().SequenceEqual(bytes)) return;
            output.Image = bytes;
            if (sessions.TryGetValue(id, out var session)) session.SetImage(bytes);
        }
    }

    public void Clear(Guid id)
    {
        lock (gate)
        {
            if (outputs.TryGetValue(id, out var output)) output.Image = null;
            if (sessions.TryGetValue(id, out var session)) session.Clear();
        }
    }

    public void SetAudioEnabled(Guid id, bool enabled)
    {
        lock (gate)
        {
            if (disposed || !registry.Contains(id)) return;
            GetOutput(id).AudioAllowed = enabled;
            if (!enabled && sessions.TryGetValue(id, out var session)) session.ResetAudio();
        }
    }

    public bool IsAudioEnabled(Guid id)
    {
        lock (gate) return outputs.GetValueOrDefault(id)?.AudioAllowed ?? false;
    }

    public void ResetAudio(Guid id)
    {
        lock (gate)
            if (sessions.TryGetValue(id, out var session)) session.ResetAudio();
    }

    public void SendAudio(Guid id, byte[] bytes)
    {
        if (bytes.Length is 0 or > 19_200 || bytes.Length % 4 != 0)
            throw new ArgumentException("Invalid PCM packet size.", nameof(bytes));
        lock (gate)
        {
            if (outputs.GetValueOrDefault(id)?.AudioAllowed == true && sessions.TryGetValue(id, out var session))
                session.SendAudio(bytes);
        }
    }

    public bool Revoke(Guid id)
    {
        lock (gate)
        {
            if (!registry.Revoke(id)) return false;
            if (sessions.Remove(id, out var session)) session.Stop();
            outputs.Remove(id);
        }
        Changed?.Invoke();
        return true;
    }

    private Output GetOutput(Guid id)
    {
        if (!outputs.TryGetValue(id, out var output)) outputs.Add(id, output = new Output());
        return output;
    }

    private async Task AcceptAsync(Listener listener)
    {
        try
        {
            while (!listener.Token.IsCancellationRequested)
            {
                var client = await listener.Socket.AcceptTcpClientAsync(listener.Token).ConfigureAwait(false);
                if (!connectionLimit.Wait(0))
                {
                    client.Dispose();
                    continue;
                }
                lock (gate)
                {
                    var task = HandleAsync(client, listener);
                    connections.Add(task);
                    _ = task.ContinueWith(completed =>
                    {
                        lock (gate) connections.Remove(completed);
                        if (completed.IsFaulted)
                            Diagnostic?.Invoke($"Session stopped ({completed.Exception?.GetBaseException().GetType().Name}).");
                    }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
                }
            }
        }
        catch (OperationCanceledException) when (listener.Token.IsCancellationRequested) { }
        catch (SocketException) when (listener.Token.IsCancellationRequested) { }
        catch (ObjectDisposedException) when (listener.Token.IsCancellationRequested) { }
        catch (SocketException exception)
        {
            Diagnostic?.Invoke($"{listener.Transport} listener stopped ({exception.SocketErrorCode}).");
        }
    }

    private async Task HandleAsync(TcpClient client, Listener listener)
    {
        await Task.Yield();
        using var ownedClient = client;
        try
        {
            client.NoDelay = true;
            var endpoint = (IPEndPoint)client.Client.RemoteEndPoint!;
            await using var secure = new SslStream(client.GetStream());
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(listener.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            await secure.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
            {
                ServerCertificate = certificate,
                EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13
            }, timeout.Token).ConfigureAwait(false);

            var wire = await WireProtocol.ReadAsync(secure, timeout.Token).ConfigureAwait(false);
            if (wire is not { Type: MessageType.Hello } message) return;
            var hello = JsonSerializer.Deserialize<Hello>(message.Payload, WireProtocol.JsonOptions);
            if (hello is null || hello.DeviceId == Guid.Empty || hello.Capabilities.ValueKind != JsonValueKind.Object ||
                (hello.Credential is null) == (hello.Invite is null))
            {
                await Reject(secure, "invalid", timeout.Token).ConfigureAwait(false);
                return;
            }
            if (hello.Version != WireProtocol.Version)
            {
                await Reject(secure, "version", timeout.Token).ConfigureAwait(false);
                return;
            }

            var capabilities = DeviceCapabilities.Parse(hello.Capabilities);
            string? newCredential = null;
            if (hello.Invite is { } invite)
            {
                if (!ConsumeInvite(invite, listener))
                {
                    await Reject(secure, "untrusted", timeout.Token).ConfigureAwait(false);
                    return;
                }
                timeout.CancelAfter(TimeSpan.FromSeconds(75));
                await WireProtocol.WriteAsync(secure, WireMessage.Empty(MessageType.PairingRequired), timeout.Token).ConfigureAwait(false);
                bool? granted = await WaitForApprovalAsync(secure,
                    new PairingRequest(hello.DeviceId, capabilities, listener.Transport, endpoint.Address), timeout.Token)
                    .ConfigureAwait(false);
                if (granted is null) return;
                if (granted == false)
                {
                    await Reject(secure, "denied", timeout.Token).ConfigureAwait(false);
                    return;
                }
                newCredential = Secret.Create();
            }

            timeout.Token.ThrowIfCancellationRequested();
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            using var session = new DisplayConnection(hello.DeviceId, listener.Transport, secure, listener.Token);
            string? denial = Register(session, capabilities, hello.Credential, newCredential);
            if (denial is not null)
            {
                await Reject(secure, denial, timeout.Token).ConfigureAwait(false);
                return;
            }
            try
            {
                await WireProtocol.WriteAsync(secure, WireMessage.Json(MessageType.Accepted, new
                {
                    version = WireProtocol.Version, transport = listener.Transport, credential = newCredential
                }), timeout.Token).ConfigureAwait(false);
                Changed?.Invoke();
                await session.RunAsync(report => UpdateCapabilities(session, report)).ConfigureAwait(false);
            }
            finally
            {
                bool removed = false;
                lock (gate)
                    if (sessions.GetValueOrDefault(session.Id) == session) removed = sessions.Remove(session.Id);
                if (removed) Changed?.Invoke();
            }
        }
        catch (OperationCanceledException) { }
        catch (AuthenticationException exception)
        {
            Diagnostic?.Invoke($"{listener.Transport} TLS handshake failed. {exception.GetBaseException().Message}");
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or SocketException
            or JsonException or UnauthorizedAccessException)
        {
            Diagnostic?.Invoke($"{listener.Transport} connection closed ({exception.GetType().Name}).");
        }
        finally { connectionLimit.Release(); }
    }

    private async Task<bool?> WaitForApprovalAsync(Stream secure, PairingRequest request, CancellationToken token)
    {
        using var pending = CancellationTokenSource.CreateLinkedTokenSource(token);
        // The protocol is silent on the client side during approval. Even a single byte
        // or EOF ends the pending request before it can replace a trusted session.
        Task<int> peer = secure.ReadAsync(new byte[1].AsMemory(), pending.Token).AsTask();
        bool? verdict = null;
        try
        {
            Task<bool> choice = approve(request, pending.Token).WaitAsync(pending.Token);
            if (await Task.WhenAny(choice, peer).ConfigureAwait(false) == choice)
                verdict = await choice.ConfigureAwait(false);
        }
        finally
        {
            await pending.CancelAsync().ConfigureAwait(false);
            try
            {
                _ = await peer.ConfigureAwait(false);
                verdict = null;
            }
            catch (OperationCanceledException) when (pending.IsCancellationRequested) { }
        }
        token.ThrowIfCancellationRequested();
        return verdict;
    }

    private bool ConsumeInvite(string invite, Listener listener)
    {
        if (!Secret.TryDecode(invite, out _)) return false;
        lock (gate)
        {
            RemoveInvalidInvitations(DateTimeOffset.UtcNow);
            return invitations.TryGetValue(invite, out var entry) && entry.Listener == listener && invitations.Remove(invite);
        }
    }

    private string? Register(DisplayConnection session, DeviceCapabilities capabilities,
        string? credential, string? newCredential)
    {
        lock (gate)
        {
            if (disposed) return "busy";
            if (newCredential is null && (credential is null || !registry.Authenticate(session.Id, credential))) return "untrusted";
            var previous = sessions.GetValueOrDefault(session.Id);
            if (previous?.Transport == "USB" && session.Transport == "Wi-Fi") return "busy";

            if (newCredential is not null)
            {
                registry.Trust(session.Id, capabilities, newCredential);
                if (outputs.TryGetValue(session.Id, out var output)) output.AudioAllowed = false;
            }
            else registry.UpdateCapabilities(session.Id, capabilities);
            previous?.Stop();
            sessions[session.Id] = session;
            if (outputs.GetValueOrDefault(session.Id)?.Image is { } image) session.SetImage(image);
            return null;
        }
    }

    private void UpdateCapabilities(DisplayConnection session, DeviceCapabilities capabilities)
    {
        lock (gate)
        {
            if (sessions.GetValueOrDefault(session.Id) != session) return;
            registry.UpdateCapabilities(session.Id, capabilities);
        }
        Changed?.Invoke();
    }

    private static ValueTask Reject(Stream secure, string reason, CancellationToken token) =>
        WireProtocol.WriteAsync(secure, WireMessage.Json(MessageType.Rejected, new { reason }), token);

    public async ValueTask DisposeAsync()
    {
        Listener[] ownedListeners;
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            lifetime.Cancel();
            ownedListeners = [.. listeners.Values, .. retiredListeners];
            foreach (var listener in listeners.Values) listener.Stop();
            listeners.Clear();
            retiredListeners.Clear();
            invitations.Clear();
        }
        await Task.WhenAll(ownedListeners.Select(listener => listener.Work)).ConfigureAwait(false);
        Task[] ownedConnections;
        lock (gate) ownedConnections = [.. connections];
        try { await Task.WhenAll(ownedConnections).ConfigureAwait(false); }
        finally
        {
            foreach (var listener in ownedListeners) listener.Dispose();
            connectionLimit.Dispose();
            lifetime.Dispose();
        }
    }

    private sealed class Listener(TcpListener socket, string transport, CancellationToken parent) : IDisposable
    {
        private readonly CancellationTokenSource lifetime = CancellationTokenSource.CreateLinkedTokenSource(parent);
        public TcpListener Socket { get; } = socket;
        public IPEndPoint Endpoint { get; } = (IPEndPoint)socket.LocalEndpoint;
        public string Transport { get; } = transport;
        public CancellationToken Token => lifetime.Token;
        public Task Work { get; set; } = Task.CompletedTask;

        public void Stop()
        {
            lifetime.Cancel();
            Socket.Stop();
        }

        public void Dispose() => lifetime.Dispose();
    }

    private sealed record Invitation(Listener Listener, DateTimeOffset Expires);
    private sealed record Hello(int Version, Guid DeviceId, JsonElement Capabilities, string? Invite, string? Credential);
    private sealed class Output
    {
        public byte[]? Image { get; set; }
        public bool AudioAllowed { get; set; }
    }
}
