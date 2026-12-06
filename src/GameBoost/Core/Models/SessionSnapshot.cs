namespace GameBoost.Core.Models;

public sealed class SessionSnapshot
{
    public string SessionId { get; set; } = Guid.NewGuid().ToString("N");
    public DateTimeOffset StartedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public bool IsActive { get; set; }
    public bool IsDryRun { get; set; }

    public double RamAvailableBeforeMb { get; set; }
    public double RamAvailableAfterMb { get; set; }

    public string? PreviousPowerOverlayGuid { get; set; }
    public string? PreviousPowerPlanGuid { get; set; }

    public List<ClosedAppRecord> ClosedUtilities { get; set; } = [];
    public List<ClosedAppRecord> ClosedHeavyApps { get; set; } = [];
    public List<ServiceSnapshotRecord> StoppedServices { get; set; } = [];
    public List<WifiSnapshotRecord> WifiSnapshots { get; set; } = [];
    public FocusSnapshotRecord? FocusSnapshot { get; set; }

    /// <summary>
    /// Exact ordered list of tweak IDs that successfully applied, used for reverse-order rollback.
    /// </summary>
    public List<string> AppliedTweakIds { get; set; } = [];
}

public sealed class ClosedAppRecord
{
    public string ProcessName { get; set; } = string.Empty;
    public string? ExecutablePath { get; set; }
    public bool IsUtility { get; set; }
}

public sealed class ServiceSnapshotRecord
{
    public string ServiceName { get; set; } = string.Empty;
    public bool WasRunning { get; set; }
}

public sealed class WifiSnapshotRecord
{
    public Guid InterfaceGuid { get; set; }
    public string InterfaceDescription { get; set; } = string.Empty;
    public bool PreviousBackgroundScanEnabled { get; set; }
    public bool PreviousMediaStreamingMode { get; set; }
}

public sealed class FocusSnapshotRecord
{
    public bool HadToastEnabledValue { get; set; }
    public int? PreviousToastEnabled { get; set; }

    public bool HadMmcssGpuPriority { get; set; }
    public int? PreviousMmcssGpuPriority { get; set; }

    public bool HadMmcssPriority { get; set; }
    public int? PreviousMmcssPriority { get; set; }

    public bool HadMmcssSchedulingCategory { get; set; }
    public string? PreviousMmcssSchedulingCategory { get; set; }

    public bool HadAutoGameMode { get; set; }
    public int? PreviousAutoGameMode { get; set; }
}
