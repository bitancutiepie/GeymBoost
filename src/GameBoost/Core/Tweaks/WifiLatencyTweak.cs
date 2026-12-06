using GameBoost.Core.Interop;
using GameBoost.Core.Models;

namespace GameBoost.Core.Tweaks;

public sealed class WifiLatencyTweak : IGameTweak
{
    public string Id => "wifi-anti-spike";
    public string DisplayName => "Intel Wi-Fi 6 Anti-Ping-Spike";
    public string Description => "Disables periodic Wi-Fi background SSID scanning and enables low-latency streaming mode on your active adapter while gaming.";

    public bool IsEnabled(AppConfig config) => config.EnableWifiAntiSpike;

    public Task<TweakActionResult> ApplyAsync(TweakContext ctx, CancellationToken ct)
    {
        var interfaces = WlanNative.GetConnectedInterfaces();
        if (interfaces.Count == 0)
        {
            return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Skipped, "No active Wi-Fi connection detected (Ethernet or disconnected)."));
        }

        int applied = 0;
        var details = new List<string>();

        foreach (var iface in interfaces)
        {
            WlanNative.TryQueryInterfaceFlags(iface.InterfaceGuid, out bool prevBgScan, out bool prevStreaming);
            ctx.Snapshot.WifiSnapshots.Add(new WifiSnapshotRecord
            {
                InterfaceGuid = iface.InterfaceGuid,
                InterfaceDescription = iface.Description,
                PreviousBackgroundScanEnabled = prevBgScan,
                PreviousMediaStreamingMode = prevStreaming
            });

            if (ctx.DryRun)
            {
                applied++;
                details.Add($"[Dry-Run] Would disable background scan on {iface.Description}");
                ctx.Log($"[Dry-Run] Would optimize Wi-Fi interface: {iface.Description}");
                continue;
            }

            if (WlanNative.TrySetInterfaceFlags(iface.InterfaceGuid, backgroundScanEnabled: false, mediaStreamingMode: true, out uint err))
            {
                applied++;
                details.Add($"Optimized {iface.Description} (bg-scan OFF, streaming ON)");
                ctx.Log($"[Wi-Fi] Disabled background scanning on {iface.Description}");
            }
            else
            {
                details.Add($"Skipped {iface.Description} (Win32 {err})");
                ctx.Log($"[Wi-Fi] Could not set flags on {iface.Description} (code {err})");
            }
        }

        var status = applied > 0 ? TweakStatus.Active : TweakStatus.Warning;
        return Task.FromResult(new TweakActionResult(Id, DisplayName, status, $"Anti-spike active on {applied} Wi-Fi adapter(s).", details));
    }

    public Task<TweakActionResult> RestoreAsync(TweakContext ctx, CancellationToken ct)
    {
        if (ctx.Snapshot.WifiSnapshots.Count == 0)
        {
            return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Restored, "No Wi-Fi flags to restore."));
        }

        int restored = 0;
        var details = new List<string>();

        foreach (var snap in ctx.Snapshot.WifiSnapshots)
        {
            if (ctx.DryRun)
            {
                restored++;
                details.Add($"[Dry-Run] Would restore {snap.InterfaceDescription}");
                ctx.Log($"[Dry-Run] Would restore Wi-Fi interface: {snap.InterfaceDescription}");
                continue;
            }

            if (WlanNative.TrySetInterfaceFlags(snap.InterfaceGuid, snap.PreviousBackgroundScanEnabled, snap.PreviousMediaStreamingMode, out uint err))
            {
                restored++;
                details.Add($"Restored {snap.InterfaceDescription}");
                ctx.Log($"[Wi-Fi] Restored background scanning on {snap.InterfaceDescription}");
            }
            else
            {
                details.Add($"Failed to restore {snap.InterfaceDescription} (Win32 {err})");
            }
        }

        return Task.FromResult(new TweakActionResult(Id, DisplayName, TweakStatus.Restored, $"Restored {restored} Wi-Fi adapter(s).", details));
    }
}
