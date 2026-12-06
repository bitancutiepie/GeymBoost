using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Windows;
using GameBoost.Core.Models;
using GameBoost.Core.Services;
using Microsoft.Win32;

namespace GameBoost.Setup;

public static class SetupInstaller
{
    private const string PayloadResourceName = "GameBoost.Setup.Payload.GameBoostPayload.zip";
    private const string UninstallRegKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\GameBoost";

    public static string DefaultInstallDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "GameBoost");

    public static string StartMenuShortcutPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs", "GameBoost.lnk");

    public static string DesktopShortcutPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "GameBoost.lnk");

    public static async Task<string> InstallAsync(
        AppConfig adaptedConfig,
        bool createStartMenu,
        bool createDesktop,
        Action<string> reportStatus)
    {
        string installDir = DefaultInstallDir;
        string exePath = Path.Combine(installDir, "GameBoost.exe");
        string uninstallerPath = Path.Combine(installDir, "Uninstall.exe");

        await Task.Run(() =>
        {
            reportStatus("Extracting GameBoost files...");
            Directory.CreateDirectory(installDir);

            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(PayloadResourceName)
                ?? throw new InvalidOperationException("Embedded GameBoost payload is missing in this build.");

            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                foreach (var entry in archive.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name)) continue;
                    string dest = Path.Combine(installDir, entry.FullName);
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                    entry.ExtractToFile(dest, overwrite: true);
                }
            }

            if (!string.IsNullOrWhiteSpace(Environment.ProcessPath) && File.Exists(Environment.ProcessPath))
            {
                File.Copy(Environment.ProcessPath, uninstallerPath, overwrite: true);
            }

            reportStatus("Saving PC-adapted configuration...");
            new ConfigStore().Save(adaptedConfig);

            if (createStartMenu)
            {
                reportStatus("Creating Start Menu shortcut...");
                CreateShortcut(StartMenuShortcutPath, exePath, installDir);
            }

            if (createDesktop)
            {
                reportStatus("Creating Desktop shortcut...");
                CreateShortcut(DesktopShortcutPath, exePath, installDir);
            }

            reportStatus("Registering Windows Uninstall entry...");
            using var key = Registry.LocalMachine.CreateSubKey(UninstallRegKey);
            key.SetValue("DisplayName", "GameBoost");
            key.SetValue("DisplayVersion", "1.0.0");
            key.SetValue("Publisher", "bitancutiepie");
            key.SetValue("DisplayIcon", $"{exePath},0");
            key.SetValue("InstallLocation", installDir);
            key.SetValue("UninstallString", $"\"{uninstallerPath}\" --uninstall");
            key.SetValue("NoModify", 1, RegistryValueKind.DWord);
            key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        });

        reportStatus("Install complete!");
        return exePath;
    }

    public static void RunInteractiveUninstall()
    {
        var confirm = System.Windows.MessageBox.Show(
            "Uninstall GameBoost and remove its shortcuts?\n\nAny active Game Mode settings will be restored first.",
            "Uninstall GameBoost",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        try
        {
            string installDir = DefaultInstallDir;
            string exePath = Path.Combine(installDir, "GameBoost.exe");

            if (File.Exists(exePath))
            {
                using var recoverProc = Process.Start(new ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = "--recover-if-dirty",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                recoverProc?.WaitForExit(8000);
            }

            new RecoveryTaskManager().UnregisterCrashRecoveryTask();

            TryDeleteFile(StartMenuShortcutPath);
            TryDeleteFile(DesktopShortcutPath);
            Registry.LocalMachine.DeleteSubKeyTree(UninstallRegKey, throwOnMissingSubKey: false);

            if (Directory.Exists(installDir))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = $"/c ping 127.0.0.1 -n 3 > nul & rmdir /s /q \"{installDir}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
            }

            System.Windows.MessageBox.Show("GameBoost has been uninstalled cleanly.", "Uninstall GameBoost", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"Uninstall encountered an issue: {ex.Message}", "Uninstall GameBoost", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static void CreateShortcut(string shortcutPath, string targetPath, string workingDir)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell")
            ?? throw new InvalidOperationException("WScript.Shell unavailable.");
        dynamic shell = Activator.CreateInstance(shellType)!;
        dynamic shortcut = shell.CreateShortcut(shortcutPath);
        shortcut.TargetPath = targetPath;
        shortcut.WorkingDirectory = workingDir;
        shortcut.IconLocation = $"{targetPath},0";
        shortcut.Description = "GameBoost PC Gaming Optimizer";
        shortcut.Save();
    }

    private static void TryDeleteFile(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }
}
