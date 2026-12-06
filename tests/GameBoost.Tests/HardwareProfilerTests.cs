using GameBoost.Core.Models;
using GameBoost.Core.Services;

namespace GameBoost.Tests;

public sealed class HardwareProfilerTests
{
    [Fact]
    public void BuildAdaptedConfig_DesktopWithDedicatedGpuAndEthernet_AdaptsCorrectly()
    {
        var desktop = new HardwareProfile
        {
            CpuName = "AMD Ryzen 7 7800X3D",
            GpuName = "NVIDIA GeForce RTX 4070",
            IsIntegratedGpu = false,
            TotalRamGb = 32,
            DisplayRefreshRateHz = 165,
            IsLaptop = false,
            Manufacturer = "ASUS",
            HasActiveWifi = false,
            SupportsPowerOverlay = false,
            HighPerformancePlanGuid = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c"
        };

        var cfg = HardwareProfiler.BuildAdaptedConfig(desktop);

        Assert.True(cfg.EnablePowerOverlay);
        Assert.Equal("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", cfg.HighPerformancePlanGuid);
        Assert.False(cfg.EnableWifiAntiSpike);
        Assert.False(cfg.EnableMemoryPurge);
        Assert.DoesNotContain("HwMdcCenter", cfg.UtilityAppsToPauseAndRelaunch, StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain("IntelTelemetryAgent", cfg.TargetServices, StringComparer.OrdinalIgnoreCase);
        Assert.False(cfg.IsServiceSafeToPause("ArmouryCrateService"));
        Assert.False(cfg.IsServiceSafeToPause("NVDisplay.ContainerLocalSystem"));
    }

    [Fact]
    public void BuildAdaptedConfig_HuaweiIntelLaptopWithWifi_EnablesWifiAndMemoryPurge()
    {
        var laptop = new HardwareProfile
        {
            CpuName = "11th Gen Intel(R) Core(TM) i5-1155G7 @ 2.50GHz",
            GpuName = "Intel(R) Iris(R) Xe Graphics",
            IsIntegratedGpu = true,
            TotalRamGb = 15.8,
            DisplayRefreshRateHz = 100,
            IsLaptop = true,
            Manufacturer = "Huawei",
            HasActiveWifi = true,
            ActiveWifiName = "Intel(R) Wi-Fi 6 AX201 160MHz",
            SupportsPowerOverlay = true,
            HighPerformancePlanGuid = null
        };

        var cfg = HardwareProfiler.BuildAdaptedConfig(laptop);

        Assert.True(cfg.EnablePowerOverlay);
        Assert.Null(cfg.HighPerformancePlanGuid);
        Assert.True(cfg.EnableWifiAntiSpike);
        Assert.True(cfg.EnableMemoryPurge);
        Assert.Contains("HwMdcCenter", cfg.UtilityAppsToPauseAndRelaunch, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("IntelTelemetryAgent", cfg.TargetServices, StringComparer.OrdinalIgnoreCase);
        Assert.False(cfg.IsServiceSafeToPause("HwPCCoreService"));
    }
}
