using System.Diagnostics;
using System.IO;
using GameBoost.Core.Models;

namespace GameBoost.Core.Tweaks;

public sealed class AppCloserTweak : IGameTweak
{
    public string Id => "app-closer";
    public string DisplayName => "Close Heavy Background Apps";
    public string Description => "Gracefully closes selected heavy apps & tray utilities (never force-kills unsaved windows; protects Discord & launchers).";

    public bool IsEnabled(AppConfig config) => config.EnableAppCloser;

    public async Task<TweakActionResult> ApplyAsync(TweakContext ctx, CancellationToken ct)
    {
        var targets = FilterSafeTargets(ctx.SelectedAppsToClose, ctx.Config);
        if (targets.Count == 0)
        {
            return new TweakActionResult(Id, DisplayName, TweakStatus.Skipped, "No running apps selected to close.");
        }

        int closedCount = 0;
        int skippedCount = 0;
        var details = new List<string>();

        foreach (var candidate in targets)
        {
            ct.ThrowIfCancellationRequested();
            var outcome = await CloseSingleAppAsync(candidate, ctx.Config, ctx.Snapshot, ctx.DryRun, ctx.Log, ct);
            if (outcome.Closed)
            {
                closedCount++;
                details.Add(outcome.Message);
            }
            else if (outcome.SkippedUnsaved)
            {
                skippedCount++;
                details.Add(outcome.Message);
            }
        }

        var status = closedCount > 0 ? TweakStatus.Active : (skippedCount > 0 ? TweakStatus.Warning : TweakStatus.Skipped);
        var summary = skippedCount > 0
            ? $"Closed {closedCount} app(s); skipped {skippedCount} with open/unsaved windows."
            : $"Closed {closedCount} app(s).";

        return new TweakActionResult(Id, DisplayName, status, summary, details);
    }

    public Task<TweakActionResult> RestoreAsync(TweakContext ctx, CancellationToken ct)
    {
        var toRelaunch = new List<ClosedAppRecord>();
        toRelaunch.AddRange(ctx.Snapshot.ClosedUtilities);

        if (ctx.ReopenHeavyAppsOnRestore)
        {
            toRelaunch.AddRange(ctx.Snapshot.ClosedHeavyApps);
        }

        if (toRelaunch.Count == 0)
        {
            return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Restored, "No tray utilities needed relaunching."));
        }

        int launched = 0;
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var details = new List<string>();

        foreach (var rec in toRelaunch)
        {
            if (string.IsNullOrWhiteSpace(rec.ExecutablePath) || !seenPaths.Add(rec.ExecutablePath))
            {
                continue;
            }

            if (ctx.DryRun)
            {
                launched++;
                details.Add($"[Dry-Run] Would relaunch {rec.ProcessName}");
                ctx.Log($"[Dry-Run] Would relaunch {rec.ProcessName} ({rec.ExecutablePath})");
                continue;
            }

            if (!File.Exists(rec.ExecutablePath))
            {
                details.Add($"Missing executable for {rec.ProcessName}");
                continue;
            }

            if (Process.GetProcessesByName(rec.ProcessName).Length > 0)
            {
                continue;
            }

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = rec.ExecutablePath,
                    UseShellExecute = true
                });
                launched++;
                details.Add($"Relaunched {rec.ProcessName}");
                ctx.Log($"[Apps] Relaunched {rec.ProcessName}");
            }
            catch (Exception ex)
            {
                details.Add($"Could not relaunch {rec.ProcessName}: {ex.Message}");
                ctx.Log($"[Apps] Could not relaunch {rec.ProcessName}: {ex.Message}");
            }
        }

        return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Restored, $"Relaunched {launched} app(s).", details));
    }

    public static async Task<(bool Closed, bool SkippedUnsaved, string Message)> CloseSingleAppAsync(
        RunningAppCandidate candidate,
        AppConfig config,
        SessionSnapshot? snapshot,
        bool dryRun,
        Action<string> log,
        CancellationToken ct)
    {
        if (config.IsProcessHardProtected(candidate.ProcessName))
        {
            return (false, false, $"Protected system/anti-cheat process: {candidate.ProcessName}");
        }

        bool isUtility = candidate.Category == AppCategory.Utility
                         || config.UtilityAppsToPauseAndRelaunch.Contains(candidate.ProcessName, StringComparer.OrdinalIgnoreCase);

        if (dryRun)
        {
            if (snapshot is not null)
            {
                RecordClosure(snapshot, candidate.ProcessName, candidate.ExecutablePath, isUtility);
            }
            var msg = $"[Dry-Run] Would close {candidate.ProcessName} (~{candidate.RamMb:F0} MB)";
            log($"[Dry-Run] Would close {candidate.ProcessName} ({(isUtility ? "utility" : "heavy")})");
            return (true, false, msg);
        }

        var procs = Process.GetProcessesByName(candidate.ProcessName);
        if (procs.Length == 0)
        {
            return (true, false, $"{candidate.ProcessName} already closed");
        }

        try
        {
            string? exePath = candidate.ExecutablePath ?? TryGetExePath(procs);
            bool anyVisibleWindow = false;

            foreach (var p in procs)
            {
                try
                {
                    if (p.MainWindowHandle != IntPtr.Zero)
                    {
                        anyVisibleWindow = true;
                        p.CloseMainWindow();
                    }
                }
                catch
                {
                    // Process may have already exited.
                }
            }

            var deadline = DateTime.UtcNow.AddSeconds(4);
            while (DateTime.UtcNow < deadline && procs.Any(IsStillAlive))
            {
                ct.ThrowIfCancellationRequested();
                await Task.Delay(150, ct);
            }

            bool stillRunning = procs.Any(IsStillAlive);
            if (stillRunning && !anyVisibleWindow && isUtility)
            {
                foreach (var p in procs.Where(IsStillAlive))
                {
                    try { p.Kill(entireProcessTree: false); } catch { }
                }
                await Task.Delay(350, ct);
                stillRunning = procs.Any(IsStillAlive);
            }

            if (!stillRunning)
            {
                if (snapshot is not null)
                {
                    RecordClosure(snapshot, candidate.ProcessName, exePath, isUtility);
                }
                var msg = $"Closed {candidate.ProcessName} (~{candidate.RamMb:F0} MB)";
                log($"[Apps] {msg}");
                return (true, false, msg);
            }

            var skipMsg = $"Skipped {candidate.ProcessName} (open/unsaved window)";
            log($"[Apps] {skipMsg}");
            return (false, true, skipMsg);
        }
        finally
        {
            foreach (var p in procs) p.Dispose();
        }
    }

    public static List<RunningAppCandidate> FilterSafeTargets(IEnumerable<RunningAppCandidate> candidates, AppConfig config)
    {
        return candidates
            .Where(c => c.IsSelectedToClose && !config.IsProcessHardProtected(c.ProcessName))
            .GroupBy(c => c.ProcessName, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();
    }

    private static void RecordClosure(SessionSnapshot snapshot, string processName, string? exePath, bool isUtility)
    {
        var rec = new ClosedAppRecord
        {
            ProcessName = processName,
            ExecutablePath = exePath,
            IsUtility = isUtility
        };

        var targetList = isUtility ? snapshot.ClosedUtilities : snapshot.ClosedHeavyApps;
        if (!targetList.Any(x => x.ProcessName.Equals(processName, StringComparison.OrdinalIgnoreCase)))
        {
            targetList.Add(rec);
        }
    }

    private static string? TryGetExePath(Process[] procs)
    {
        foreach (var p in procs)
        {
            try
            {
                var path = p.MainModule?.FileName;
                if (!string.IsNullOrWhiteSpace(path)) return path;
            }
            catch
            {
                // Access denied or exited.
            }
        }
        return null;
    }

    private static bool IsStillAlive(Process p)
    {
        try { return !p.HasExited; }
        catch { return false; }
    }
}
