using System.IO;
using System.Windows;
using System.Windows.Media;

namespace UniversalDisplay.Host;

public partial class App : Application
{
    private HostFiles? files;

    protected override void OnStartup(StartupEventArgs args)
    {
        base.OnStartup(args);
        try
        {
            string directory = ReadOption(args.Args, "--data-dir") ??
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "UniversalDisplay");
            files = new HostFiles(directory);
            RefreshResources(files.Preferences);
            var window = new MainWindow(files, ReadOption(args.Args, "--adb"));
            MainWindow = window;
            window.Show();
            if (ReadOption(args.Args, "--smoke-test") is { } smokePath) window.RunSmokeTest(smokePath);
        }
        catch (Exception exception)
        {
            if (ReadOption(args.Args, "--smoke-test") is { } smokePath)
                File.WriteAllText(smokePath, exception.ToString());
            else
                MessageBox.Show(exception.Message, "Universal Display", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs args)
    {
        files?.Dispose();
        base.OnExit(args);
    }

    internal static string? ReadOption(string[] args, string name)
    {
        int index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    internal void RefreshResources(HostPreferences preferences)
    {
        bool dark = preferences.Theme != "light";
        SetBrush("CanvasBrush", dark ? "#10151C" : "#EEF2F6");
        SetBrush("CardBrush", dark ? "#171E28" : "#FFFFFF");
        SetBrush("ControlBrush", dark ? "#222D3C" : "#F2F5F9");
        SetBrush("BorderBrush", dark ? "#314052" : "#D5DEE8");
        SetBrush("TextBrush", dark ? "#F1F5F9" : "#182433");
        SetBrush("MutedBrush", dark ? "#A6B6C7" : "#4D6276");
        SetBrush("AccentBrush", dark ? "#67DEC4" : "#147869");
        SetBrush("PrimaryBrush", dark ? "#1C6F62" : "#147869");
        SetBrush("OnAccentBrush", "#FFFFFF");
        SetBrush("ActiveBrush", dark ? "#203B3D" : "#E0F2EF");
        foreach (var (key, text) in UiText.All) Resources[key] = preferences.Language == "en" ? text.En : text.Ru;
    }

    private void SetBrush(string name, string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        Resources[name] = brush;
    }
}
