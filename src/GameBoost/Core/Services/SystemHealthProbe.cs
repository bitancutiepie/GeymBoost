using System.Diagnostics;
using System.Windows.Forms;
using GameBoost.Core.Interop;
using GameBoost.Core.Models;

namespace GameBoost.Core.Services;

public static class SystemHealthProbe
{
    public static HealthStatus CaptureHealth()
    {
        var (totalMb, availMb) = MemoryPurgeNative.GetMemoryMb();
        var powerStatus = SystemInformation.PowerStatus;
        bool isPluggedIn = powerStatus.PowerLineStatus != PowerLineStatus.Offline;
        int batteryPct = powerStatus.BatteryLifePercent <= 1.0f && powerStatus.BatteryLifePercent >= 0f
            ? (int)Math.Round(powerStatus.BatteryLifePercent * 100)
            : 100;

        int refreshHz = DisplayNative.GetPrimaryRefreshRateHz();
        PowerOverlayNative.TryGetActiveOverlay(out var overlayGuid);

        return new HealthStatus
        {
            TotalRamMb = totalMb,
            AvailableRamMb = availMb,
            IsPluggedIn = isPluggedIn,
            BatteryPercent = batteryPct,
            DisplayRefreshRateHz = refreshHz,
            CurrentPowerOverlayGuid = overlayGuid.ToString("D"),
            CurrentPowerOverlayName = PowerOverlayNative.GetOverlayFriendlyName(overlayGuid)
        };
    }

    public static List<RunningAppCandidate> ScanRunningAppCandidates(AppConfig config)
    {
        var candidates = new List<RunningAppCandidate>();
        var processes = Process.GetProcesses();

        try
        {
            var grouped = processes.GroupBy(p => p.ProcessName, StringComparer.OrdinalIgnoreCase);

            foreach (var group in grouped)
            {
                string name = group.Key;
                if (config.IsProcessHardProtected(name))
                {
                    continue;
                }

                double totalRamMb = 0;
                int count = 0;
                string? title = null;
                string? exePath = null;
                bool hasVisibleWindow = false;

                foreach (var p in group)
                {
                    count++;
                    try
                    {
                        totalRamMb += p.WorkingSet64 / (1024.0 * 1024.0);
                        if (!hasVisibleWindow && p.MainWindowHandle != IntPtr.Zero && !string.IsNullOrWhiteSpace(p.MainWindowTitle))
                        {
                            hasVisibleWindow = true;
                            title = p.MainWindowTitle;
                        }
                        exePath ??= TryGetPath(p);
                    }
                    catch
                    {
                        // Process exited or access restricted.
                    }
                }

                bool isProtected = config.IsProcessUserProtected(name);
                bool isHeavy = config.HeavyAppsToClose.Contains(name, StringComparer.OrdinalIgnoreCase);
                bool isUtility = config.UtilityAppsToPauseAndRelaunch.Contains(name, StringComparer.OrdinalIgnoreCase);

                // Show configured heavy/utility apps, visible user apps >= 20 MB, or protected gaming apps >= 30 MB
                if (!isHeavy && !isUtility && !(hasVisibleWindow && totalRamMb >= 20) && !(isProtected && totalRamMb >= 30))
                {
                    continue;
                }

                var category = isUtility
                    ? AppCategory.Utility
                    : (isHeavy ? AppCategory.Heavy : AppCategory.Other);

                candidates.Add(new RunningAppCandidate
                {
                    ProcessName = name,
                    DisplayTitle = string.IsNullOrWhiteSpace(title) ? name : $"{name} ({Truncate(title, 34)})",
                    RamMb = Math.Round(totalRamMb, 1),
                    ProcessCount = count,
                    Category = category,
                    IsProtected = isProtected,
                    IsSelectedToClose = !isProtected && (isHeavy || isUtility),
                    ExecutablePath = exePath
                });
            }
        }
        finally
        {
            foreach (var p in processes) p.Dispose();
        }

        return candidates
            .OrderByDescending(c => c.IsSelectedToClose)
            .ThenBy(c => c.IsProtected)
            .ThenByDescending(c => c.RamMb)
            .ToList();
    }

    private static string? TryGetPath(Process p)
    {
        try { return p.MainModule?.FileName; }
        catch { return null; }
    }

    private static string Truncate(string text, int maxLen)
        => text.Length <= maxLen ? text : text[..(maxLen - 1)] + "…";
}
