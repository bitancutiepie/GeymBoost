using GameBoost.Core.Models;
using GameBoost.Core.Services;

namespace GameBoost.Tests;

public sealed class SnapshotStoreTests : IDisposable
{
    private readonly string _tempDir;

    public SnapshotStoreTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "GameBoostSnap_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void SaveAtomic_AndLoadActive_PreservesFullSnapshot()
    {
        var store = new SnapshotStore(_tempDir);
        var wifiGuid = Guid.NewGuid();
        var original = new SessionSnapshot
        {
            IsActive = true,
            PreviousPowerOverlayGuid = "00000000-0000-0000-0000-000000000000",
            RamAvailableBeforeMb = 6200,
            RamAvailableAfterMb = 10400,
            AppliedTweakIds = ["power-overlay", "service-pauser", "wifi-anti-spike"],
            StoppedServices = [new ServiceSnapshotRecord { ServiceName = "WSearch", WasRunning = true }],
            ClosedUtilities = [new ClosedAppRecord { ProcessName = "OneDrive", ExecutablePath = @"C:\OneDrive.exe", IsUtility = true }],
            WifiSnapshots =
            [
                new WifiSnapshotRecord
                {
                    InterfaceGuid = wifiGuid,
                    InterfaceDescription = "Intel(R) Wi-Fi 6 AX201 160MHz",
                    PreviousBackgroundScanEnabled = true,
                    PreviousMediaStreamingMode = false
                }
            ]
        };

        store.SaveAtomic(original);
        var loaded = store.LoadActive();

        Assert.NotNull(loaded);
        Assert.Equal(original.SessionId, loaded!.SessionId);
        Assert.Equal("WSearch", loaded.StoppedServices.Single().ServiceName);
        Assert.Equal("OneDrive", loaded.ClosedUtilities.Single().ProcessName);
        Assert.Equal(wifiGuid, loaded.WifiSnapshots.Single().InterfaceGuid);
        Assert.True(loaded.WifiSnapshots.Single().PreviousBackgroundScanEnabled);

        store.Delete();
        Assert.Null(store.LoadActive());
    }

    [Fact]
    public void LoadActive_ReturnsNull_WhenSnapshotIsCorruptedOrInactive()
    {
        var store = new SnapshotStore(_tempDir);
        File.WriteAllText(store.SnapshotFilePath, "{ broken json");
        Assert.Null(store.LoadActive());

        store.SaveAtomic(new SessionSnapshot { IsActive = false });
        Assert.Null(store.LoadActive());
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
    }
}
