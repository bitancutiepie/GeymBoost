using System.Threading;
using System.Windows;
using GameBoost.Core.Services;
using GameBoost.UI;

namespace GameBoost;

public partial class App : System.Windows.Application
{
    private Mutex? _singleInstanceMutex;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        bool recoverIfDirty = e.Args.Any(a => a.Equals("--recover-if-dirty", StringComparison.OrdinalIgnoreCase));
        bool dryRun = e.Args.Any(a => a.Equals("--dry-run", StringComparison.OrdinalIgnoreCase));

        if (recoverIfDirty)
        {
            await RunHeadlessRecoveryAsync();
            Shutdown(0);
            return;
        }

        _singleInstanceMutex = new Mutex(initiallyOwned: true, "Global\\GameBoost_SingleInstance_Mutex", out bool createdNew);
        if (!createdNew)
        {
            System.Windows.MessageBox.Show(
                "GameBoost is already running (check your system tray).",
                "GameBoost",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown(0);
            return;
        }

        var window = new MainWindow(dryRun);
        MainWindow = window;
        window.Show();
    }

    private static async Task RunHeadlessRecoveryAsync()
    {
        try
        {
            var config = new ConfigStore().Load();
            var orchestrator = GameModeOrchestrator.CreateDefault();
            var report = await orchestrator.RecoverIfDirtyAsync(config);
            if (report is not null)
            {
                using var tray = new TrayManager();
                tray.ShowBalloon(
                    "GameBoost Recovery Complete",
                    "Detected an unexpected restart while Game Mode was active. Power mode, services, Wi-Fi, and notifications were restored.");
                await Task.Delay(3500);
            }
        }
        catch
        {
            // Never crash on logon recovery.
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }
}
