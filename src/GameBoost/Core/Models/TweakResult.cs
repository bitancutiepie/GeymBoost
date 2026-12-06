namespace GameBoost.Core.Models;

public enum TweakStatus
{
    Idle,
    Applying,
    Active,
    Restoring,
    Restored,
    Skipped,
    Warning,
    Failed
}

public sealed record TweakActionResult(
    string TweakId,
    string DisplayName,
    TweakStatus Status,
    string Summary,
    IReadOnlyList<string>? Details = null);
