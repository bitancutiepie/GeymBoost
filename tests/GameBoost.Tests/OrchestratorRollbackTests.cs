using GameBoost.Core.Models;
using GameBoost.Core.Services;
using GameBoost.Core.Tweaks;

namespace GameBoost.Tests;

public sealed class OrchestratorRollbackTests : IDisposable
{
    private readonly string _tempDir;

    public OrchestratorRollbackTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "GameBoostTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task Activate_And_Deactivate_AppliesForward_AndRestoresInReverseOrder()
    {
        var events = new List<string>();
        var t1 = new FakeTweak("t1", events);
        var t2 = new FakeTweak("t2", events);
        var t3 = new FakeTweak("t3", events);

        var store = new SnapshotStore(_tempDir);
        var recovery = new FakeRecoveryTaskManager();
        double ram = 6000;
        var orchestrator = new GameModeOrchestrator(
            [t1, t2, t3],
            store,
            recovery,
            availableRamMbProvider: () => { ram += 1024; return ram; },
            executablePath: @"C:\Fake\GameBoost.exe");

        var config = new AppConfig();
        var actReport = await orchestrator.ActivateAsync(config, [], dryRun: false);

        Assert.True(actReport.Success);
        Assert.Equal(["apply:t1", "apply:t2", "apply:t3"], events);
        Assert.True(recovery.IsRegistered);
        Assert.NotNull(store.LoadActive());
        Assert.Equal(1024, actReport.RamDeltaMb);

        events.Clear();
        var deactReport = await orchestrator.DeactivateAsync(config, actReport.Snapshot, reopenHeavyApps: false);

        Assert.True(deactReport.Success);
        Assert.Equal(["restore:t3", "restore:t2", "restore:t1"], events);
        Assert.False(recovery.IsRegistered);
        Assert.Null(store.LoadActive());
    }

    [Fact]
    public async Task Activate_WhenTweakFailsMidway_AutomaticallyRollsBackAppliedTweaks()
    {
        var events = new List<string>();
        var t1 = new FakeTweak("t1", events);
        var t2 = new FakeTweak("t2", events);
        var failing = new FakeTweak("t3", events, failOnApply: true);

        var store = new SnapshotStore(_tempDir);
        var recovery = new FakeRecoveryTaskManager();
        var orchestrator = new GameModeOrchestrator(
            [t1, t2, failing],
            store,
            recovery,
            availableRamMbProvider: () => 8000,
            executablePath: @"C:\Fake\GameBoost.exe");

        var report = await orchestrator.ActivateAsync(new AppConfig(), [], dryRun: false);

        Assert.False(report.Success);
        Assert.Equal(["apply:t1", "apply:t2", "apply:t3", "restore:t2", "restore:t1"], events);
        Assert.Null(store.LoadActive());
        Assert.False(recovery.IsRegistered);
    }

    [Fact]
    public async Task RecoverIfDirty_RestoresCrashSnapshot_AndCleansUpTask()
    {
        var events = new List<string>();
        var t1 = new FakeTweak("t1", events);
        var t2 = new FakeTweak("t2", events);

        var store = new SnapshotStore(_tempDir);
        var recovery = new FakeRecoveryTaskManager { IsRegistered = true };

        store.SaveAtomic(new SessionSnapshot
        {
            IsActive = true,
            IsDryRun = false,
            AppliedTweakIds = ["t1", "t2"]
        });

        var orchestrator = new GameModeOrchestrator([t1, t2], store, recovery, () => 8000, @"C:\Fake\GameBoost.exe");
        var recovered = await orchestrator.RecoverIfDirtyAsync(new AppConfig());

        Assert.NotNull(recovered);
        Assert.True(recovered!.Success);
        Assert.Equal(["restore:t2", "restore:t1"], events);
        Assert.Null(store.LoadActive());
        Assert.False(recovery.IsRegistered);
    }

    [Fact]
    public async Task DryRun_NeverRegistersWindowsScheduledTask()
    {
        var events = new List<string>();
        var store = new SnapshotStore(_tempDir);
        var recovery = new FakeRecoveryTaskManager();
        var orchestrator = new GameModeOrchestrator(
            [new FakeTweak("t1", events)],
            store,
            recovery,
            () => 8000,
            @"C:\Fake\GameBoost.exe");

        var report = await orchestrator.ActivateAsync(new AppConfig(), [], dryRun: true);
        Assert.True(report.Success);
        Assert.False(recovery.IsRegistered);
        Assert.Equal(0, recovery.RegisterCalls);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
    }

    private sealed class FakeTweak(string id, List<string> events, bool failOnApply = false) : IGameTweak
    {
        public string Id => id;
        public string DisplayName => id;
        public string Description => id;
        public bool IsEnabled(AppConfig config) => true;

        public Task<TweakActionResult> ApplyAsync(TweakContext ctx, CancellationToken ct)
        {
            events.Add($"apply:{id}");
            var status = failOnApply ? TweakStatus.Failed : TweakStatus.Active;
            return Task.FromResult(new TweakActionResult(id, id, status, failOnApply ? "Simulated failure" : "OK"));
        }

        public Task<TweakActionResult> RestoreAsync(TweakContext ctx, CancellationToken ct)
        {
            events.Add($"restore:{id}");
            return Task.FromResult(new TweakActionResult(id, id, TweakStatus.Restored, "Restored"));
        }
    }

    private sealed class FakeRecoveryTaskManager : IRecoveryTaskManager
    {
        public bool IsRegistered { get; set; }
        public int RegisterCalls { get; private set; }

        public bool RegisterCrashRecoveryTask(string executablePath)
        {
            RegisterCalls++;
            IsRegistered = true;
            return true;
        }

        public bool UnregisterCrashRecoveryTask()
        {
            IsRegistered = false;
            return true;
        }
    }
}
