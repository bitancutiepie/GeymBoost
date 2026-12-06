using GameBoost.Core.Models;

namespace GameBoost.Core.Tweaks;

public sealed class TweakContext
{
    public required AppConfig Config { get; init; }
    public required SessionSnapshot Snapshot { get; init; }
    public bool DryRun { get; init; }
    public IReadOnlyList<RunningAppCandidate> SelectedAppsToClose { get; init; } = [];
    public bool ReopenHeavyAppsOnRestore { get; init; }
    public Action<string> Log { get; init; } = _ => { };
}

public interface IGameTweak
{
    string Id { get; }
    string DisplayName { get; }
    string Description { get; }
    bool IsEnabled(AppConfig config);
    Task<TweakActionResult> ApplyAsync(TweakContext ctx, CancellationToken ct);
    Task<TweakActionResult> RestoreAsync(TweakContext ctx, CancellationToken ct);
}
