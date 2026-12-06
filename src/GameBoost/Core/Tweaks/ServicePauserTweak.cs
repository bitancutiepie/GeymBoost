using GameBoost.Core.Interop;
using GameBoost.Core.Models;

namespace GameBoost.Core.Tweaks;

public sealed class ServicePauserTweak : IGameTweak
{
    public string Id => "service-pauser";
    public string DisplayName => "Pause Non-Essential Windows Services";
    public string Description => "Pauses indexing (WSearch), SysMain, Windows Update, Intel Telemetry, and MS PC Manager; never touches anti-cheat, audio, or Huawei thermal services.";

    public bool IsEnabled(AppConfig config) => config.EnableServicePauser;

    public async Task<TweakActionResult> ApplyAsync(TweakContext ctx, CancellationToken ct)
    {
        var safeTargets = ctx.Config.TargetServices
            .Where(ctx.Config.IsServiceSafeToPause)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        int stopped = 0;
        int skipped = 0;
        var details = new List<string>();

        foreach (var serviceName in safeTargets)
        {
            ct.ThrowIfCancellationRequested();

            if (!ServiceControlNative.TryIsServiceRunning(serviceName, out bool isRunning) || !isRunning)
            {
                continue;
            }

            if (ctx.DryRun)
            {
                ctx.Snapshot.StoppedServices.Add(new ServiceSnapshotRecord { ServiceName = serviceName, WasRunning = true });
                stopped++;
                details.Add($"[Dry-Run] Would stop {serviceName}");
                ctx.Log($"[Dry-Run] Would stop service {serviceName}");
                continue;
            }

            // Record before stopping so crash recovery restores it even if interrupted mid-stop.
            var record = new ServiceSnapshotRecord { ServiceName = serviceName, WasRunning = true };
            ctx.Snapshot.StoppedServices.Add(record);

            var (ok, msg) = await ServiceControlNative.StopServiceAsync(serviceName, TimeSpan.FromSeconds(5), ct);
            if (ok)
            {
                stopped++;
                details.Add($"Paused {serviceName}");
                ctx.Log($"[Services] Paused {serviceName}");
            }
            else
            {
                ctx.Snapshot.StoppedServices.Remove(record);
                skipped++;
                details.Add($"Skipped {serviceName} ({msg})");
                ctx.Log($"[Services] Skipped {serviceName}: {msg}");
            }
        }

        if (stopped == 0 && skipped == 0)
        {
            return new TweakActionResult(Id, DisplayName, TweakStatus.Skipped, "All target background services were already stopped.");
        }

        var status = stopped > 0 ? TweakStatus.Active : TweakStatus.Warning;
        var summary = skipped > 0
            ? $"Paused {stopped} service(s); skipped {skipped}."
            : $"Paused {stopped} background service(s).";

        return new TweakActionResult(Id, DisplayName, status, summary, details);
    }

    public async Task<TweakActionResult> RestoreAsync(TweakContext ctx, CancellationToken ct)
    {
        var toRestore = ctx.Snapshot.StoppedServices
            .Where(s => s.WasRunning)
            .DistinctBy(s => s.ServiceName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (toRestore.Count == 0)
        {
            return new TweakActionResult(Id, DisplayName, TweakStatus.Restored, "No paused services to restart.");
        }

        int restarted = 0;
        int failed = 0;
        var details = new List<string>();

        foreach (var rec in toRestore)
        {
            ct.ThrowIfCancellationRequested();

            if (ctx.DryRun)
            {
                restarted++;
                details.Add($"[Dry-Run] Would restart {rec.ServiceName}");
                ctx.Log($"[Dry-Run] Would restart service {rec.ServiceName}");
                continue;
            }

            var (ok, msg) = await ServiceControlNative.StartServiceAsync(rec.ServiceName, TimeSpan.FromSeconds(6), ct);
            if (ok)
            {
                restarted++;
                details.Add($"Restarted {rec.ServiceName}");
                ctx.Log($"[Services] Restarted {rec.ServiceName}");
            }
            else
            {
                failed++;
                details.Add($"Could not restart {rec.ServiceName} ({msg})");
                ctx.Log($"[Services] Failed to restart {rec.ServiceName}: {msg}");
            }
        }

        var status = failed == 0 ? TweakStatus.Restored : TweakStatus.Warning;
        return new TweakActionResult(Id, DisplayName, status, $"Restarted {restarted}/{toRestore.Count} service(s).", details);
    }
}
