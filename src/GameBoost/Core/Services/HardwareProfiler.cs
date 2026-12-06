using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using GameBoost.Core.Interop;
using GameBoost.Core.Models;
using Microsoft.Win32;

namespace GameBoost.Core.Services;

public static class HardwareProfiler
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DISPLAY_DEVICE
    {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceKey;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayDevicesW(string? lpDevice, uint iDevNum, ref DISPLAY_DEVICE lpDisplayDevice, uint dwFlags);

    public static HardwareProfile ScanCurrentMachine()
    {
        var (totalMb, _) = MemoryPurgeNative.GetMemoryMb();
        string cpu = ReadRegistryString(Registry.LocalMachine, @"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString") ?? "Windows PC Processor";
        string manufacturer = ReadRegistryString(Registry.LocalMachine, @"HARDWARE\DESCRIPTION\System\BIOS", "SystemManufacturer") ?? "Generic";
        string gpu = DetectPrimaryGpu();
        bool isIntegrated = IsIntegratedGpuName(gpu);
        bool isLaptop = SystemInformation.PowerStatus.BatteryChargeStatus != BatteryChargeStatus.NoSystemBattery;
        int hz = DisplayNative.GetPrimaryRefreshRateHz();

        var wifiIfaces = WlanNative.GetConnectedInterfaces();
        bool hasWifi = wifiIfaces.Count > 0;
        string wifiName = hasWifi ? wifiIfaces[0].Description : string.Empty;

        bool supportsOverlay = PowerOverlayNative.TryGetActiveOverlay(out _);
        string? highPerfGuid = FindBestPowerPlanGuid();

        return new HardwareProfile
        {
            CpuName = cpu.Trim(),
            GpuName = gpu.Trim(),
            IsIntegratedGpu = isIntegrated,
            TotalRamGb = Math.Round(totalMb / 1024.0, 1),
            DisplayRefreshRateHz = hz,
            IsLaptop = isLaptop,
            Manufacturer = NormalizeBrand(manufacturer),
            HasActiveWifi = hasWifi,
            ActiveWifiName = wifiName,
            SupportsPowerOverlay = supportsOverlay,
            HighPerformancePlanGuid = highPerfGuid
        };
    }

    public static AppConfig BuildAdaptedConfig(HardwareProfile profile)
    {
        var config = new AppConfig
        {
            MachineSummary = profile.SummaryLine,
            EnablePowerOverlay = profile.SupportsPowerOverlay || !string.IsNullOrWhiteSpace(profile.HighPerformancePlanGuid),
            HighPerformancePlanGuid = profile.HighPerformancePlanGuid,
            EnableWifiAntiSpike = profile.HasActiveWifi,
            EnableMemoryPurge = profile.IsIntegratedGpu || profile.TotalRamGb <= 16.5,
            EnableAppCloser = true,
            EnableServicePauser = true,
            EnableFocusAndScheduling = true
        };

        // Keep brand-specific bloat targets only when relevant, while protecting OEM thermal/fan services.
        if (!profile.Manufacturer.Equals("Huawei", StringComparison.OrdinalIgnoreCase))
        {
            config.UtilityAppsToPauseAndRelaunch.RemoveAll(u =>
                u.Equals("HwMdcCenter", StringComparison.OrdinalIgnoreCase)
                || u.Equals("MBAMessageCenter", StringComparison.OrdinalIgnoreCase));
            config.TargetServices.RemoveAll(s => s.Equals("HwDistributedMainService", StringComparison.OrdinalIgnoreCase));
        }

        if (!profile.CpuName.Contains("Intel", StringComparison.OrdinalIgnoreCase))
        {
            config.TargetServices.RemoveAll(s =>
                s.Equals("IntelTelemetryAgent", StringComparison.OrdinalIgnoreCase)
                || s.Equals("IntelCollectorService", StringComparison.OrdinalIgnoreCase));
        }

        return config;
    }

    public static bool IsIntegratedGpuName(string gpuName)
    {
        if (string.IsNullOrWhiteSpace(gpuName)) return false;
        bool hasDedicated = gpuName.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)
                            || gpuName.Contains("GeForce", StringComparison.OrdinalIgnoreCase)
                            || gpuName.Contains("Radeon RX", StringComparison.OrdinalIgnoreCase)
                            || gpuName.Contains("Arc", StringComparison.OrdinalIgnoreCase);
        if (hasDedicated) return false;

        return gpuName.Contains("Iris", StringComparison.OrdinalIgnoreCase)
               || gpuName.Contains("UHD", StringComparison.OrdinalIgnoreCase)
               || gpuName.Contains("HD Graphics", StringComparison.OrdinalIgnoreCase)
               || gpuName.Contains("Radeon(TM) Graphics", StringComparison.OrdinalIgnoreCase)
               || gpuName.Contains("Vega", StringComparison.OrdinalIgnoreCase);
    }

    public static string NormalizeBrand(string rawManufacturer)
    {
        if (string.IsNullOrWhiteSpace(rawManufacturer)) return "Generic";
        if (rawManufacturer.Contains("HUAWEI", StringComparison.OrdinalIgnoreCase)) return "Huawei";
        if (rawManufacturer.Contains("ASUS", StringComparison.OrdinalIgnoreCase) || rawManufacturer.Contains("ASUSTeK", StringComparison.OrdinalIgnoreCase)) return "ASUS";
        if (rawManufacturer.Contains("LENOVO", StringComparison.OrdinalIgnoreCase)) return "Lenovo";
        if (rawManufacturer.Contains("DELL", StringComparison.OrdinalIgnoreCase) || rawManufacturer.Contains("Alienware", StringComparison.OrdinalIgnoreCase)) return "Dell";
        if (rawManufacturer.Contains("HP", StringComparison.OrdinalIgnoreCase) || rawManufacturer.Contains("Hewlett", StringComparison.OrdinalIgnoreCase)) return "HP";
        if (rawManufacturer.Contains("MSI", StringComparison.OrdinalIgnoreCase) || rawManufacturer.Contains("Micro-Star", StringComparison.OrdinalIgnoreCase)) return "MSI";
        if (rawManufacturer.Contains("ACER", StringComparison.OrdinalIgnoreCase)) return "Acer";
        return rawManufacturer.Trim();
    }

    private static string DetectPrimaryGpu()
    {
        var gpus = new List<string>();
        var dd = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };

        for (uint i = 0; EnumDisplayDevicesW(null, i, ref dd, 0); i++)
        {
            if (!string.IsNullOrWhiteSpace(dd.DeviceString)
                && !dd.DeviceString.Contains("Basic Display", StringComparison.OrdinalIgnoreCase)
                && !gpus.Contains(dd.DeviceString, StringComparer.OrdinalIgnoreCase))
            {
                gpus.Add(dd.DeviceString);
            }
            dd.cb = Marshal.SizeOf<DISPLAY_DEVICE>();
        }

        // Prefer dedicated GPU if multiple adapters exist
        return gpus.FirstOrDefault(g => !IsIntegratedGpuName(g))
               ?? gpus.FirstOrDefault()
               ?? "Standard Display Adapter";
    }

    private static string? FindBestPowerPlanGuid()
    {
        try
        {
            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = "powercfg.exe",
                Arguments = "/list",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true
            });
            if (proc is null) return null;

            string output = proc.StandardOutput.ReadToEnd();
            proc.WaitForExit(3000);

            // Prefer Ultimate Performance, then High Performance
            var ultimate = Regex.Match(output, @"([0-9a-fA-F\-]{36})\s+\(Ultimate Performance\)");
            if (ultimate.Success) return ultimate.Groups[1].Value;

            var high = Regex.Match(output, @"([0-9a-fA-F\-]{36})\s+\(High performance\)", RegexOptions.IgnoreCase);
            if (high.Success) return high.Groups[1].Value;
        }
        catch
        {
            // Non-fatal fallback.
        }
        return null;
    }

    private static string? ReadRegistryString(RegistryKey root, string path, string name)
    {
        try
        {
            using var key = root.OpenSubKey(path, writable: false);
            return key?.GetValue(name) as string;
        }
        catch
        {
            return null;
        }
    }
}
