using GameBoost.Core.Interop;
using GameBoost.Core.Models;

namespace GameBoost.Core.Tweaks;

public sealed class MemoryPurgeTweak : IGameTweak
{
    public string Id => "memory-purge";
    public string DisplayName => "Purge Standby RAM for Iris Xe";
    public string Description => "Flushes cached Windows standby memory once (RAMMap-equivalent) so Intel Iris Xe has maximum contiguous VRAM headroom.";

    public bool IsEnabled(AppConfig config) => config.EnableMemoryPurge;

    public Task<TweakActionResult> ApplyAsync(TweakContext ctx, CancellationToken ct)
    {
        var (_, beforeMb) = MemoryPurgeNative.GetMemoryMb();

        if (ctx.DryRun)
        {
            ctx.Log($"[Dry-Run] Would purge Windows Standby Memory List (current available: {beforeMb:F0} MB)");
            return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Active, "[Dry-Run] Standby memory purge simulated."));
        }

        if (MemoryPurgeNative.TryPurgeStandbyList(out int ntStatus))
        {
            var (_, afterMb) = MemoryPurgeNative.GetMemoryMb();
            double deltaMb = Math.Max(0, afterMb - beforeMb);
            ctx.Log($"[Memory] Purged Standby List (+{deltaMb:F0} MB immediately freed, {afterMb / 1024.0:F2} GB available)");
            return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Active, $"Standby list purged (+{deltaMb:F0} MB freed)."));
        }

        ctx.Log($"[Memory] Standby list purge returned NTSTATUS 0x{ntStatus:X8}");
        return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Warning, $"Standby purge skipped (NTSTATUS 0x{ntStatus:X8})."));
    }

    public Task<TweakActionResult> RestoreAsync(TweakContext ctx, CancellationToken ct)
    {
        return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Restored, "Windows repopulates standby cache automatically."));
    }
}
