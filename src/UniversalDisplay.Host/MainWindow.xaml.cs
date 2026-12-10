using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using UniversalDisplay.Capture;
using UniversalDisplay.Core;
using UniversalDisplay.Media;
using Forms = System.Windows.Forms;

namespace UniversalDisplay.Host;

public partial class MainWindow : Window
{
    private readonly HostFiles files;
    private readonly DeviceRegistry registry;
    private readonly DisplayServer server;
    private readonly X509Certificate2 certificate;
    private readonly ContentController content;
    private readonly SessionAudio audio;
    private readonly DispatcherTimer timer;
    private readonly Forms.NotifyIcon tray;
    private readonly List<PendingPairing> pairings = [];
    private readonly Dictionary<string, AdbLink> usbLinks = new();
    private readonly HashSet<Guid> checkedRestore = [];
    private readonly Queue<string> log = new();
    private IReadOnlyList<DeviceSnapshot> devices = [];
    private DeviceRow[] deviceRows = [];
    private Guid? selectedId;
    private byte[]? previewBytes;
    private IPAddress? wifiAddress;
    private int wifiPort;
    private int refreshQueued;
    private bool updating;
    private bool closing;
    private bool closeReady;
    private readonly int usbPort;
    private readonly string? configuredAdb;
    private string? lastError;

    internal MainWindow(HostFiles files, string? adbPath)
    {
        this.files = files;
        configuredAdb = adbPath;
        registry = new DeviceRegistry(files.RegistryPath);
        certificate = files.LoadIdentity();
        server = new DisplayServer(certificate, registry, ConfirmPairingAsync);
        audio = new SessionAudio(server, Log);
        content = new ContentController(server, audio);
        InitializeComponent();

        try { usbPort = server.StartListener(IPAddress.Loopback, AdbLink.AndroidPort, "USB"); }
        catch (SocketException) { usbPort = server.StartListener(IPAddress.Loopback, 0, "USB"); }
        server.Changed += QueueRefresh;
        server.Diagnostic += Log;
        content.Changed += OnContentChanged;
        audio.Changed += OnContentChanged;
        tray = new Forms.NotifyIcon { Icon = System.Drawing.SystemIcons.Application, Text = "Universal Display" };
        tray.DoubleClick += (_, _) => Dispatcher.BeginInvoke(ShowFromTray);
        RebuildTrayMenu();

        timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(180) };
        timer.Tick += (_, _) => RefreshPreview();
        timer.Start();
        RefreshDevices();
        RefreshCaptureTargets();
        Log($"USB · 127.0.0.1:{usbPort}");
    }

    internal string? AdbPath => configuredAdb ?? files.Preferences.AdbPath ?? AdbLink.FindExecutable();
    internal string L(string key) => (string)Application.Current.Resources[key];

    internal void RememberAdb(string path)
    {
        files.Preferences = files.Preferences with { AdbPath = path };
        files.SavePreferences();
    }

    internal async Task SendUsbInviteAsync(string adb, AdbDevice device, CancellationToken token)
    {
        var link = usbLinks.GetValueOrDefault(device.Serial);
        if (link is null)
        {
            link = new AdbLink(adb, device.Serial, usbPort, Log);
            usbLinks.Add(device.Serial, link);
        }
        var invitation = server.CreateInvitation(IPAddress.Loopback, usbPort).Split(':');
        invitation[2] = AdbLink.AndroidPort.ToString(CultureInfo.InvariantCulture);
        await link.ConnectAsync(string.Join(':', invitation), token);
        Log($"USB · {device.Model}");
    }

    internal string NewWifiInvite(IPAddress address)
    {
        if (!address.Equals(wifiAddress))
        {
            DisableWifi();
            try { wifiPort = server.StartListener(address, AdbLink.AndroidPort, "Wi-Fi"); }
            catch (SocketException) { wifiPort = server.StartListener(address, 0, "Wi-Fi"); }
            wifiAddress = address;
            Log($"Wi-Fi · {wifiAddress}:{wifiPort}");
        }
        return server.CreateInvitation(address, wifiPort);
    }

    internal void DisableWifi()
    {
        if (wifiAddress is null) return;
        server.StopListener("Wi-Fi");
        wifiAddress = null;
        Log(L("WifiDisabled"));
    }

    private void OpenConnection(object sender, RoutedEventArgs args)
    {
        if (!closing) new ConnectionWindow(this).Show();
    }

    private async Task<bool> ConfirmPairingAsync(PairingRequest request, CancellationToken token)
    {
        var pending = new PendingPairing(request);
        await Dispatcher.InvokeAsync(() =>
        {
            if (closing)
            {
                pending.Completion.TrySetResult(false);
                return;
            }
            pairings.Add(pending);
            RefreshPairing();
            ShowFromTray();
            Activate();
        }, DispatcherPriority.Normal, token);
        try { return await pending.Completion.Task.WaitAsync(token).ConfigureAwait(false); }
        finally
        {
            await Dispatcher.InvokeAsync(() => { pairings.Remove(pending); RefreshPairing(); });
        }
    }

    private void RefreshPairing()
    {
        var next = pairings.FirstOrDefault();
        ApprovalPanel.Visibility = next is null ? Visibility.Collapsed : Visibility.Visible;
        ApprovalDescription.Text = next is null ? "" :
            $"{next.Request.Capabilities.Title}\n{next.Request.Transport} · {next.Request.RemoteAddress}";
    }

    private void Approve(object sender, RoutedEventArgs args) => Respond(true);
    private void Deny(object sender, RoutedEventArgs args) => Respond(false);

    private void Respond(bool allowed)
    {
        if (pairings.FirstOrDefault() is not { } pair) return;
        pairings.Remove(pair);
        pair.Completion.TrySetResult(allowed);
        RefreshPairing();
    }

    private void QueueRefresh()
    {
        if (Interlocked.Exchange(ref refreshQueued, 1) != 0) return;
        Dispatcher.BeginInvoke(() =>
        {
            Interlocked.Exchange(ref refreshQueued, 0);
            if (!closing) RefreshDevices();
        });
    }

    private void RefreshDevices()
    {
        devices = server.Devices;
        var rows = devices.OrderByDescending(device => device.Connected)
            .ThenBy(device => device.Capabilities.Title, StringComparer.CurrentCultureIgnoreCase)
            .Select(device => new DeviceRow(device.Id, device.Capabilities.Title, Describe(device, compact: true))).ToArray();
        Guid? previous = selectedId;
        var next = rows.FirstOrDefault(device => device.Id == previous) ?? rows.FirstOrDefault();
        if (!rows.SequenceEqual(deviceRows))
        {
            updating = true;
            try
            {
                deviceRows = rows;
                DeviceList.ItemsSource = rows;
                DeviceList.SelectedItem = next;
            }
            finally { updating = false; }
        }
        selectedId = next?.Id;
        if (previous != selectedId || selectedId is null) LoadSelection();
        RefreshDeviceHeader();

        foreach (var device in devices.Where(entry => entry.Connected))
        {
            if (checkedRestore.Add(device.Id) && content.Get(device.Id) is null &&
                device.Profile.ResumeContent && device.Profile.LastContent is { } path && File.Exists(path))
                content.Start(device.Id, [path], OutputSize.For(device.Capabilities), device.Profile, Options(device.Profile));
            if (content.Get(device.Id) is { SingleStill: true } presentation &&
                presentation.Size != OutputSize.For(device.Capabilities))
                content.Start(device.Id, presentation.Files, OutputSize.For(device.Capabilities), device.Profile, presentation.Options);
        }
        foreach (var device in devices.Where(entry => !entry.Connected)) audio.Disable(device.Id);
    }

    private DeviceSnapshot? Selected() => selectedId is { } id ? devices.FirstOrDefault(device => device.Id == id) : null;

    private string Describe(DeviceSnapshot device, bool compact)
    {
        var details = new List<string> { device.Connected ? device.Transport! : L("OfflineLabel") };
        var caps = device.Capabilities;
        if (caps.Width is { } width && caps.Height is { } height)
            details.Add($"{width} × {height}");
        if (caps.BatteryPercent is { } battery) details.Add($"{battery}%");
        if (!compact && caps.RefreshHz is { } hz) details.Add($"{hz:0.##} Hz");
        if (!compact && caps.AndroidVersion.Length != 0) details.Add($"Android {caps.AndroidVersion}");
        return string.Join("  ·  ", details);
    }

    private void DeviceSelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (updating) return;
        selectedId = (DeviceList.SelectedItem as DeviceRow)?.Id;
        LoadSelection();
        RefreshDeviceHeader();
    }

    private void LoadSelection()
    {
        updating = true;
        try
        {
            var device = Selected();
            var profile = device?.Profile ?? new DeviceProfile();
            PlaybackPanel.IsEnabled = OptionsPanel.IsEnabled = RevokeButton.IsEnabled = device is not null;
            if (StartCaptureButton is not null) StartCaptureButton.IsEnabled = device is not null;
            SelectTag(FitBox, profile.Fit);
            SelectTag(RotationBox, profile.Rotation.ToString(CultureInfo.InvariantCulture));
            ZoomInput.Text = Format(profile.Zoom);
            OffsetXInput.Text = Format(profile.OffsetX);
            OffsetYInput.Text = Format(profile.OffsetY);
            OpacityInput.Text = Format(profile.Opacity);
            BackgroundInput.Text = profile.Background;
            FpsInput.Text = Format(profile.FrameRate);
            QualityInput.Text = Format(profile.Quality);
            SlideInput.Text = Format(profile.SlideSeconds);
            SpeedInput.Text = Format(profile.Speed);
            VolumeSlider.Value = Math.Clamp(profile.Volume, 0, 1);
            RepeatBox.IsChecked = profile.Repeat;
            RestoreBox.IsChecked = profile.ResumeContent;
            SelectTag(AudioSourceBox, profile.AudioSource);
            AudioBox.IsChecked = device is not null && audio.IsActive(device.Id);
            previewBytes = null;
            Preview.Source = null;
        }
        finally { updating = false; }
        RefreshPlayback();
        RefreshPreview();
    }

    private void RefreshDeviceHeader()
    {
        var device = Selected();
        DeviceTitle.Text = device?.Capabilities.Title ?? L("NoDevice");
        DeviceSummary.Text = device is null ? "" : Describe(device, compact: false);
        if (device is null) CapabilitiesText.Text = L("NoDevice");
        else
        {
            string report = JsonSerializer.Serialize(device.Capabilities.Data, new JsonSerializerOptions { WriteIndented = true });
            if (CapabilitiesText.Text != report) CapabilitiesText.Text = report;
        }
        RefreshPlayback();
    }

    private void BrowseMedia(object sender, RoutedEventArgs args)
    {
        var dialog = new OpenFileDialog
        {
            CheckFileExists = true, Multiselect = true,
            Filter = "Universal Display|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff;*.webp;*.svg;*.gif;*.apng;*.swf;*.mp4;*.mkv;*.avi;*.mov;*.webm;*.mpg;*.mpeg;*.wmv|*.*|*.*"
        };
        if (dialog.ShowDialog(this) == true) StartFiles(dialog.FileNames);
    }

    private void MediaDragOver(object sender, DragEventArgs args)
    {
        args.Effects = selectedId is not null && args.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        args.Handled = true;
    }

    private void MediaDrop(object sender, DragEventArgs args)
    {
        if (args.Data.GetData(DataFormats.FileDrop) is string[] paths) StartFiles(paths.Where(File.Exists).ToArray());
    }

    private void SourceMouseMove(object sender, MouseEventArgs args) =>
        SendSourcePointer(MediaPointerAction.Move, args.GetPosition(Preview));

    private void SourceMouseDown(object sender, MouseButtonEventArgs args)
    {
        if (selectedId is not { } id || !content.CanSendPointer(id)) return;
        if (!SendSourcePointer(MediaPointerAction.Press, args.GetPosition(Preview))) return;
        Preview.CaptureMouse();
        args.Handled = true;
    }

    private void SourceMouseUp(object sender, MouseButtonEventArgs args)
    {
        if (!Preview.IsMouseCaptured) return;
        SendSourcePointer(MediaPointerAction.Release, args.GetPosition(Preview));
        Preview.ReleaseMouseCapture();
        args.Handled = true;
    }

    private bool SendSourcePointer(MediaPointerAction action, Point point)
    {
        if (selectedId is not { } id || Preview.Source is not BitmapSource image || !content.CanSendPointer(id)) return false;
        double scale = Math.Min(Preview.ActualWidth / image.PixelWidth, Preview.ActualHeight / image.PixelHeight);
        if (scale <= 0) return false;
        double width = image.PixelWidth * scale;
        double height = image.PixelHeight * scale;
        double x = (point.X - (Preview.ActualWidth - width) / 2) / width;
        double y = (point.Y - (Preview.ActualHeight - height) / 2) / height;
        if (action == MediaPointerAction.Press && (x is < 0 or > 1 || y is < 0 or > 1)) return false;
        content.SendPointer(id, action, Math.Clamp(x, 0, 1), Math.Clamp(y, 0, 1));
        return true;
    }

    private void StartFiles(string[] paths)
    {
        if (Selected() is not { } device || paths.Length == 0) return;
        RunUi(() =>
        {
            var profile = ReadFields(registry.GetProfile(device.Id)) with { LastContent = paths[0] };
            registry.SaveProfile(device.Id, profile);
            content.Start(device.Id, paths, OutputSize.For(device.Capabilities), profile, Options(profile));
        });
    }

    private void CaptureTypeChanged(object sender, SelectionChangedEventArgs args)
    {
        if (CaptureTargets is not null) RefreshCaptureTargets();
    }

    private void RefreshCaptureButton(object sender, RoutedEventArgs args) => RefreshCaptureTargets();

    private void RefreshCaptureTargets()
    {
        try
        {
            var old = (CaptureTargets.SelectedItem as CaptureTarget)?.Handle;
            var targets = CaptureType.SelectedIndex == 1
                ? WindowsCapture.EnumerateMonitors()
                : WindowsCapture.EnumerateWindows().Where(item => item.ProcessId != Environment.ProcessId).ToArray();
            CaptureTargets.ItemsSource = targets;
            CaptureTargets.SelectedItem = targets.FirstOrDefault(item => item.Handle == old) ?? targets.FirstOrDefault();
            CaptureStatus.Text = targets.Count == 0 ? L("NoCaptureTargets") : "";
        }
        catch (Exception exception) when (exception is InvalidOperationException or DllNotFoundException or
            EntryPointNotFoundException or System.ComponentModel.Win32Exception)
        {
            CaptureStatus.Text = exception.Message;
        }
    }

    private void LaunchApplication(object sender, RoutedEventArgs args)
    {
        var dialog = new OpenFileDialog { Filter = "Windows (*.exe)|*.exe", CheckFileExists = true };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dialog.FileName)
            {
                UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(dialog.FileName)!
            });
            CaptureStatus.Text = L("ApplicationStarted");
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        { CaptureStatus.Text = exception.Message; }
    }

    private void StartCapture(object sender, RoutedEventArgs args)
    {
        if (Selected() is not { } device || CaptureTargets.SelectedItem is not CaptureTarget target)
        {
            CaptureStatus.Text = L("ChooseTargetLabel");
            return;
        }
        RunUi(() =>
        {
            var profile = ReadFields(registry.GetProfile(device.Id)) with { LastContent = null };
            double x = ReadNumber(CaptureX, 0, 99, "X") / 100;
            double y = ReadNumber(CaptureY, 0, 99, "Y") / 100;
            double width = ReadNumber(CaptureW, 1, 100, "W") / 100;
            double height = ReadNumber(CaptureH, 1, 100, "H") / 100;
            if (x + width > 1.00001 || y + height > 1.00001) throw new FormatException(L("InvalidRegionLabel"));
            var scale = CaptureScaleFor(profile);
            var capture = new CaptureSource(target, new CaptureOptions(scale, CaptureCursor.IsChecked == true,
                new CaptureRegion(x, y, width, height)));
            registry.SaveProfile(device.Id, profile);
            content.StartCapture(device.Id, capture, OutputSize.For(device.Capabilities), profile, Options(profile));
            Workspace.SelectedIndex = 0;
        });
    }

    private static CaptureScale CaptureScaleFor(DeviceProfile profile) => profile.Fit switch
    {
        "Stretch" => CaptureScale.Stretch,
        "Crop" => CaptureScale.Crop,
        _ => CaptureScale.Fit
    };

    private void ApplyProfile(object sender, RoutedEventArgs args)
    {
        if (Selected() is not { } device) return;
        RunUi(() =>
        {
            var previous = registry.GetProfile(device.Id);
            var profile = ReadFields(previous);
            registry.SaveProfile(device.Id, profile);
            var presentation = content.Get(device.Id);
            if (presentation is null) return;
            bool geometryChanged = previous.Fit != profile.Fit || previous.Rotation != profile.Rotation ||
                previous.Zoom != profile.Zoom || previous.Opacity != profile.Opacity || previous.Background != profile.Background ||
                previous.OffsetX != profile.OffsetX || previous.OffsetY != profile.OffsetY;
            if (presentation.Capture is { } capture)
                content.StartCapture(device.Id, capture with { Options = capture.Options with { Scale = CaptureScaleFor(profile) } },
                    OutputSize.For(device.Capabilities), profile, Options(profile));
            else if (geometryChanged || previous.FrameRate != profile.FrameRate || previous.Quality != profile.Quality)
                content.Start(device.Id, presentation.Files, OutputSize.For(device.Capabilities), profile, Options(profile));
            else content.SetControls(device.Id, presentation.Paused, Options(profile));
            audio.UpdateVolume(device.Id, profile.Volume);
        });
    }

    private void PauseOrResume(object sender, RoutedEventArgs args)
    {
        if (selectedId is { } id && content.Get(id) is { } current)
            content.SetControls(id, !current.Paused, current.Options);
    }

    private void ControlsChanged(object sender, RoutedEventArgs args)
    {
        if (selectedId is not { } id) return;
        RunUi(() =>
        {
            var profile = registry.GetProfile(id) with { Repeat = RepeatBox.IsChecked == true };
            registry.SaveProfile(id, profile);
            if (content.Get(id) is { } presentation) content.SetControls(id, presentation.Paused, Options(profile));
        });
    }

    private void NextItem(object sender, RoutedEventArgs args)
    {
        if (selectedId is not { } id || content.Get(id) is not { Files.Length: > 1 } job) return;
        int next = (Array.IndexOf(job.Files, job.ActivePath ?? "") + 1) % job.Files.Length;
        StartFiles([.. job.Files.Skip(next), .. job.Files.Take(next)]);
    }

    private void ClearDisplay(object sender, RoutedEventArgs args)
    {
        if (selectedId is not { } id) return;
        RunUi(() =>
        {
            content.Stop(id);
            registry.SaveProfile(id, registry.GetProfile(id) with { LastContent = null });
        });
    }

    private void AudioChanged(object sender, RoutedEventArgs args)
    {
        if (Selected() is not { Connected: true } device) return;
        if (AudioBox.IsChecked != true)
        {
            audio.Disable(device.Id);
            return;
        }
        var source = SelectedAudioSource();
        int? processId = null;
        if (source == AudioSource.Application)
        {
            var target = content.Get(device.Id)?.Capture?.Target;
            if (target is not { Monitor: false, ProcessId: > 0 } ||
                !WindowsCapture.EnumerateWindows().Any(window => window.Handle == target.Handle && window.ProcessId == target.ProcessId))
            {
                AudioBox.IsChecked = false;
                Log(L("AppAudioUnavailable"));
                return;
            }
            processId = target.ProcessId;
        }
        RunUi(() => audio.Enable(device.Id, source, VolumeSlider.Value, processId));
    }

    private void AudioSourceChanged(object sender, SelectionChangedEventArgs args)
    {
        if (updating || selectedId is not { } id || AudioBox is null) return;
        RunUi(() =>
        {
            audio.Disable(id);
            registry.SaveProfile(id, registry.GetProfile(id) with { AudioSource = SelectedAudioSource().ToString() });
            RefreshPlayback();
        });
    }

    private AudioSource SelectedAudioSource() =>
        Enum.TryParse((AudioSourceBox.SelectedItem as ComboBoxItem)?.Tag as string, out AudioSource source)
            ? source : AudioSource.File;

    private void VolumeChanged(object sender, RoutedPropertyChangedEventArgs<double> args)
    {
        if (updating || selectedId is not { } id) return;
        audio.UpdateVolume(id, args.NewValue);
    }

    private void Revoke(object sender, RoutedEventArgs args)
    {
        if (Selected() is not { } device) return;
        if (MessageBox.Show(this, device.Capabilities.Title, L("RevokeLabel"), MessageBoxButton.YesNo,
            MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        RunUi(() => { content.Stop(device.Id); server.Revoke(device.Id); });
    }

    private void OnContentChanged(Guid id) => Dispatcher.BeginInvoke(() =>
    {
        if (closing || id != selectedId) return;
        RefreshPlayback();
    });

    private void RefreshPlayback()
    {
        var current = selectedId is { } id ? content.Get(id) : null;
        ActiveFile.Text = current?.Capture?.Target.Title ?? (current?.ActivePath is { } path ? Path.GetFileName(path) : "");
        var status = current?.Paused == true ? "Pause" : current?.Status ?? "Waiting";
        PlaybackState.Text = L(status + "Label");
        PlaybackState.ToolTip = current?.Error;
        if (current?.Error is { } error && error != lastError)
        {
            lastError = error;
            Log(error);
        }
        PauseButton.Content = L(current?.Paused == true ? "ResumeLabel" : "PauseLabel");
        PauseButton.IsEnabled = current is { SingleStill: false, Status: "Playing" or "Showing" };
        bool audioActive = selectedId is { } activeId && audio.IsActive(activeId);
        StopButton.IsEnabled = current is not null || audioActive;
        NextButton.IsEnabled = current?.Files.Length > 1;
        var sourceKind = SelectedAudioSource();
        bool audioAvailable = sourceKind switch
        {
            AudioSource.Application => current?.Capture?.Target is { Monitor: false, ProcessId: > 0 } &&
                current.Status == "Capturing",
            AudioSource.File => current?.ActivePath is { } file && IsVideo(file),
            _ => true
        };
        AudioSourceBox.IsEnabled = Selected()?.Connected == true;
        AudioBox.IsEnabled = AudioSourceBox.IsEnabled && (audioActive || audioAvailable);
        AudioBox.IsChecked = audioActive;
        AudioBox.ToolTip = AudioBox.IsEnabled ? null :
            L(sourceKind == AudioSource.Application ? "AppAudioUnavailable" : "FileAudioUnavailable");
        RasterOptions.IsEnabled = current?.ActivePath is not { } source ||
            Path.GetExtension(source).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".tif" or ".tiff";
        RasterOptions.ToolTip = RasterOptions.IsEnabled ? null : L("RasterOnlyLabel");
    }

    private static bool IsVideo(string path) => Path.GetExtension(path).ToLowerInvariant() is
        ".mp4" or ".m4v" or ".mov" or ".mkv" or ".webm" or ".avi" or ".wmv" or
        ".mpg" or ".mpeg" or ".ts" or ".m2ts" or ".ogv" or ".flv";

    private void RefreshPreview()
    {
        var bytes = selectedId is { } id ? server.GetImage(id) : null;
        if (!ReferenceEquals(previewBytes, bytes))
        {
            previewBytes = bytes;
            try
            {
                using var input = bytes is null ? null : new MemoryStream(bytes, writable: false);
                Preview.Source = input is null ? null : BitmapFrame.Create(input, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            }
            catch (Exception exception) when (exception is FileFormatException or IOException or NotSupportedException)
            {
                Preview.Source = null;
                Log(exception.Message);
            }
        }
        PreviewPlaceholder.Text = L("EmptyPreview");
        PreviewPlaceholder.Visibility = Preview.Source is null && selectedId is not null ? Visibility.Visible : Visibility.Collapsed;
        var metrics = selectedId is { } selected ? server.GetMetrics(selected) : null;
        Statistics.Text = metrics is null ? "" :
            $"{metrics.Transport}  ·  RTT {(metrics.RoundTripMs is { } rtt ? FormattableString.Invariant($"{rtt:0.0} ms") : "—")}  ·  TX {metrics.SentBytes:N0} B  ·  Δ {metrics.DroppedFrames:N0}";
    }

    private void ExportReport(object sender, RoutedEventArgs args)
    {
        var dialog = new SaveFileDialog { Filter = "Text (*.txt)|*.txt", FileName = "UniversalDisplay-diagnostics.txt" };
        if (dialog.ShowDialog(this) != true) return;
        RunUi(() => File.WriteAllText(dialog.FileName,
            $"Universal Display 0.1.0\n{DateTimeOffset.Now:O}\n{Statistics.Text}\n\n{CapabilitiesText.Text}\n\n{Journal.Text}", Encoding.UTF8));
    }

    internal void Log(string message)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => Log(message));
            return;
        }
        if (closing) return;
        log.Enqueue($"[{DateTime.Now:HH:mm:ss}] {message}");
        while (log.Count > 120) log.Dequeue();
        Journal.Text = string.Join(Environment.NewLine, log);
        StatusLine.Text = message;
    }

    private void ToggleLanguage(object sender, RoutedEventArgs args)
    {
        RunUi(() =>
        {
            files.Preferences = files.Preferences with { Language = files.Preferences.Language == "en" ? "ru" : "en" };
            files.SavePreferences();
            ((App)Application.Current).RefreshResources(files.Preferences);
            RebuildTrayMenu();
            RefreshDevices();
        });
    }

    private void ToggleTheme(object sender, RoutedEventArgs args) => RunUi(() =>
    {
        files.Preferences = files.Preferences with { Theme = files.Preferences.Theme == "light" ? "dark" : "light" };
        files.SavePreferences();
        ((App)Application.Current).RefreshResources(files.Preferences);
    });

    private void RebuildTrayMenu()
    {
        var old = tray.ContextMenuStrip;
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(L("ShowHostLabel"), null, (_, _) => Dispatcher.BeginInvoke(ShowFromTray));
        menu.Items.Add(L("ExitLabel"), null, (_, _) => Dispatcher.BeginInvoke(Close));
        tray.ContextMenuStrip = menu;
        old?.Dispose();
    }

    private void ToTray(object sender, RoutedEventArgs args)
    {
        tray.Visible = true;
        Hide();
    }

    private void ShowFromTray()
    {
        if (closing) return;
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        tray.Visible = false;
    }

    private async void WindowClosing(object? sender, CancelEventArgs args)
    {
        if (closeReady) return;
        args.Cancel = true;
        if (closing) return;
        closing = true;
        timer.Stop();
        foreach (var window in OwnedWindows.Cast<Window>().ToArray()) window.Close();
        foreach (var pair in pairings) pair.Completion.TrySetResult(false);
        try
        {
            var cleanups = usbLinks.Values.Select(link => link.DisposeAsync().AsTask());
            await Task.WhenAll(cleanups.Append(server.DisposeAsync().AsTask()).Append(content.DisposeAsync().AsTask())
                .Append(audio.DisposeAsync().AsTask()));
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.WriteLine(exception);
        }
        finally
        {
            tray.Visible = false;
            tray.ContextMenuStrip?.Dispose();
            tray.Dispose();
            certificate.Dispose();
            closeReady = true;
            _ = Dispatcher.BeginInvoke(Close);
        }
    }

    internal void RunSmokeTest(string reportPath)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
        {
            try
            {
                if (!IsLoaded || DeviceTitle.Text != L("NoDevice") || Workspace.Items.Count < 3)
                    throw new InvalidOperationException("The host window did not initialize.");
                var args = new RoutedEventArgs();
                ToggleLanguage(this, args);
                if (L("DevicesLabel") != "Devices") throw new InvalidOperationException("Language switch failed.");
                ToggleTheme(this, args);
                if (files.Preferences.Theme != "light") throw new InvalidOperationException("Theme switch failed.");
                ToggleLanguage(this, args);
                ToggleTheme(this, args);
                Page.UpdateLayout();
                var composition = new DrawingVisual();
                using (var context = composition.RenderOpen())
                {
                    var bounds = new Rect(0, 0, Page.ActualWidth, Page.ActualHeight);
                    context.DrawRectangle(Background, null, bounds);
                    context.DrawRectangle(new VisualBrush(Page), null, bounds);
                }
                var screenshot = new RenderTargetBitmap((int)Page.ActualWidth, (int)Page.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                screenshot.Render(composition);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(screenshot));
                using (var output = File.Create(Path.ChangeExtension(reportPath, ".png"))) encoder.Save(output);
                File.WriteAllText(reportPath, $"PASS WPF window, EN/RU and light/dark switches, loopback listener {usbPort}");
            }
            catch (Exception exception) { File.WriteAllText(reportPath, exception.ToString()); }
            Close();
        });
    }

    private void RunUi(Action action)
    {
        try { action(); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or FormatException or ArgumentException)
        { Log(exception.Message); }
    }

    private DeviceProfile ReadFields(DeviceProfile previous)
    {
        string background = BackgroundInput.Text.Trim();
        if (background.Length != 7 || background[0] != '#' || !background.AsSpan(1).ToString().All(Uri.IsHexDigit))
            throw new FormatException($"{L("BackgroundLabel")} · #RRGGBB");
        return previous with
        {
            Fit = (FitBox.SelectedItem as ComboBoxItem)?.Tag as string ?? "Fit",
            Rotation = int.Parse((RotationBox.SelectedItem as ComboBoxItem)?.Tag as string ?? "0", CultureInfo.InvariantCulture),
            Zoom = ReadNumber(ZoomInput, 0.1, 4, L("ZoomLabel")),
            OffsetX = (int)ReadNumber(OffsetXInput, -1920, 1920, L("OffsetLabel")),
            OffsetY = (int)ReadNumber(OffsetYInput, -1920, 1920, L("OffsetLabel")),
            Background = background,
            Opacity = ReadNumber(OpacityInput, 0, 1, L("OpacityLabel")),
            Volume = VolumeSlider.Value,
            AudioSource = SelectedAudioSource().ToString(),
            ResumeContent = RestoreBox.IsChecked == true,
            FrameRate = (int)ReadNumber(FpsInput, 1, 60, L("FpsLabel")),
            Quality = (int)ReadNumber(QualityInput, 1, 100, L("QualityLabel")),
            SlideSeconds = (int)ReadNumber(SlideInput, 1, 3600, L("SlideLabel")),
            Repeat = RepeatBox.IsChecked == true,
            Speed = ReadNumber(SpeedInput, 0.25, 4, L("SpeedLabel"))
        };
    }

    private static double ReadNumber(TextBox box, double minimum, double maximum, string name)
    {
        const NumberStyles style = NumberStyles.Float;
        if ((!double.TryParse(box.Text, style, CultureInfo.CurrentCulture, out double value) &&
             !double.TryParse(box.Text, style, CultureInfo.InvariantCulture, out value)) ||
            !double.IsFinite(value) || value < minimum || value > maximum)
            throw new FormatException($"{name} · {minimum:0.##}–{maximum:0.##}");
        return value;
    }

    private static void SelectTag(ComboBox box, string tag) =>
        box.SelectedItem = box.Items.OfType<ComboBoxItem>().FirstOrDefault(item => item.Tag as string == tag) ?? box.Items[0];

    private static string Format(double value) => value.ToString("0.##", CultureInfo.CurrentCulture);

    private static SourceOptions Options(DeviceProfile profile) =>
        new(profile.FrameRate, profile.Quality, profile.SlideSeconds, profile.Repeat, profile.Speed);

    private sealed record DeviceRow(Guid Id, string Title, string Detail);
    private sealed record PendingPairing(PairingRequest Request)
    {
        public TaskCompletionSource<bool> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
