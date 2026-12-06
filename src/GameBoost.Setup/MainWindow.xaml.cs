using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using GameBoost.Core.Models;
using GameBoost.Core.Services;

namespace GameBoost.Setup;

public partial class MainWindow : Window
{
    private const int WmSetIcon = 0x0080;
    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, IntPtr lParam);

    private HardwareProfile? _profile;
    private AppConfig? _adaptedConfig;
    private Icon? _bigIcon;
    private Icon? _smallIcon;
    private string? _installedExePath;

    public MainWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => ApplyTaskbarIcon();
        Loaded += async (_, _) => await RunHardwareScanAsync();
    }

    private async Task RunHardwareScanAsync()
    {
        InstallButton.IsEnabled = false;
        var profile = await Task.Run(HardwareProfiler.ScanCurrentMachine);
        var config = HardwareProfiler.BuildAdaptedConfig(profile);

        _profile = profile;
        _adaptedConfig = config;

        CpuText.Text = profile.CpuName;
        GpuText.Text = profile.IsIntegratedGpu ? $"{profile.GpuName} (Integrated)" : $"{profile.GpuName} (Dedicated)";
        RamDisplayText.Text = $"{profile.TotalRamGb:F1} GB RAM · {profile.DisplayRefreshRateHz} Hz";
        NetBrandText.Text = $"{(profile.HasActiveWifi ? $"Wi-Fi ({profile.ActiveWifiName})" : "Ethernet / Wired")} · {profile.Manufacturer}";

        ChkPower.IsChecked = config.EnablePowerOverlay;
        ChkApps.IsChecked = config.EnableAppCloser;
        ChkServices.IsChecked = config.EnableServicePauser;
        ChkMemory.IsChecked = config.EnableMemoryPurge;
        ChkWifi.IsChecked = config.EnableWifiAntiSpike;
        ChkFocus.IsChecked = config.EnableFocusAndScheduling;

        SubtitleText.Text = profile.HasActiveWifi
            ? $"Adapted for your {profile.Manufacturer} {(profile.IsLaptop ? "laptop" : "PC")} — Wi-Fi anti-lag enabled."
            : $"Adapted for your {profile.Manufacturer} {(profile.IsLaptop ? "laptop" : "PC")} — wired Ethernet detected.";

        InstallButton.IsEnabled = true;
    }

    private async void OnInstallClick(object sender, RoutedEventArgs e)
    {
        if (_installedExePath is not null)
        {
            Process.Start(new ProcessStartInfo { FileName = _installedExePath, UseShellExecute = true });
            Close();
            return;
        }

        if (_adaptedConfig is null) return;

        InstallButton.IsEnabled = false;
        InstallButtonText.Text = "Installing...";

        _adaptedConfig.EnablePowerOverlay = ChkPower.IsChecked == true;
        _adaptedConfig.EnableAppCloser = ChkApps.IsChecked == true;
        _adaptedConfig.EnableServicePauser = ChkServices.IsChecked == true;
        _adaptedConfig.EnableMemoryPurge = ChkMemory.IsChecked == true;
        _adaptedConfig.EnableWifiAntiSpike = ChkWifi.IsChecked == true;
        _adaptedConfig.EnableFocusAndScheduling = ChkFocus.IsChecked == true;

        try
        {
            _installedExePath = await SetupInstaller.InstallAsync(
                _adaptedConfig,
                ChkStartMenu.IsChecked == true,
                ChkDesktop.IsChecked == true,
                msg => Dispatcher.Invoke(() => StatusText.Text = msg));

            if (ChkLaunch.IsChecked == true)
            {
                Process.Start(new ProcessStartInfo { FileName = _installedExePath, UseShellExecute = true });
                Close();
                return;
            }

            InstallButtonText.Text = "Launch GameBoost";
            InstallButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Install failed: {ex.Message}";
            InstallButtonText.Text = "Retry Install";
            InstallButton.IsEnabled = true;
        }
    }

    private void ApplyTaskbarIcon()
    {
        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;
            var res = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico"));
            if (res?.Stream is null) return;
            using var stream = res.Stream;
            _bigIcon = new Icon(stream, 48, 48);
            stream.Position = 0;
            _smallIcon = new Icon(stream, 16, 16);
            SendMessage(hwnd, WmSetIcon, 1, _bigIcon.Handle);
            SendMessage(hwnd, WmSetIcon, 0, _smallIcon.Handle);
        }
        catch { }
    }

    private void OnTitleBarMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosed(EventArgs e)
    {
        _bigIcon?.Dispose();
        _smallIcon?.Dispose();
        base.OnClosed(e);
    }
}
