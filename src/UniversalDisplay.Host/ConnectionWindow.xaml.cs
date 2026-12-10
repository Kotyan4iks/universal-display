using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace UniversalDisplay.Host;

public partial class ConnectionWindow : Window
{
    private readonly MainWindow host;
    private readonly CancellationTokenSource lifetime = new();
    private bool working;
    private bool closed;

    internal ConnectionWindow(MainWindow host)
    {
        this.host = host;
        InitializeComponent();
        Owner = host;
        AdbPathInput.Text = host.AdbPath ?? "";
        try
        {
            Addresses.ItemsSource = NetworkInterface.GetAllNetworkInterfaces()
                .Where(network => network.OperationalStatus == OperationalStatus.Up)
                .SelectMany(network => network.GetIPProperties().UnicastAddresses.Select(address => (network.Name, address.Address)))
                .Where(entry => entry.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(entry.Address))
                .Select(entry => new WifiInterface(entry.Address, entry.Name)).DistinctBy(entry => entry.Address).ToArray();
            if (Addresses.Items.Count > 0) Addresses.SelectedIndex = 0;
        }
        catch (NetworkInformationException exception) { ConnectionStatus.Text = exception.Message; }
        Loaded += async (_, _) =>
        {
            if (File.Exists(AdbPathInput.Text)) await RunAsync(ScanAsync);
        };
    }

    private void ChooseAdb(object sender, RoutedEventArgs args)
    {
        var dialog = new OpenFileDialog { Filter = "adb.exe|adb.exe", CheckFileExists = true };
        if (dialog.ShowDialog(this) != true) return;
        AdbPathInput.Text = dialog.FileName;
        try { host.RememberAdb(dialog.FileName); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        { ConnectionStatus.Text = exception.Message; }
    }

    private async void ScanUsb(object sender, RoutedEventArgs args) => await RunAsync(ScanAsync);

    private async Task ScanAsync(CancellationToken token)
    {
        var devices = await AdbLink.ScanAsync(AdbPathInput.Text.Trim(), token);
        UsbDevices.ItemsSource = devices;
        UsbDevices.SelectedItem = devices.FirstOrDefault(device => device.State == "device") ?? devices.FirstOrDefault();
        ConnectionStatus.Text = devices.Count == 0 ? host.L("NoAdbDevices") : "";
    }

    private async void SendUsbInvite(object sender, RoutedEventArgs args)
    {
        if (UsbDevices.SelectedItem is not AdbDevice { State: "device" } device)
        {
            ConnectionStatus.Text = host.L("ChooseAuthorized");
            return;
        }
        await RunAsync(async token =>
        {
            await host.SendUsbInviteAsync(AdbPathInput.Text.Trim(), device, token);
            ConnectionStatus.Text = host.L("UsbInviteReady");
        });
    }

    private async void InstallApk(object sender, RoutedEventArgs args)
    {
        if (UsbDevices.SelectedItem is not AdbDevice { State: "device" } device)
        {
            ConnectionStatus.Text = host.L("ChooseAuthorized");
            return;
        }
        var dialog = new OpenFileDialog { Filter = "APK|*.apk", CheckFileExists = true };
        if (dialog.ShowDialog(this) != true) return;
        await RunAsync(async token =>
        {
            await AdbLink.InstallAsync(AdbPathInput.Text.Trim(), device.Serial, dialog.FileName, token);
            ConnectionStatus.Text = $"APK · {device.Model}";
        });
    }

    private void GenerateWifiInvite(object sender, RoutedEventArgs args)
    {
        if (Addresses.SelectedItem is not WifiInterface entry)
        {
            ConnectionStatus.Text = host.L("NoIpLabel");
            return;
        }
        try
        {
            WifiInvitation.Text = host.NewWifiInvite(entry.Address);
            using var png = new MemoryStream(PairingQr.Encode(WifiInvitation.Text));
            InviteQr.Source = BitmapFrame.Create(png, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            InviteQr.Visibility = Visibility.Visible;
            Height = Math.Max(Height, 535);
            CopyButton.IsEnabled = true;
            ConnectionStatus.Text = host.L("WifiInviteReady");
        }
        catch (Exception exception) when (exception is SocketException or InvalidOperationException)
        { ConnectionStatus.Text = exception.Message; }
    }

    private void CopyInvitation(object sender, RoutedEventArgs args)
    {
        try
        {
            var clipboard = new DataObject(DataFormats.UnicodeText, WifiInvitation.Text);
            clipboard.SetData("CanIncludeInClipboardHistory", new MemoryStream(new byte[4], writable: false));
            clipboard.SetData("CanUploadToCloudClipboard", new MemoryStream(new byte[4], writable: false));
            Clipboard.SetDataObject(clipboard, true);
            ConnectionStatus.Text = host.L("CopiedLabel");
        }
        catch (System.Runtime.InteropServices.COMException exception) { ConnectionStatus.Text = exception.Message; }
    }

    private void DisableListener(object sender, RoutedEventArgs args)
    {
        host.DisableWifi();
        WifiInvitation.Text = "";
        InviteQr.Source = null;
        InviteQr.Visibility = Visibility.Collapsed;
        CopyButton.IsEnabled = false;
        ConnectionStatus.Text = host.L("WifiDisabled");
    }

    private async Task RunAsync(Func<CancellationToken, Task> action)
    {
        if (working) return;
        working = true;
        ScanButton.IsEnabled = SendButton.IsEnabled = InstallButton.IsEnabled = false;
        try { await action(lifetime.Token); }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or TimeoutException or
            InvalidOperationException or System.ComponentModel.Win32Exception)
        { ConnectionStatus.Text = exception.Message; }
        finally
        {
            working = false;
            ScanButton.IsEnabled = SendButton.IsEnabled = InstallButton.IsEnabled = true;
            if (closed) lifetime.Dispose();
        }
    }

    private void OnClosed(object? sender, EventArgs args)
    {
        closed = true;
        lifetime.Cancel();
        if (!working) lifetime.Dispose();
    }

    private sealed record WifiInterface(IPAddress Address, string Name)
    {
        public override string ToString() => $"{Address} · {Name}";
    }
}
