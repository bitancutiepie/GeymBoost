using System.Diagnostics;
using System.Text.RegularExpressions;
using GameBoost.Core.Interop;
using GameBoost.Core.Models;

namespace GameBoost.Core.Tweaks;

public sealed class PowerOverlayTweak : IGameTweak
{
    public string Id => "power-overlay";
    public string DisplayName => "Best Performance Power Mode";
    public string Description => "Switches Windows to Best Performance (Power Overlay on S0ix laptops or High/Ultimate Power Plan on desktops) and restores on Turn Off.";

    public bool IsEnabled(AppConfig config) => config.EnablePowerOverlay;

    public Task<TweakActionResult> ApplyAsync(TweakContext ctx, CancellationToken ct)
    {
        // Classic Desktop / non-S0ix Power Plan path when available
        if (!string.IsNullOrWhiteSpace(ctx.Config.HighPerformancePlanGuid))
        {
            var currentPlan = GetActivePowerPlanGuid();
            if (!string.IsNullOrWhiteSpace(currentPlan))
            {
                ctx.Snapshot.PreviousPowerPlanGuid = currentPlan;
                if (currentPlan.Equals(ctx.Config.HighPerformancePlanGuid, StringComparison.OrdinalIgnoreCase))
                {
                    return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Active, "Already on High/Ultimate Performance plan."));
                }

                if (ctx.DryRun)
                {
                    ctx.Log($"[Dry-Run] Would switch Power Plan -> {ctx.Config.HighPerformancePlanGuid}");
                    return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Active, "[Dry-Run] High Performance power plan simulated."));
                }

                if (SetActivePowerPlan(ctx.Config.HighPerformancePlanGuid))
                {
                    ctx.Log("[Power] Switched to High/Ultimate Performance power plan.");
                    return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Active, "Switched to High/Ultimate Performance power plan."));
                }
            }
        }

        if (!PowerOverlayNative.TryGetActiveOverlay(out var currentGuid))
        {
            return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Skipped, "Power overlay API unavailable on this Windows build."));
        }

        ctx.Snapshot.PreviousPowerOverlayGuid = currentGuid.ToString("D");
        var prevName = PowerOverlayNative.GetOverlayFriendlyName(currentGuid);

        if (currentGuid == PowerOverlayNative.BestPerformanceGuid)
        {
            ctx.Log($"[Power] Already on Best Performance.");
            return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Active, "Already set to Best Performance."));
        }

        if (ctx.DryRun)
        {
            ctx.Log($"[Dry-Run] Would switch Power Mode: {prevName} -> Best Performance");
            return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Active, $"[Dry-Run] {prevName} -> Best Performance"));
        }

        if (PowerOverlayNative.TrySetActiveOverlay(PowerOverlayNative.BestPerformanceGuid, out uint err))
        {
            ctx.Log($"[Power] Switched Power Mode: {prevName} -> Best Performance");
            return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Active, $"Switched from {prevName} to Best Performance."));
        }

        return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Warning, $"Could not change power overlay (code {err})."));
    }

    public Task<TweakActionResult> RestoreAsync(TweakContext ctx, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(ctx.Snapshot.PreviousPowerPlanGuid))
        {
            if (ctx.DryRun)
            {
                ctx.Log($"[Dry-Run] Would restore Power Plan -> {ctx.Snapshot.PreviousPowerPlanGuid}");
                return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Restored, "[Dry-Run] Restored previous power plan."));
            }

            if (SetActivePowerPlan(ctx.Snapshot.PreviousPowerPlanGuid))
            {
                ctx.Log("[Power] Restored previous Windows power plan.");
                return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Restored, "Restored previous power plan."));
            }
        }

        if (string.IsNullOrWhiteSpace(ctx.Snapshot.PreviousPowerOverlayGuid)
            || !Guid.TryParse(ctx.Snapshot.PreviousPowerOverlayGuid, out var prevGuid))
        {
            return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Restored, "No power overlay change to revert."));
        }

        var prevName = PowerOverlayNative.GetOverlayFriendlyName(prevGuid);
        if (ctx.DryRun)
        {
            ctx.Log($"[Dry-Run] Would restore Power Mode -> {prevName}");
            return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Restored, $"[Dry-Run] Restored to {prevName}."));
        }

        if (PowerOverlayNative.TrySetActiveOverlay(prevGuid, out uint err))
        {
            ctx.Log($"[Power] Restored Power Mode -> {prevName}");
            return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Restored, $"Restored Power Mode to {prevName}."));
        }

        return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Warning, $"Failed to restore Power Mode to {prevName} (code {err})."));
    }

    private static string? GetActivePowerPlanGuid()
    {
        try
        {
            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = "powercfg.exe",
                Arguments = "/getactivescheme",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true
            });
            if (proc is null) return null;
            string output = proc.StandardOutput.ReadToEnd();
            proc.WaitForExit(3000);
            var m = Regex.Match(output, @"([0-9a-fA-F\-]{36})");
            return m.Success ? m.Groups[1].Value : null;
        }
        catch
        {
            return null;
        }
    }

    private static bool SetActivePowerPlan(string guid)
    {
        try
        {
            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = "powercfg.exe",
                Arguments = $"/setactive {guid}",
                UseShellExecute = false,
                CreateNoWindow = true
            });
            if (proc is null) return false;
            proc.WaitForExit(3000);
            return proc.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }
}
