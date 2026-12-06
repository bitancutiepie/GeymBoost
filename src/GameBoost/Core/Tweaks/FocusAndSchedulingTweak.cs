using GameBoost.Core.Models;
using Microsoft.Win32;

namespace GameBoost.Core.Tweaks;

public sealed class FocusAndSchedulingTweak : IGameTweak
{
    private const string PushNotifKeyPath = @"Software\Microsoft\Windows\CurrentVersion\PushNotifications";
    private const string GameBarKeyPath = @"Software\Microsoft\GameBar";
    private const string MmcssGamesKeyPath = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games";

    public string Id => "focus-scheduling";
    public string DisplayName => "Do Not Disturb & Game Scheduling";
    public string Description => "Silences Windows toast notifications while gaming and applies Windows MMCSS High priority for Games.";

    public bool IsEnabled(AppConfig config) => config.EnableFocusAndScheduling;

    public Task<TweakActionResult> ApplyAsync(TweakContext ctx, CancellationToken ct)
    {
        var snap = new FocusSnapshotRecord();

        // Capture current values
        using (var pushKey = Registry.CurrentUser.OpenSubKey(PushNotifKeyPath, writable: false))
        {
            var val = pushKey?.GetValue("ToastEnabled");
            if (val is int i) { snap.HadToastEnabledValue = true; snap.PreviousToastEnabled = i; }
        }

        using (var gbKey = Registry.CurrentUser.OpenSubKey(GameBarKeyPath, writable: false))
        {
            var val = gbKey?.GetValue("AutoGameModeEnabled");
            if (val is int i) { snap.HadAutoGameMode = true; snap.PreviousAutoGameMode = i; }
        }

        using (var mmcssKey = Registry.LocalMachine.OpenSubKey(MmcssGamesKeyPath, writable: false))
        {
            if (mmcssKey?.GetValue("GPU Priority") is int gp) { snap.HadMmcssGpuPriority = true; snap.PreviousMmcssGpuPriority = gp; }
            if (mmcssKey?.GetValue("Priority") is int pr) { snap.HadMmcssPriority = true; snap.PreviousMmcssPriority = pr; }
            if (mmcssKey?.GetValue("Scheduling Category") is string sc) { snap.HadMmcssSchedulingCategory = true; snap.PreviousMmcssSchedulingCategory = sc; }
        }

        ctx.Snapshot.FocusSnapshot = snap;

        if (ctx.DryRun)
        {
            ctx.Log("[Dry-Run] Would enable Do Not Disturb (ToastEnabled=0) and MMCSS Games High scheduling.");
            return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Active, "[Dry-Run] Notifications muted & MMCSS High simulated."));
        }

        try
        {
            using (var pushKey = Registry.CurrentUser.CreateSubKey(PushNotifKeyPath))
            {
                pushKey.SetValue("ToastEnabled", 0, RegistryValueKind.DWord);
            }

            using (var gbKey = Registry.CurrentUser.CreateSubKey(GameBarKeyPath))
            {
                gbKey.SetValue("AutoGameModeEnabled", 1, RegistryValueKind.DWord);
            }

            using (var mmcssKey = Registry.LocalMachine.OpenSubKey(MmcssGamesKeyPath, writable: true))
            {
                if (mmcssKey is not null)
                {
                    mmcssKey.SetValue("GPU Priority", 8, RegistryValueKind.DWord);
                    mmcssKey.SetValue("Priority", 6, RegistryValueKind.DWord);
                    mmcssKey.SetValue("Scheduling Category", "High", RegistryValueKind.String);
                }
            }

            ctx.Log("[Focus] Notifications silenced & MMCSS Games profile tuned.");
            return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Active, "Notifications muted & Windows Games priority tuned."));
        }
        catch (Exception ex)
        {
            ctx.Log($"[Focus] Warning applying registry settings: {ex.Message}");
            return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Warning, $"Partial apply: {ex.Message}"));
        }
    }

    public Task<TweakActionResult> RestoreAsync(TweakContext ctx, CancellationToken ct)
    {
        var snap = ctx.Snapshot.FocusSnapshot;
        if (snap is null)
        {
            return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Restored, "No notification/scheduling changes to revert."));
        }

        if (ctx.DryRun)
        {
            ctx.Log("[Dry-Run] Would restore notifications & MMCSS Games values.");
            return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Restored, "[Dry-Run] Restored notification & scheduling settings."));
        }

        try
        {
            using (var pushKey = Registry.CurrentUser.CreateSubKey(PushNotifKeyPath))
            {
                RestoreOrDeleteDword(pushKey, "ToastEnabled", snap.HadToastEnabledValue, snap.PreviousToastEnabled);
            }

            using (var gbKey = Registry.CurrentUser.CreateSubKey(GameBarKeyPath))
            {
                RestoreOrDeleteDword(gbKey, "AutoGameModeEnabled", snap.HadAutoGameMode, snap.PreviousAutoGameMode);
            }

            using (var mmcssKey = Registry.LocalMachine.OpenSubKey(MmcssGamesKeyPath, writable: true))
            {
                if (mmcssKey is not null)
                {
                    RestoreOrDeleteDword(mmcssKey, "GPU Priority", snap.HadMmcssGpuPriority, snap.PreviousMmcssGpuPriority);
                    RestoreOrDeleteDword(mmcssKey, "Priority", snap.HadMmcssPriority, snap.PreviousMmcssPriority);
                    if (snap.HadMmcssSchedulingCategory && snap.PreviousMmcssSchedulingCategory is not null)
                        mmcssKey.SetValue("Scheduling Category", snap.PreviousMmcssSchedulingCategory, RegistryValueKind.String);
                    else if (!snap.HadMmcssSchedulingCategory)
                        mmcssKey.DeleteValue("Scheduling Category", throwOnMissingValue: false);
                }
            }

            ctx.Log("[Focus] Restored Windows notifications & MMCSS Games profile.");
            return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Restored, "Restored notifications & scheduling settings."));
        }
        catch (Exception ex)
        {
            ctx.Log($"[Focus] Restore warning: {ex.Message}");
            return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Warning, $"Partial restore: {ex.Message}"));
        }
    }

    private static void RestoreOrDeleteDword(RegistryKey key, string name, bool hadValue, int? previousValue)
    {
        if (hadValue && previousValue.HasValue)
            key.SetValue(name, previousValue.Value, RegistryValueKind.DWord);
        else if (!hadValue)
            key.DeleteValue(name, throwOnMissingValue: false);
    }
}
