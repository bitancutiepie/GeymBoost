namespace GameBoost.Core.Models;

public sealed class HardwareProfile
{
    public string CpuName { get; set; } = "Unknown CPU";
    public string GpuName { get; set; } = "Unknown GPU";
    public bool IsIntegratedGpu { get; set; }
    public double TotalRamGb { get; set; }
    public int DisplayRefreshRateHz { get; set; } = 60;
    public bool IsLaptop { get; set; }
    public string Manufacturer { get; set; } = "Generic";
    public bool HasActiveWifi { get; set; }
    public string ActiveWifiName { get; set; } = string.Empty;
    public bool SupportsPowerOverlay { get; set; }
    public string? HighPerformancePlanGuid { get; set; }

    public string SummaryLine => $"{ShortCpu(CpuName)} · {ShortGpu(GpuName)} · {TotalRamGb:F0} GB · {DisplayRefreshRateHz} Hz";

    private static string ShortCpu(string cpu)
        => cpu.Replace("(R)", "").Replace("(TM)", "").Replace("CPU ", "").Split('@')[0].Trim();

    private static string ShortGpu(string gpu)
        => gpu.Replace("(R)", "").Replace("(TM)", "").Replace("Graphics", "").Trim();
}
