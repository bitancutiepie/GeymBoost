namespace GameBoost.Core.Models;

public sealed class AppConfig
{
    public string? MachineSummary { get; set; }
    public string? HighPerformancePlanGuid { get; set; }

    public bool EnablePowerOverlay { get; set; } = true;
    public bool EnableAppCloser { get; set; } = true;
    public bool EnableServicePauser { get; set; } = true;
    public bool EnableMemoryPurge { get; set; } = true;
    public bool EnableWifiAntiSpike { get; set; } = true;
    public bool EnableFocusAndScheduling { get; set; } = true;
    public bool ReopenHeavyAppsOnRestore { get; set; } = false;

    public List<string> ProtectedProcesses { get; set; } =
    [
        "Discord",
        "DiscordPTB",
        "DiscordCanary",
        "Steam",
        "steamwebhelper",
        "RiotClientServices",
        "RiotClientUx",
        "RiotClientUxRender",
        "RiotClientCrashHandler",
        "EpicGamesLauncher",
        "Battle.net",
        "RobloxPlayerBeta",
        "RobloxPlayerLauncher",
        "VALORANT",
        "VALORANT-Win64-Shipping",
        "cs2",
        "LeagueClient",
        "LeagueClientUx",
        "League of Legends",
        "r5apex",
        "FortniteClient-Win64-Shipping",
        "vgc",
        "vgtray",
        "GameBoost"
    ];

    public List<string> HeavyAppsToClose { get; set; } =
    [
        "chrome",
        "msedge",
        "firefox",
        "brave",
        "opera",
        "Antigravity",
        "Code",
        "devenv",
        "Notion",
        "Obsidian",
        "Slack",
        "Teams",
        "ms-teams"
    ];

    public List<string> UtilityAppsToPauseAndRelaunch { get; set; } =
    [
        "OneDrive",
        "Microsoft.CmdPal.UI",
        "HwMdcCenter",
        "MBAMessageCenter",
        "MSPCManager"
    ];

    public List<string> TargetServices { get; set; } =
    [
        "WSearch",
        "SysMain",
        "wuauserv",
        "BITS",
        "DoSvc",
        "IntelTelemetryAgent",
        "IntelCollectorService",
        "MSPCManagerService",
        "HwDistributedMainService",
        "DPS",
        "PcaSvc",
        "Spooler",
        "DusmSvc"
    ];

    /// <summary>
    /// Anti-cheat, Windows security, networking, audio, and Huawei thermal services
    /// that GameBoost will NEVER stop regardless of user config.
    /// </summary>
    public static readonly IReadOnlySet<string> HardProtectedServices = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "vgc",
        "vgk",
        "BEService",
        "EasyAntiCheat",
        "EasyAntiCheat_EOS",
        "WinDefend",
        "MsMpEng",
        "SecurityHealthService",
        "mpssvc",
        "BFE",
        "HwPCCoreService",
        "HW_OSDServer",
        "HWVEAudioService",
        "MBAMainService",
        "IntelAudioService",
        "SenaryAudioApp.Svc",
        "ArmouryCrateService",
        "AsusOptimization",
        "LenovoVantageService",
        "ImControllerService",
        "NVDisplay.ContainerLocalSystem",
        "AMD External Events Utility",
        "AudioSrv",
        "AudioEndpointBuilder",
        "WlanSvc",
        "Dhcp",
        "Dnscache",
        "EventLog",
        "RpcSs",
        "DcomLaunch",
        "PlugPlay",
        "Power",
        "Schedule"
    };

    /// <summary>
    /// Critical Windows OS, anti-cheat, and shell processes that GameBoost will NEVER attempt to close.
    /// </summary>
    public static readonly IReadOnlySet<string> HardProtectedProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "System",
        "Idle",
        "Registry",
        "Memory Compression",
        "smss",
        "csrss",
        "wininit",
        "winlogon",
        "services",
        "lsass",
        "svchost",
        "fontdrvhost",
        "dwm",
        "explorer",
        "sihost",
        "taskhostw",
        "ctfmon",
        "conhost",
        "RuntimeBroker",
        "StartMenuExperienceHost",
        "ShellExperienceHost",
        "TextInputHost",
        "SearchHost",
        "MsMpEng",
        "NisSrv",
        "SecurityHealthService",
        "SecurityHealthSystray",
        "vgc",
        "vgtray",
        "BEService",
        "EasyAntiCheat",
        "EasyAntiCheat_EOS",
        "HwPCCoreService",
        "HW_OSDServer",
        "SenaryAudioApp.Svc",
        "GameBoost",
        "audiodg",
        "spoolsv",
        "WmiPrvSE",
        "dllhost"
    };

    public bool IsProcessHardProtected(string processName)
        => HardProtectedProcesses.Contains(processName);

    public bool IsProcessUserProtected(string processName)
        => HardProtectedProcesses.Contains(processName)
           || ProtectedProcesses.Contains(processName, StringComparer.OrdinalIgnoreCase);

    public bool IsServiceSafeToPause(string serviceName)
        => !HardProtectedServices.Contains(serviceName);
}
