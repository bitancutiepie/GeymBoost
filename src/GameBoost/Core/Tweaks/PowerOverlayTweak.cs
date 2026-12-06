using GameBoost.Core.Interop;
using GameBoost.Core.Models;

namespace GameBoost.Core.Tweaks;

public sealed class PowerOverlayTweak : IGameTweak
{
    public string Id => "power-overlay";
    public string DisplayName => "Best Performance Power Mode";
    public string Description => "Switches Windows 11 S0ix Power Mode Overlay to Best Performance and restores your prior mode on Turn Off.";

    public bool IsEnabled(AppConfig config) => config.EnablePowerOverlay;

    public Task<TweakActionResult> ApplyAsync(TweakContext ctx, CancellationToken ct)
    {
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
}
