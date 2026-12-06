namespace GameBoost.Core.Models;

public sealed class HealthStatus
{
    public double TotalRamMb { get; set; }
    public double AvailableRamMb { get; set; }
    public double UsedRamPercent => TotalRamMb > 0 ? Math.Clamp((TotalRamMb - AvailableRamMb) / TotalRamMb * 100.0, 0, 100) : 0;

    public bool IsPluggedIn { get; set; } = true;
    public int BatteryPercent { get; set; } = 100;

    public int DisplayRefreshRateHz { get; set; } = 100;

    public string CurrentPowerOverlayGuid { get; set; } = string.Empty;
    public string CurrentPowerOverlayName { get; set; } = "Balanced";
}

public enum AppCategory
{
    Heavy,
    Utility,
    Other
}

public sealed class RunningAppCandidate
{
    public string ProcessName { get; set; } = string.Empty;
    public string DisplayTitle { get; set; } = string.Empty;
    public double RamMb { get; set; }
    public int ProcessCount { get; set; }
    public AppCategory Category { get; set; }
    public bool IsSelectedToClose { get; set; }
    public bool IsProtected { get; set; }
    public string? ExecutablePath { get; set; }
}
