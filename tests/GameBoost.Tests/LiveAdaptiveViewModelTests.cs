using GameBoost.Core.Models;
using GameBoost.Core.Services;
using GameBoost.UI.ViewModels;

namespace GameBoost.Tests;

public sealed class LiveAdaptiveViewModelTests : IDisposable
{
    private readonly string _tempDir;

    public LiveAdaptiveViewModelTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "GameBoostVmTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void ApplyRunningAppsDiff_RemovesClosedApps_UpdatesRamInPlace_AndPreservesManualUncheck()
    {
        var vm = CreateVm();

        vm.ApplyRunningAppsDiff([
            new RunningAppCandidate { ProcessName = "chrome", DisplayTitle = "chrome", RamMb = 1800, Category = AppCategory.Heavy, IsSelectedToClose = true },
            new RunningAppCandidate { ProcessName = "Code", DisplayTitle = "Code", RamMb = 900, Category = AppCategory.Heavy, IsSelectedToClose = true }
        ]);

        Assert.Equal(2, vm.RunningApps.Count);
        Assert.Equal(2700, vm.EstimatedRamToFreeMb);
        Assert.Contains("Est. +2.6 GB", vm.PrimaryButtonText);

        var chromeRow = vm.RunningApps.Single(a => a.ProcessName == "chrome");
        var codeRow = vm.RunningApps.Single(a => a.ProcessName == "Code");

        // User manually unchecks Code to keep it open
        codeRow.IsSelectedToClose = false;
        Assert.Equal(1800, vm.EstimatedRamToFreeMb);

        // Next 500ms tick: user closed Chrome externally, Code RAM grew to 1050 MB, Notion opened
        vm.ApplyRunningAppsDiff([
            new RunningAppCandidate { ProcessName = "Code", DisplayTitle = "Code", RamMb = 1050, Category = AppCategory.Heavy, IsSelectedToClose = true },
            new RunningAppCandidate { ProcessName = "Notion", DisplayTitle = "Notion", RamMb = 400, Category = AppCategory.Heavy, IsSelectedToClose = true }
        ]);

        // Chrome vanished automatically
        Assert.DoesNotContain(vm.RunningApps, a => a.ProcessName == "chrome");
        Assert.Equal(2, vm.RunningApps.Count);

        // Code row kept exact same object reference (no flicker) and stayed unchecked!
        var codeRowAfter = vm.RunningApps.Single(a => a.ProcessName == "Code");
        Assert.Same(codeRow, codeRowAfter);
        Assert.False(codeRowAfter.IsSelectedToClose);
        Assert.Equal(1050, codeRowAfter.RamMb);

        // Notion appeared and is counted in Est. RAM
        Assert.Equal(400, vm.EstimatedRamToFreeMb);
        Assert.Contains("Est. +400 MB", vm.PrimaryButtonText);
    }

    [Fact]
    public void ToggleProtectApp_UpdatesWhitelistConfig_AndRecalculatesEstimatedRam()
    {
        var configStore = new ConfigStore(_tempDir);
        var vm = CreateVm(configStore);

        vm.ApplyRunningAppsDiff([
            new RunningAppCandidate { ProcessName = "chrome", DisplayTitle = "chrome", RamMb = 1500, Category = AppCategory.Heavy, IsSelectedToClose = true }
        ]);

        var row = vm.RunningApps.Single();
        Assert.False(row.IsProtected);
        Assert.True(row.IsSelectedToClose);
        Assert.Equal(1500, vm.EstimatedRamToFreeMb);

        // Click inline Shield icon -> protects chrome immediately
        vm.ToggleProtectApp(row);

        Assert.True(row.IsProtected);
        Assert.False(row.IsSelectedToClose);
        Assert.Equal(0, vm.EstimatedRamToFreeMb);
        Assert.Contains("chrome", configStore.Load().ProtectedProcesses, StringComparer.OrdinalIgnoreCase);

        // Click inline Shield icon again -> unprotects chrome and restores heavy default selection
        vm.ToggleProtectApp(row);

        Assert.False(row.IsProtected);
        Assert.True(row.IsSelectedToClose);
        Assert.Equal(1500, vm.EstimatedRamToFreeMb);
    }

    private MainViewModel CreateVm(ConfigStore? configStore = null)
    {
        var snapStore = new SnapshotStore(_tempDir);
        var orchestrator = GameModeOrchestrator.CreateDefault(snapStore);
        return new MainViewModel(dryRun: true, configStore ?? new ConfigStore(_tempDir), snapStore, orchestrator);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
    }
}
