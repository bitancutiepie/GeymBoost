using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using GameBoost.Core.Interop;
using GameBoost.Core.Models;
using GameBoost.Core.Services;
using GameBoost.Core.Tweaks;
using MediaColor = System.Windows.Media.Color;
using MediaBrush = System.Windows.Media.Brush;

namespace GameBoost.UI.ViewModels;

public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }

    protected void Raise([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class TweakItemViewModel : ObservableObject
{
    private bool _isEnabled;
    private TweakStatus _status = TweakStatus.Idle;
    private string _summary;

    public string Id { get; }
    public string DisplayName { get; }
    public string ShortName { get; }
    public string Description { get; }

    public TweakItemViewModel(IGameTweak tweak, bool isEnabled)
    {
        Id = tweak.Id;
        DisplayName = tweak.DisplayName;
        ShortName = tweak.Id switch
        {
            "power-overlay" => "Best Performance Power",
            "app-closer" => "Close Selected Apps",
            "service-pauser" => "Pause Bloat Services",
            "memory-purge" => "Purge Standby RAM",
            "wifi-anti-spike" => "Wi-Fi 6 Anti-Spike",
            "focus-scheduling" => "DND & Game Priority",
            _ => tweak.DisplayName
        };
        Description = tweak.Description;
        _isEnabled = isEnabled;
        _summary = tweak.Description;
    }

    public bool IsEnabled
    {
        get => _isEnabled;
        set => SetProperty(ref _isEnabled, value);
    }

    public TweakStatus Status
    {
        get => _status;
        set
        {
            if (SetProperty(ref _status, value))
            {
                Raise(nameof(StatusLabel));
                Raise(nameof(StatusBrush));
                Raise(nameof(TooltipText));
            }
        }
    }

    public string Summary
    {
        get => _summary;
        set
        {
            if (SetProperty(ref _summary, value))
            {
                Raise(nameof(TooltipText));
            }
        }
    }

    public string TooltipText => $"{DisplayName}\n{Description}\n\nStatus: {Summary}";

    public string StatusLabel => Status switch
    {
        TweakStatus.Active => "ON",
        TweakStatus.Applying => "...",
        TweakStatus.Restoring => "...",
        TweakStatus.Restored => "OK",
        TweakStatus.Skipped => "SKIP",
        TweakStatus.Warning => "WARN",
        TweakStatus.Failed => "ERR",
        _ => "READY"
    };

    public MediaBrush StatusBrush => Status switch
    {
        TweakStatus.Active => new SolidColorBrush(MediaColor.FromRgb(194, 48, 107)),
        TweakStatus.Restored => new SolidColorBrush(MediaColor.FromRgb(194, 48, 107)),
        TweakStatus.Warning => new SolidColorBrush(MediaColor.FromRgb(217, 119, 6)),
        TweakStatus.Failed => new SolidColorBrush(MediaColor.FromRgb(185, 28, 28)),
        TweakStatus.Applying or TweakStatus.Restoring => new SolidColorBrush(MediaColor.FromRgb(255, 143, 186)),
        _ => new SolidColorBrush(MediaColor.FromRgb(194, 48, 107))
    };
}

public sealed class RunningAppItemViewModel : ObservableObject
{
    private bool _isSelectedToClose;
    private bool _isProtected;
    private bool _isClosingNow;
    private double _ramMb;
    private string _displayTitle;
    private AppCategory _category;

    public RunningAppCandidate Model { get; }

    public RunningAppItemViewModel(RunningAppCandidate model)
    {
        Model = model;
        _isSelectedToClose = model.IsSelectedToClose;
        _isProtected = model.IsProtected;
        _ramMb = model.RamMb;
        _displayTitle = model.DisplayTitle;
        _category = model.Category;
    }

    public string ProcessName => Model.ProcessName;

    public string DisplayTitle
    {
        get => _displayTitle;
        private set => SetProperty(ref _displayTitle, value);
    }

    public double RamMb
    {
        get => _ramMb;
        private set
        {
            if (SetProperty(ref _ramMb, value))
            {
                Model.RamMb = value;
                Raise(nameof(RamDisplay));
            }
        }
    }

    public string RamDisplay => RamMb >= 1024 ? $"{RamMb / 1024.0:F1} GB" : $"{RamMb:F0} MB";

    public bool IsProtected
    {
        get => _isProtected;
        set
        {
            if (SetProperty(ref _isProtected, value))
            {
                Model.IsProtected = value;
                Raise(nameof(CanToggleSelection));
                Raise(nameof(CanCloseNow));
                Raise(nameof(CategoryBadge));
                Raise(nameof(ShieldBrush));
                Raise(nameof(ShieldTooltip));
                if (value && IsSelectedToClose)
                {
                    IsSelectedToClose = false;
                }
            }
        }
    }

    public bool IsClosingNow
    {
        get => _isClosingNow;
        set
        {
            if (SetProperty(ref _isClosingNow, value))
            {
                Raise(nameof(CanCloseNow));
            }
        }
    }

    public bool CanToggleSelection => !IsProtected;
    public bool CanCloseNow => !IsProtected && !IsClosingNow;

    public string CategoryBadge => IsProtected
        ? "SAFE"
        : _category switch
        {
            AppCategory.Utility => "UTIL",
            AppCategory.Heavy => "HEAVY",
            _ => "APP"
        };

    public MediaBrush ShieldBrush => IsProtected
        ? new SolidColorBrush(MediaColor.FromRgb(194, 48, 107))
        : new SolidColorBrush(MediaColor.FromRgb(168, 82, 122));

    public string ShieldTooltip => IsProtected
        ? "Protected (never closed) — click to unprotect"
        : "Click to protect / whitelist this app";

    public bool IsSelectedToClose
    {
        get => _isSelectedToClose;
        set
        {
            if (IsProtected && value) return;
            if (SetProperty(ref _isSelectedToClose, value))
            {
                Model.IsSelectedToClose = value;
            }
        }
    }

    public void UpdateFromScan(RunningAppCandidate fresh)
    {
        Model.ExecutablePath ??= fresh.ExecutablePath;
        Model.ProcessCount = fresh.ProcessCount;
        Model.DisplayTitle = fresh.DisplayTitle;
        Model.Category = fresh.Category;

        DisplayTitle = fresh.DisplayTitle;
        RamMb = fresh.RamMb;

        if (_category != fresh.Category)
        {
            _category = fresh.Category;
            Raise(nameof(CategoryBadge));
        }

        if (IsProtected != fresh.IsProtected)
        {
            IsProtected = fresh.IsProtected;
        }
    }
}

public sealed class MainViewModel : ObservableObject
{
    private readonly ConfigStore _configStore;
    private readonly SnapshotStore _snapshotStore;
    private readonly GameModeOrchestrator _orchestrator;

    // Tracks explicit user checkbox overrides for the current session so 500ms live sync never clobbers them.
    private readonly Dictionary<string, bool> _userSelectionOverrides = new(StringComparer.OrdinalIgnoreCase);
    // In Dry-Run mode, remembers apps closed via the inline "x" button so they stay visually hidden cleanly.
    private readonly HashSet<string> _dryRunDismissedApps = new(StringComparer.OrdinalIgnoreCase);

    private int _syncInProgress;
    private AppConfig _config;
    private SessionSnapshot? _activeSnapshot;
    private bool _isActive;
    private bool _isBusy;
    private bool _isPurgingRam;
    private bool _showLogs;
    private string _ramSummaryText = "RAM ...";
    private string _ramDeltaText = string.Empty;
    private string _powerStatusText = "AC";
    private bool _isPowerWarning;
    private string _refreshRateText = "100 Hz";
    private bool _isRefreshWarning;
    private string _powerOverlayText = "Balanced";
    private string _sessionElapsedText = string.Empty;
    private string _bannerMessage = "Live monitor active. Uncheck apps to keep, or click × to close one immediately.";

    public bool IsDryRun { get; }
    public AppConfig Config => _config;
    public ObservableCollection<TweakItemViewModel> Tweaks { get; } = [];
    public ObservableCollection<RunningAppItemViewModel> RunningApps { get; } = [];
    public ObservableCollection<string> SessionLogs { get; } = [];

    public event Action<bool>? ActiveStateChanged;

    public MainViewModel(bool dryRun, ConfigStore? configStore = null, SnapshotStore? snapshotStore = null, GameModeOrchestrator? orchestrator = null)
    {
        IsDryRun = dryRun;
        _configStore = configStore ?? new ConfigStore();
        _snapshotStore = snapshotStore ?? new SnapshotStore();
        _orchestrator = orchestrator ?? GameModeOrchestrator.CreateDefault(_snapshotStore);
        _config = _configStore.Load();

        foreach (var tweak in _orchestrator.Tweaks)
        {
            var vm = new TweakItemViewModel(tweak, tweak.IsEnabled(_config));
            vm.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(TweakItemViewModel.IsEnabled))
                {
                    SyncConfigFromToggles();
                    RaiseEstimatedRamChanged();
                }
            };
            Tweaks.Add(vm);
        }
    }

    public bool IsActive
    {
        get => _isActive;
        private set
        {
            if (SetProperty(ref _isActive, value))
            {
                Raise(nameof(CanEditSettings));
                Raise(nameof(PrimaryButtonText));
                Raise(nameof(StatusBadgeText));
                Raise(nameof(PrimaryButtonBrush));
                Raise(nameof(PrimaryButtonTextBrush));
                Raise(nameof(StatusBadgeBrush));
                Raise(nameof(StatusBadgeTextBrush));
                Raise(nameof(RunningAppsHeader));
                ActiveStateChanged?.Invoke(value);
            }
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                Raise(nameof(CanEditSettings));
                Raise(nameof(CanToggleMaster));
                Raise(nameof(CanPurgeRam));
                Raise(nameof(PrimaryButtonText));
            }
        }
    }

    public bool IsPurgingRam
    {
        get => _isPurgingRam;
        private set
        {
            if (SetProperty(ref _isPurgingRam, value))
            {
                Raise(nameof(CanPurgeRam));
            }
        }
    }

    public bool CanEditSettings => !IsActive && !IsBusy;
    public bool CanToggleMaster => !IsBusy;
    public bool CanPurgeRam => !IsBusy && !IsPurgingRam;

    public bool ReopenHeavyAppsOnRestore
    {
        get => _config.ReopenHeavyAppsOnRestore;
        set
        {
            if (_config.ReopenHeavyAppsOnRestore != value)
            {
                _config.ReopenHeavyAppsOnRestore = value;
                _configStore.Save(_config);
                Raise();
            }
        }
    }

    public bool ShowLogs
    {
        get => _showLogs;
        set => SetProperty(ref _showLogs, value);
    }

    public double EstimatedRamToFreeMb => _config.EnableAppCloser
        ? RunningApps.Where(a => a.IsSelectedToClose && !a.IsProtected).Sum(a => a.RamMb)
        : 0;

    public string RunningAppsHeader => IsActive
        ? $"LIVE APPS ({RunningApps.Count}) · CLOSE STRAY APPS ANYTIME"
        : $"RUNNING APPS ({RunningApps.Count}) · {RunningApps.Count(a => a.IsSelectedToClose)} SELECTED";

    public string PrimaryButtonText
    {
        get
        {
            if (IsBusy) return IsActive ? "Restoring PC..." : "Optimizing PC...";
            if (IsActive) return "Turn Game Mode OFF & Restore";

            double estMb = EstimatedRamToFreeMb;
            if (estMb >= 1024) return $"Turn Game Mode ON  ·  Est. +{estMb / 1024.0:F1} GB";
            if (estMb >= 50) return $"Turn Game Mode ON  ·  Est. +{estMb:F0} MB";
            return "Turn Game Mode ON";
        }
    }

    public string StatusBadgeText => IsActive
        ? (IsDryRun ? "ACTIVE · DRY-RUN" : "GAME MODE ON")
        : (IsDryRun ? "DRY-RUN" : "READY");

    public MediaBrush PrimaryButtonBrush => IsActive
        ? new SolidColorBrush(MediaColor.FromRgb(194, 48, 107))
        : new SolidColorBrush(MediaColor.FromRgb(255, 143, 186));

    public MediaBrush PrimaryButtonTextBrush => IsActive
        ? new SolidColorBrush(MediaColor.FromRgb(255, 255, 255))
        : new SolidColorBrush(MediaColor.FromRgb(74, 13, 43));

    public MediaBrush StatusBadgeBrush => IsActive
        ? new SolidColorBrush(MediaColor.FromRgb(194, 48, 107))
        : new SolidColorBrush(MediaColor.FromRgb(255, 168, 203));

    public MediaBrush StatusBadgeTextBrush => IsActive
        ? new SolidColorBrush(MediaColor.FromRgb(255, 255, 255))
        : new SolidColorBrush(MediaColor.FromRgb(74, 13, 43));

    public string RamSummaryText { get => _ramSummaryText; private set => SetProperty(ref _ramSummaryText, value); }
    public string RamDeltaText { get => _ramDeltaText; private set => SetProperty(ref _ramDeltaText, value); }
    public string PowerStatusText { get => _powerStatusText; private set => SetProperty(ref _powerStatusText, value); }
    public bool IsPowerWarning { get => _isPowerWarning; private set => SetProperty(ref _isPowerWarning, value); }
    public string RefreshRateText { get => _refreshRateText; private set => SetProperty(ref _refreshRateText, value); }
    public bool IsRefreshWarning { get => _isRefreshWarning; private set => SetProperty(ref _isRefreshWarning, value); }
    public string PowerOverlayText { get => _powerOverlayText; private set => SetProperty(ref _powerOverlayText, value); }
    public string SessionElapsedText { get => _sessionElapsedText; private set => SetProperty(ref _sessionElapsedText, value); }
    public string BannerMessage { get => _bannerMessage; private set => SetProperty(ref _bannerMessage, value); }

    public async Task InitializeAsync()
    {
        await SyncHealthAndAppsAsync();

        var existing = _snapshotStore.LoadActive();
        if (existing is not null)
        {
            _activeSnapshot = existing;
            IsActive = true;
            foreach (var item in Tweaks)
            {
                if (existing.AppliedTweakIds.Contains(item.Id, StringComparer.OrdinalIgnoreCase))
                {
                    item.Status = TweakStatus.Active;
                }
            }
            AppendLog($"Resumed active session {existing.SessionId} (started {existing.StartedAtUtc.ToLocalTime():HH:mm:ss}).");
            BannerMessage = "Game Mode ACTIVE from earlier session. Click Turn OFF & Restore when finished.";
        }
    }

    /// <summary>
    /// Fast, non-blocking 500ms background poll + in-place UI diff (zero flicker, preserves scroll & user checkboxes).
    /// </summary>
    public async Task SyncHealthAndAppsAsync()
    {
        if (Interlocked.Exchange(ref _syncInProgress, 1) == 1) return;

        try
        {
            var configSnapshot = _config;
            var (health, scanned) = await Task.Run(() =>
            {
                var h = SystemHealthProbe.CaptureHealth();
                var apps = SystemHealthProbe.ScanRunningAppCandidates(configSnapshot);
                return (h, apps);
            });

            ApplyHealth(health);
            ApplyRunningAppsDiff(scanned);
            UpdateSessionTimer();
        }
        finally
        {
            Interlocked.Exchange(ref _syncInProgress, 0);
        }
    }

    public void ApplyHealth(HealthStatus health)
    {
        RamSummaryText = $"{health.AvailableRamMb / 1024.0:F1} / {health.TotalRamMb / 1024.0:F0} GB free";
        PowerStatusText = health.IsPluggedIn
            ? $"AC {health.BatteryPercent}%"
            : $"Battery {health.BatteryPercent}%!";
        IsPowerWarning = !health.IsPluggedIn;

        RefreshRateText = health.DisplayRefreshRateHz >= 100
            ? $"{health.DisplayRefreshRateHz} Hz"
            : $"{health.DisplayRefreshRateHz} Hz!";
        IsRefreshWarning = health.DisplayRefreshRateHz < 95;

        PowerOverlayText = health.CurrentPowerOverlayName;
    }

    public void ApplyRunningAppsDiff(IReadOnlyList<RunningAppCandidate> scanned)
    {
        var filtered = IsDryRun
            ? scanned.Where(s => !_dryRunDismissedApps.Contains(s.ProcessName)).ToList()
            : scanned.ToList();

        var freshByName = filtered.ToDictionary(s => s.ProcessName, StringComparer.OrdinalIgnoreCase);

        // 1. Remove apps that exited (closed by user or by GameBoost)
        for (int i = RunningApps.Count - 1; i >= 0; i--)
        {
            var existing = RunningApps[i];
            if (!freshByName.ContainsKey(existing.ProcessName))
            {
                RunningApps.RemoveAt(i);
            }
        }

        // 2. Update existing rows in place
        var existingByName = RunningApps.ToDictionary(a => a.ProcessName, StringComparer.OrdinalIgnoreCase);
        foreach (var fresh in filtered)
        {
            if (existingByName.TryGetValue(fresh.ProcessName, out var row))
            {
                row.UpdateFromScan(fresh);
                if (!row.IsProtected && _userSelectionOverrides.TryGetValue(fresh.ProcessName, out bool overrideVal))
                {
                    row.IsSelectedToClose = overrideVal;
                }
            }
            else
            {
                // 3. Insert newly launched app cleanly
                if (!fresh.IsProtected && _userSelectionOverrides.TryGetValue(fresh.ProcessName, out bool overrideVal))
                {
                    fresh.IsSelectedToClose = overrideVal;
                }

                var newVm = CreateRunningAppVm(fresh);
                int insertAt = FindInsertIndex(newVm);
                RunningApps.Insert(insertAt, newVm);
            }
        }

        RaiseEstimatedRamChanged();
    }

    private RunningAppItemViewModel CreateRunningAppVm(RunningAppCandidate model)
    {
        var vm = new RunningAppItemViewModel(model);
        vm.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(RunningAppItemViewModel.IsSelectedToClose))
            {
                if (!vm.IsProtected)
                {
                    _userSelectionOverrides[vm.ProcessName] = vm.IsSelectedToClose;
                }
                RaiseEstimatedRamChanged();
            }
        };
        return vm;
    }

    private int FindInsertIndex(RunningAppItemViewModel item)
    {
        for (int i = 0; i < RunningApps.Count; i++)
        {
            var cur = RunningApps[i];
            if (item.IsSelectedToClose && !cur.IsSelectedToClose) return i;
            if (item.IsSelectedToClose == cur.IsSelectedToClose)
            {
                if (!item.IsProtected && cur.IsProtected) return i;
                if (item.IsProtected == cur.IsProtected && item.RamMb > cur.RamMb) return i;
            }
        }
        return RunningApps.Count;
    }

    public async Task CloseAppNowAsync(RunningAppItemViewModel item)
    {
        if (item.IsProtected || item.IsClosingNow) return;
        item.IsClosingNow = true;

        try
        {
            var outcome = await Task.Run(() => AppCloserTweak.CloseSingleAppAsync(
                item.Model,
                _config,
                _activeSnapshot,
                IsDryRun,
                msg => Dispatch(() => AppendLog(msg)),
                CancellationToken.None));

            if (outcome.Closed)
            {
                if (IsDryRun)
                {
                    _dryRunDismissedApps.Add(item.ProcessName);
                }

                RunningApps.Remove(item);
                if (_activeSnapshot is not null)
                {
                    _snapshotStore.SaveAtomic(_activeSnapshot);
                }
                BannerMessage = outcome.Message;
                RaiseEstimatedRamChanged();
            }
            else
            {
                BannerMessage = outcome.Message;
            }
        }
        finally
        {
            item.IsClosingNow = false;
        }

        await SyncHealthAndAppsAsync();
    }

    public void ToggleProtectApp(RunningAppItemViewModel item)
    {
        if (_config.IsProcessHardProtected(item.ProcessName)) return;

        bool currentlyProtected = _config.ProtectedProcesses.Contains(item.ProcessName, StringComparer.OrdinalIgnoreCase);
        if (currentlyProtected)
        {
            _config.ProtectedProcesses.RemoveAll(p => p.Equals(item.ProcessName, StringComparison.OrdinalIgnoreCase));
            item.IsProtected = false;
            bool shouldSelect = _config.HeavyAppsToClose.Contains(item.ProcessName, StringComparer.OrdinalIgnoreCase)
                                || _config.UtilityAppsToPauseAndRelaunch.Contains(item.ProcessName, StringComparer.OrdinalIgnoreCase);
            item.IsSelectedToClose = shouldSelect;
            _userSelectionOverrides[item.ProcessName] = shouldSelect;
            BannerMessage = $"Removed {item.ProcessName} from Protected Whitelist.";
            AppendLog($"[Whitelist] Unprotected {item.ProcessName}");
        }
        else
        {
            _config.ProtectedProcesses.Add(item.ProcessName);
            item.IsProtected = true;
            _userSelectionOverrides.Remove(item.ProcessName);
            BannerMessage = $"Protected {item.ProcessName} — GameBoost will never close it.";
            AppendLog($"[Whitelist] Protected {item.ProcessName}");
        }

        _configStore.Save(_config);
        RaiseEstimatedRamChanged();
    }

    public async Task RePurgeRamNowAsync()
    {
        if (!CanPurgeRam) return;
        IsPurgingRam = true;

        try
        {
            var (_, beforeMb) = MemoryPurgeNative.GetMemoryMb();
            if (IsDryRun)
            {
                AppendLog($"[Dry-Run] Simulated Standby RAM purge (available: {beforeMb / 1024.0:F2} GB).");
                BannerMessage = "[Dry-Run] Standby RAM purge simulated.";
                return;
            }

            var (ok, ntStatus, afterMb) = await Task.Run(() =>
            {
                bool success = MemoryPurgeNative.TryPurgeStandbyList(out int status);
                var (_, after) = MemoryPurgeNative.GetMemoryMb();
                return (success, status, after);
            });

            if (ok)
            {
                double deltaMb = Math.Max(0, afterMb - beforeMb);
                var msg = deltaMb >= 5
                    ? $"Standby RAM purged (+{deltaMb:F0} MB freed)."
                    : "Standby RAM purged (already clean).";
                BannerMessage = msg;
                AppendLog($"[Memory] {msg}");
            }
            else
            {
                BannerMessage = $"Standby RAM purge skipped (NTSTATUS 0x{ntStatus:X8}).";
                AppendLog($"[Memory] {BannerMessage}");
            }
        }
        finally
        {
            IsPurgingRam = false;
        }

        await SyncHealthAndAppsAsync();
    }

    public void UpdateSessionTimer()
    {
        if (IsActive && _activeSnapshot is not null)
        {
            var elapsed = DateTimeOffset.UtcNow - _activeSnapshot.StartedAtUtc;
            SessionElapsedText = elapsed.TotalHours >= 1
                ? $"{(int)elapsed.TotalHours:D2}:{elapsed.Minutes:D2}:{elapsed.Seconds:D2}"
                : $"{elapsed.Minutes:D2}:{elapsed.Seconds:D2}";
        }
        else
        {
            SessionElapsedText = string.Empty;
        }
    }

    public async Task ToggleGameModeAsync()
    {
        if (IsBusy) return;
        IsBusy = true;

        try
        {
            if (!IsActive)
            {
                await ActivateInternalAsync();
            }
            else
            {
                await DeactivateInternalAsync();
            }
        }
        finally
        {
            IsBusy = false;
            await SyncHealthAndAppsAsync();
            UpdateSessionTimer();
        }
    }

    private async Task ActivateInternalAsync()
    {
        SyncConfigFromToggles();
        RamDeltaText = string.Empty;
        AppendLog(IsDryRun ? "--- Starting DRY-RUN Game Mode ---" : "--- Starting Game Mode ---");

        foreach (var item in Tweaks)
        {
            item.Status = item.IsEnabled ? TweakStatus.Applying : TweakStatus.Skipped;
        }

        var selectedApps = RunningApps.Select(a => a.Model).Where(m => m.IsSelectedToClose).ToList();

        var report = await Task.Run(() => _orchestrator.ActivateAsync(
            _config,
            selectedApps,
            IsDryRun,
            onTweakCompleted: res => Dispatch(() => UpdateTweakResult(res)),
            log: msg => Dispatch(() => AppendLog(msg))));

        if (report.Success)
        {
            _activeSnapshot = report.Snapshot;
            if (IsDryRun)
            {
                foreach (var closed in selectedApps)
                {
                    _dryRunDismissedApps.Add(closed.ProcessName);
                }
            }
            IsActive = true;
            double freedMb = Math.Max(0, report.RamDeltaMb);
            RamDeltaText = freedMb >= 10
                ? $"+{freedMb / 1024.0:F2} GB freed"
                : "Optimized";
            BannerMessage = IsDryRun
                ? "Dry-Run ACTIVE. No live Windows state changed."
                : "Game Mode ACTIVE! Minimize to tray (~10–15 MB, 0% CPU) and launch your game.";
        }
        else
        {
            _activeSnapshot = null;
            IsActive = false;
            BannerMessage = $"Activation failed & rolled back: {report.ErrorMessage}";
        }
    }

    private async Task DeactivateInternalAsync()
    {
        if (_activeSnapshot is null)
        {
            IsActive = false;
            return;
        }

        AppendLog("--- Turning Game Mode OFF & Restoring PC ---");
        foreach (var item in Tweaks)
        {
            if (_activeSnapshot.AppliedTweakIds.Contains(item.Id, StringComparer.OrdinalIgnoreCase))
            {
                item.Status = TweakStatus.Restoring;
            }
        }

        var snap = _activeSnapshot;
        var report = await Task.Run(() => _orchestrator.DeactivateAsync(
            _config,
            snap,
            ReopenHeavyAppsOnRestore,
            onTweakCompleted: res => Dispatch(() => UpdateTweakResult(res)),
            log: msg => Dispatch(() => AppendLog(msg))));

        _activeSnapshot = null;
        _dryRunDismissedApps.Clear();
        IsActive = false;
        RamDeltaText = string.Empty;
        BannerMessage = report.Success
            ? "Restored power mode, Wi-Fi scanning, services, notifications, and tray utilities."
            : "Restore finished with warnings. Open Log for details.";
    }

    public async Task ApplyUpdatedConfigAsync(AppConfig updated)
    {
        _config = updated;
        _userSelectionOverrides.Clear();
        _configStore.Save(_config);
        await SyncHealthAndAppsAsync();
    }

    private void RaiseEstimatedRamChanged()
    {
        Raise(nameof(EstimatedRamToFreeMb));
        Raise(nameof(PrimaryButtonText));
        Raise(nameof(RunningAppsHeader));
    }

    private void SyncConfigFromToggles()
    {
        foreach (var t in Tweaks)
        {
            switch (t.Id)
            {
                case "power-overlay": _config.EnablePowerOverlay = t.IsEnabled; break;
                case "app-closer": _config.EnableAppCloser = t.IsEnabled; break;
                case "service-pauser": _config.EnableServicePauser = t.IsEnabled; break;
                case "memory-purge": _config.EnableMemoryPurge = t.IsEnabled; break;
                case "wifi-anti-spike": _config.EnableWifiAntiSpike = t.IsEnabled; break;
                case "focus-scheduling": _config.EnableFocusAndScheduling = t.IsEnabled; break;
            }
        }
        _configStore.Save(_config);
    }

    private void UpdateTweakResult(TweakActionResult res)
    {
        var item = Tweaks.FirstOrDefault(t => t.Id.Equals(res.TweakId, StringComparison.OrdinalIgnoreCase));
        if (item is null) return;
        item.Status = res.Status;
        item.Summary = res.Summary;
    }

    private void AppendLog(string message)
    {
        SessionLogs.Add($"[{DateTime.Now:HH:mm:ss}] {message}");
        if (SessionLogs.Count > 250)
        {
            SessionLogs.RemoveAt(0);
        }
    }

    private static void Dispatch(Action action)
    {
        var app = System.Windows.Application.Current;
        if (app is null)
        {
            action();
            return;
        }
        app.Dispatcher.Invoke(action);
    }
}
