using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace UniversalDisplay.Audio.Tests;

internal sealed class ToneFixture : IAsyncDisposable
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(8);
    private const uint Async = 0x0001;
    private const uint NoDefaultSound = 0x0002;
    private const uint FromMemory = 0x0004;
    private const uint Loop = 0x0008;
    private readonly Process process;

    private ToneFixture(Process process) => this.process = process;

    public int Id => process.Id;
    public bool HasExited => process.HasExited;

    public static async Task<ToneFixture> StartAsync(string mode, int left, int right)
    {
        var start = new ProcessStartInfo(Environment.ProcessPath!)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true
        };
        if (Path.GetFileNameWithoutExtension(start.FileName).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(typeof(ToneFixture).Assembly.Location);
        start.ArgumentList.Add("--fixture");
        start.ArgumentList.Add(mode);
        start.ArgumentList.Add(left.ToString(CultureInfo.InvariantCulture));
        start.ArgumentList.Add(right.ToString(CultureInfo.InvariantCulture));

        var fixture = new ToneFixture(Process.Start(start) ?? throw new InvalidOperationException("Starting the tone fixture failed."));
        try
        {
            if (await fixture.process.StandardOutput.ReadLineAsync().WaitAsync(Deadline) != "ready")
                throw new InvalidOperationException("The generated tone fixture could not start playback.");
            return fixture;
        }
        catch
        {
            await fixture.DisposeAsync();
            throw;
        }
    }

    public static async Task<int> PlayAsync(string mode, int left, int right)
    {
        if (mode == "tree")
        {
            await using var child = await StartAsync("tone", left, right);
            Console.WriteLine("ready");
            return await Console.In.ReadLineAsync() is null ? 0 : 1;
        }

        byte[] wave = MakeWave(left, right);
        GCHandle memory = GCHandle.Alloc(wave, GCHandleType.Pinned);
        try
        {
            if (!PlaySoundW(memory.AddrOfPinnedObject(), 0, Async | NoDefaultSound | FromMemory | Loop))
                throw new InvalidOperationException("Windows could not play the generated tone on the default output.");
            try
            {
                Console.WriteLine("ready");
                return await Console.In.ReadLineAsync() is null ? 0 : 1;
            }
            finally { PlaySoundW(0, 0, 0); }
        }
        finally { memory.Free(); }
    }

    public async Task StopAsync()
    {
        process.StandardInput.Close();
        try { await process.WaitForExitAsync().WaitAsync(Deadline); }
        catch (TimeoutException)
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        try { await StopAsync(); }
        finally { process.Dispose(); }
    }

    private static byte[] MakeWave(int left, int right)
    {
        const int rate = 48_000;
        const int dataLength = rate * 4;
        using var output = new MemoryStream(44 + dataLength);
        using var writer = new BinaryWriter(output);
        writer.Write("RIFF"u8);
        writer.Write(36 + dataLength);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)2);
        writer.Write(rate);
        writer.Write(rate * 4);
        writer.Write((short)4);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(dataLength);
        for (int index = 0; index < rate; index++)
        {
            writer.Write((short)(1200 * Math.Sin(Math.Tau * left * index / rate)));
            writer.Write((short)(1200 * Math.Sin(Math.Tau * right * index / rate)));
        }
        return output.ToArray();
    }

    [DllImport("winmm.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PlaySoundW(nint sound, nint module, uint flags);
}
