using NdiColorTrigger.Models;

namespace NdiColorTrigger.Models;

/// <summary>
/// Result produced by <see cref="Services.ColorAnalyzer"/> for a single frame.
/// Passed to <see cref="Services.StateMachine"/> for hysteresis evaluation.
/// </summary>
public sealed class AnalysisResult
{
    /// <summary>Timestamp of the source NDI frame (NDI timecode, 100ns units).</summary>
    public long Timecode { get; init; }

    /// <summary>
    /// The palette color that received the most votes.
    /// Null when dominance ratio is below the configured threshold (idle/black frame).
    /// </summary>
    public PaletteColor? DominantColor { get; init; }

    /// <summary>
    /// Fraction of downscaled pixels that voted for DominantColor (0.0–1.0).
    /// 0.0 when DominantColor is null.
    /// </summary>
    public double DominanceRatio { get; init; }

    /// <summary>
    /// Vote count per palette entry, same order as the palette list.
    /// Useful for displaying per-color bars in the UI.
    /// </summary>
    public IReadOnlyList<double> VoteRatios { get; init; } = [];

    /// <summary>Whether this frame was classified as idle (below dominance threshold).</summary>
    public bool IsIdle => DominantColor is null;
}
