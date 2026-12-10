namespace UniversalDisplay.Media;

internal static class MediaTools
{
    public static string FindFfmpeg(bool requiresAnimatedWebp)
    {
        if (ConfiguredFile("UNIVERSAL_DISPLAY_FFMPEG") is { } configured)
            return configured;
        foreach (var directory in InstallAndDevelopmentDirectories())
        {
            foreach (var relativePath in new[] {
                ".deps/ffmpeg9/bin/ffmpeg.exe", ".deps/ffmpeg/bin/ffmpeg.exe", "ffmpeg/bin/ffmpeg.exe", "ffmpeg.exe"
            })
            {
                var candidate = Path.Combine(directory, relativePath);
                if (File.Exists(candidate))
                    return candidate;
            }
        }

        var dependency = requiresAnimatedWebp ? "FFmpeg 9.0 or later" : "FFmpeg";
        throw new FileNotFoundException($"{dependency} is required. Set UNIVERSAL_DISPLAY_FFMPEG to ffmpeg.exe.");
    }

    public static string FindFfprobe(string ffmpeg)
    {
        var candidate = ConfiguredFile("UNIVERSAL_DISPLAY_FFPROBE") ??
            Path.Combine(Path.GetDirectoryName(ffmpeg)!, "ffprobe.exe");
        if (!File.Exists(candidate))
            throw new FileNotFoundException("Audio playback requires ffprobe.exe alongside FFmpeg or set with UNIVERSAL_DISPLAY_FFPROBE.");
        return candidate;
    }

    public static string FindEdge()
    {
        if (ConfiguredFile("UNIVERSAL_DISPLAY_EDGE") is { } configured)
            return configured;
        foreach (var folder in new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles })
        {
            var candidate = Path.Combine(Environment.GetFolderPath(folder), "Microsoft/Edge/Application/msedge.exe");
            if (Path.IsPathFullyQualified(candidate) && File.Exists(candidate))
                return candidate;
        }
        throw new FileNotFoundException("Flash playback requires Microsoft Edge or UNIVERSAL_DISPLAY_EDGE pointing to msedge.exe.");
    }

    public static string FindRuffle()
    {
        var configured = Environment.GetEnvironmentVariable("UNIVERSAL_DISPLAY_RUFFLE");
        if (!string.IsNullOrWhiteSpace(configured))
        {
            var path = Path.GetFullPath(configured);
            if (!File.Exists(Path.Combine(path, "ruffle.js")))
                throw new FileNotFoundException("UNIVERSAL_DISPLAY_RUFFLE must point to the Ruffle 0.8.0 package directory.");
            return path;
        }

        foreach (var directory in InstallAndDevelopmentDirectories())
        {
            foreach (var relativePath in new[] { ".deps/ruffle/package", "ruffle/package", "ruffle" })
            {
                var candidate = Path.Combine(directory, relativePath);
                if (File.Exists(Path.Combine(candidate, "ruffle.js")))
                    return candidate;
            }
        }
        throw new FileNotFoundException("Flash playback requires Ruffle 0.8.0. Set UNIVERSAL_DISPLAY_RUFFLE to its package directory.");
    }

    private static string? ConfiguredFile(string variable)
    {
        var configured = Environment.GetEnvironmentVariable(variable);
        if (string.IsNullOrWhiteSpace(configured))
            return null;
        var path = Path.GetFullPath(configured);
        if (!File.Exists(path))
            throw new FileNotFoundException($"{variable} must point to an existing executable.", path);
        return path;
    }

    private static IEnumerable<string> InstallAndDevelopmentDirectories()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            yield return directory.FullName;
    }
}
