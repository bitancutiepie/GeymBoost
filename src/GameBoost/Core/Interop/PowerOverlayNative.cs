using System.Runtime.InteropServices;

namespace GameBoost.Core.Interop;

public static class PowerOverlayNative
{
    public static readonly Guid BestPowerEfficiencyGuid = new("961cc777-2547-4f9d-8174-7d86181b8a7a");
    public static readonly Guid BalancedOverlayGuid = Guid.Empty;
    public static readonly Guid BestPerformanceGuid = new("ded574b5-45a0-4f42-8737-46345c09c238");

    [DllImport("powrprof.dll", EntryPoint = "PowerGetActualOverlayScheme", ExactSpelling = true)]
    private static extern uint PowerGetActualOverlayScheme(out Guid actualOverlayGuid);

    [DllImport("powrprof.dll", EntryPoint = "PowerSetActiveOverlayScheme", ExactSpelling = true)]
    private static extern uint PowerSetActiveOverlayScheme(ref Guid overlaySchemeGuid);

    public static bool TryGetActiveOverlay(out Guid overlayGuid)
    {
        try
        {
            return PowerGetActualOverlayScheme(out overlayGuid) == 0;
        }
        catch
        {
            overlayGuid = Guid.Empty;
            return false;
        }
    }

    public static bool TrySetActiveOverlay(Guid overlayGuid, out uint errorCode)
    {
        try
        {
            var g = overlayGuid;
            errorCode = PowerSetActiveOverlayScheme(ref g);
            return errorCode == 0;
        }
        catch
        {
            errorCode = 1;
            return false;
        }
    }

    public static string GetOverlayFriendlyName(Guid overlayGuid)
    {
        if (overlayGuid == BestPerformanceGuid) return "Best Performance";
        if (overlayGuid == BestPowerEfficiencyGuid) return "Best Power Efficiency";
        if (overlayGuid == BalancedOverlayGuid) return "Balanced";
        return $"Custom ({overlayGuid:D})";
    }
}
