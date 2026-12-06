using GameBoost.Core.Interop;
using GameBoost.Core.Models;
using GameBoost.Core.Tweaks;

namespace GameBoost.Core.Services;

public sealed record SessionOperationReport(
    bool Success,
    SessionSnapshot Snapshot,
    IReadOnlyList<TweakActionResult> Results,
    double RamDeltaMb,
    string? ErrorMessage = null);

public sealed class GameModeOrchestrator
{
    private readonly IReadOnlyList<IGameTweak> _tweaks;
    private readonly SnapshotStore _snapshotStore;
    private readonly IRecoveryTaskManager _recoveryTaskManager;
    private readonly Func<double> _availableRamMbProvider;
    private readonly string _executablePath;

    public IReadOnlyList<IGameTweak> Tweaks => _tweaks;

    public GameModeOrchestrator(
        IReadOnlyList<IGameTweak> tweaks,
        SnapshotStore snapshotStore,
        IRecoveryTaskManager recoveryTaskManager,
        Func<double>? availableRamMbProvider = null,
        string? executablePath = null)
    {
        _tweaks = tweaks;
        _snapshotStore = snapshotStore;
        _recoveryTaskManager = recoveryTaskManager;
        _availableRamMbProvider = availableRamMbProvider ?? (() => MemoryPurgeNative.GetMemoryMb().AvailableMb);
        _executablePath = executablePath ?? Environment.ProcessPath ?? string.Empty;
    }

    public static GameModeOrchestrator CreateDefault(SnapshotStore? snapshotStore = null)
    {
        var tweaks = new IGameTweak[]
        {
            new PowerOverlayTweak(),
            new AppCloserTweak(),
            new ServicePauserTweak(),
            new MemoryPurgeTweak(),
            new WifiLatencyTweak(),
            new FocusAndSchedulingTweak()
        };

        return new GameModeOrchestrator(
            tweaks,
            snapshotStore ?? new SnapshotStore(),
            new RecoveryTaskManager());
    }

    public async Task<SessionOperationReport> ActivateAsync(
        AppConfig config,
        IReadOnlyList<RunningAppCandidate> selectedAppsToClose,
        bool dryRun,
        Action<TweakActionResult>? onTweakCompleted = null,
        Action<string>? log = null,
        CancellationToken ct = default)
    {
        var logger = log ?? (_ => { });
        var ramBefore = _availableRamMbProvider();

        var snapshot = new SessionSnapshot
        {
            IsActive = true,
            IsDryRun = dryRun,
            StartedAtUtc = DateTimeOffset.UtcNow,
            RamAvailableBeforeMb = ramBefore
        };

        var results = new List<TweakActionResult>();
        var ctx = new TweakContext
        {
            Config = config,
            Snapshot = snapshot,
            DryRun = dryRun,
            SelectedAppsToClose = selectedAppsToClose,
            ReopenHeavyAppsOnRestore = config.ReopenHeavyAppsOnRestore,
            Log = logger
        };

        _snapshotStore.SaveAtomic(snapshot);
        if (!dryRun && !string.IsNullOrWhiteSpace(_executablePath))
        {
            var registered = _recoveryTaskManager.RegisterCrashRecoveryTask(_executablePath);
            logger(registered
                ? "[Recovery] Registered boot crash-recovery guard."
                : "[Recovery] Warning: could not register boot crash-recovery task.");
        }

        try
        {
            foreach (var tweak in _tweaks)
            {
                ct.ThrowIfCancellationRequested();

                if (!tweak.IsEnabled(config))
                {
                    var skipped = new TweakActionResult(tweak.Id, tweak.DisplayName, TweakStatus.Skipped, "Disabled by user.");
                    results.Add(skipped);
                    onTweakCompleted?.Invoke(skipped);
                    continue;
                }

                var result = await tweak.ApplyAsync(ctx, ct);
                results.Add(result);
                onTweakCompleted?.Invoke(result);

                if (result.Status is TweakStatus.Active or TweakStatus.Warning)
                {
                    snapshot.AppliedTweakIds.Add(tweak.Id);
                    _snapshotStore.SaveAtomic(snapshot);
                }
                else if (result.Status == TweakStatus.Failed)
                {
                    throw new InvalidOperationException($"{tweak.DisplayName} failed: {result.Summary}");
                }
            }

            snapshot.RamAvailableAfterMb = _availableRamMbProvider();
            _snapshotStore.SaveAtomic(snapshot);

            double deltaMb = snapshot.RamAvailableAfterMb - snapshot.RamAvailableBeforeMb;
            return new SessionOperationReport(true, snapshot, results, deltaMb);
        }
        catch (Exception ex)
        {
            logger($"[Orchestrator] Activation failed ({ex.Message}); rolling back applied tweaks...");
            await RollbackAppliedTweaksAsync(config, snapshot, dryRun, reopenHeavyApps: false, onTweakCompleted, logger, CancellationToken.None);
            snapshot.IsActive = false;
            _snapshotStore.Delete();
            if (!dryRun)
            {
                _recoveryTaskManager.UnregisterCrashRecoveryTask();
            }

            return new SessionOperationReport(false, snapshot, results, 0, ex.Message);
        }
    }

    public async Task<SessionOperationReport> DeactivateAsync(
        AppConfig config,
        SessionSnapshot snapshot,
        bool reopenHeavyApps,
        Action<TweakActionResult>? onTweakCompleted = null,
        Action<string>? log = null,
        CancellationToken ct = default)
    {
        var logger = log ?? (_ => { });
        var results = await RollbackAppliedTweaksAsync(config, snapshot, snapshot.IsDryRun, reopenHeavyApps, onTweakCompleted, logger, ct);

        snapshot.IsActive = false;
        _snapshotStore.Delete();
        if (!snapshot.IsDryRun)
        {
            _recoveryTaskManager.UnregisterCrashRecoveryTask();
            logger("[Recovery] Removed boot crash-recovery guard (clean exit).");
        }

        return new SessionOperationReport(true, snapshot, results, 0);
    }

    public async Task<SessionOperationReport?> RecoverIfDirtyAsync(
        AppConfig config,
        Action<string>? log = null,
        CancellationToken ct = default)
    {
        var dirty = _snapshotStore.LoadActive();
        if (dirty is null)
        {
            _recoveryTaskManager.UnregisterCrashRecoveryTask();
            return null;
        }

        log?.Invoke($"[Recovery] Found dirty session {dirty.SessionId} from {dirty.StartedAtUtc:u}. Restoring system state...");
        return await DeactivateAsync(config, dirty, reopenHeavyApps: false, log: log, ct: ct);
    }

    private async Task<List<TweakActionResult>> RollbackAppliedTweaksAsync(
        AppConfig config,
        SessionSnapshot snapshot,
        bool dryRun,
        bool reopenHeavyApps,
        Action<TweakActionResult>? onTweakCompleted,
        Action<string> logger,
        CancellationToken ct)
    {
        var results = new List<TweakActionResult>();
        var byId = _tweaks.ToDictionary(t => t.Id, StringComparer.OrdinalIgnoreCase);

        var ctx = new TweakContext
        {
            Config = config,
            Snapshot = snapshot,
            DryRun = dryRun,
            ReopenHeavyAppsOnRestore = reopenHeavyApps,
            Log = logger
        };

        // Always restore in exact reverse order of application.
        for (int i = snapshot.AppliedTweakIds.Count - 1; i >= 0; i--)
        {
            var id = snapshot.AppliedTweakIds[i];
            if (!byId.TryGetValue(id, out var tweak)) continue;

            try
            {
                var res = await tweak.RestoreAsync(ctx, ct);
                results.Add(res);
                onTweakCompleted?.Invoke(res);
            }
            catch (Exception ex)
            {
                var warn = new TweakActionResult(tweak.Id, tweak.DisplayName, TweakStatus.Warning, $"Restore error: {ex.Message}");
                results.Add(warn);
                onTweakCompleted?.Invoke(warn);
                logger($"[Rollback] Error restoring {tweak.DisplayName}: {ex.Message}");
            }
        }

        return results;
    }
}
