using System.Diagnostics;
using System.IO;

namespace UniversalDisplay.Host;

public sealed record AdbDevice(string Serial, string State, string Model)
{
    public override string ToString() => Model.Length > 0 ? $"{Model} · {State} · {Serial}" : $"{Serial} · {State}";
}

public sealed class AdbLink : IAsyncDisposable
{
    public const int AndroidPort = 43117;
    private readonly object gate = new();
    private readonly CancellationTokenSource lifetime = new();
    private readonly int hostPort;
    private readonly string executable;
    private readonly string serial;
    private readonly Action<string> diagnostic;
    private Task? connecting;
    private Task? maintenance;
    private bool installedMapping;
    private bool disposed;

    public AdbLink(string executable, string serial, int hostPort, Action<string> diagnostic)
    {
        this.executable = executable;
        this.serial = serial;
        this.hostPort = hostPort;
        this.diagnostic = diagnostic;
    }

    public static string? FindExecutable()
    {
        var direct = Environment.GetEnvironmentVariable("UNIVERSAL_DISPLAY_ADB");
        if (direct is not null && File.Exists(direct)) return direct;
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var local = Path.Combine(directory.FullName, ".deps", "android-sdk", "platform-tools", "adb.exe");
            if (File.Exists(local)) return local;
        }
        string?[] paths = [AppContext.BaseDirectory, Environment.GetEnvironmentVariable("ANDROID_HOME"),
            Environment.GetEnvironmentVariable("ANDROID_SDK_ROOT"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Android", "Sdk")];
        foreach (var directory in paths.OfType<string>())
        {
            foreach (var candidate in new[] { Path.Combine(directory, "adb.exe"), Path.Combine(directory, "platform-tools", "adb.exe") })
                if (File.Exists(candidate)) return candidate;
        }
        foreach (string directory in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
        {
            if (string.IsNullOrWhiteSpace(directory)) continue;
            string candidate = Path.Combine(directory.Trim('"'), "adb.exe");
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    public static async Task<IReadOnlyList<AdbDevice>> ScanAsync(string adb, CancellationToken token) =>
        ParseDeviceList(await RunAsync(adb, ["devices", "-l"], token).ConfigureAwait(false));

    public static IReadOnlyList<AdbDevice> ParseDeviceList(string output)
    {
        var devices = new List<AdbDevice>();
        foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (line.StartsWith("List of devices", StringComparison.Ordinal) || line.StartsWith('*')) continue;
            string[] parts = line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) continue;
            string model = parts.FirstOrDefault(part => part.StartsWith("model:", StringComparison.Ordinal))?[6..].Replace('_', ' ') ?? "";
            devices.Add(new AdbDevice(parts[0], parts[1], model));
        }
        return devices;
    }

    public Task ConnectAsync(string invitation, CancellationToken token)
    {
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (connecting is { IsCompleted: false }) throw new InvalidOperationException("USB is already connecting.");
            return connecting = ConnectCoreAsync(invitation, token);
        }
    }

    private async Task ConnectCoreAsync(string invitation, CancellationToken token)
    {
        using var setup = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token, token);
        await EnsureMappingAsync(setup.Token).ConfigureAwait(false);
        lock (gate)
        {
            setup.Token.ThrowIfCancellationRequested();
            maintenance ??= MaintainAsync();
        }
        await RunForDeviceAsync(["shell", "am", "start", "-n", "org.universaldisplay.client/.MainActivity",
            "--es", "ud_invite", invitation], setup.Token).ConfigureAwait(false);
    }

    public static async Task InstallAsync(string adb, string serial, string apk, CancellationToken token)
    {
        await RunAsync(adb, ["-s", serial, "install", "-r", Path.GetFullPath(apk)], token).ConfigureAwait(false);
    }

    private async Task EnsureMappingAsync(CancellationToken token)
    {
        string reverse = await RunForDeviceAsync(["reverse", "--list"], token).ConfigureAwait(false);
        if (HasRoute(reverse)) return;
        // The ADB daemon can finish the operation just as its command is being canceled.
        // On close, query the actual mapping before removing anything.
        installedMapping = true;
        await RunForDeviceAsync(["reverse", "--no-rebind", $"tcp:{AndroidPort}", $"tcp:{hostPort}"], token).ConfigureAwait(false);
    }

    private bool HasRoute(string mappings) => mappings.Split('\n', StringSplitOptions.TrimEntries)
        .Any(line => line.EndsWith($"tcp:{AndroidPort} tcp:{hostPort}", StringComparison.Ordinal));

    private async Task MaintainAsync()
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(4));
        bool present = true;
        try
        {
            while (await timer.WaitForNextTickAsync(lifetime.Token).ConfigureAwait(false))
            {
                try
                {
                    await EnsureMappingAsync(lifetime.Token).ConfigureAwait(false);
                    if (!present) diagnostic("USB tunnel restored.");
                    present = true;
                }
                catch (Exception error) when (error is IOException or InvalidOperationException or TimeoutException)
                {
                    if (present) diagnostic("USB tunnel disconnected.");
                    present = false;
                }
            }
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
    }

    private Task<string> RunForDeviceAsync(string[] args, CancellationToken token) =>
        RunAsync(executable, ["-s", serial, .. args], token);

    private static async Task<string> RunAsync(string adb, string[] arguments, CancellationToken token)
    {
        if (!File.Exists(adb)) throw new FileNotFoundException("Choose adb.exe from Android SDK Platform-Tools.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        var start = new ProcessStartInfo(adb)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new IOException("ADB did not start.");
        var stdout = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var stderr = process.StandardError.ReadToEndAsync(timeout.Token);
        try
        {
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            string output = await stdout.ConfigureAwait(false);
            string error = await stderr.ConfigureAwait(false);
            if (process.ExitCode != 0 || output.Contains("Error type", StringComparison.Ordinal) ||
                output.Contains("Failure [", StringComparison.Ordinal))
                throw new IOException($"ADB failed. {Redact(string.IsNullOrWhiteSpace(error) ? output : error)}");
            return output;
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited) process.Kill();
            token.ThrowIfCancellationRequested();
            throw new TimeoutException("ADB did not respond within 20 seconds.");
        }
    }

    private static string Redact(string output) =>
        System.Text.RegularExpressions.Regex.Replace(output, @"ud1:[0-9.]+:[0-9]+:[A-Za-z0-9_-]+:[A-Za-z0-9_-]+", "[invite]").Trim();

    public async ValueTask DisposeAsync()
    {
        Task? setup;
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            setup = connecting;
        }
        await lifetime.CancelAsync().ConfigureAwait(false);
        try
        {
            if (setup is not null) await ObserveStopAsync(setup).ConfigureAwait(false);
            if (maintenance is not null) await ObserveStopAsync(maintenance).ConfigureAwait(false);
            if (installedMapping)
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                try
                {
                    var mappings = await RunForDeviceAsync(["reverse", "--list"], timeout.Token).ConfigureAwait(false);
                    if (HasRoute(mappings))
                        await RunForDeviceAsync(["reverse", "--remove", $"tcp:{AndroidPort}"], timeout.Token).ConfigureAwait(false);
                }
                catch (Exception error) when (error is IOException or InvalidOperationException or OperationCanceledException or TimeoutException) { }
            }
        }
        finally { lifetime.Dispose(); }
    }

    private static async Task ObserveStopAsync(Task operation)
    {
        try { await operation.ConfigureAwait(false); }
        catch (Exception error) when (error is IOException or InvalidOperationException or OperationCanceledException
            or TimeoutException or System.ComponentModel.Win32Exception) { }
    }
}
