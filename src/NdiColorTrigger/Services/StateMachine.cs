using NdiColorTrigger.Models;

namespace NdiColorTrigger.Services;

/// <summary>
/// Implements hysteresis (anti-flicker debounce) on top of per-frame analysis results.
///
/// RULES:
///   - A color change is emitted only after the new color is dominant for
///     <see cref="HysteresisFrames"/> consecutive frames.
///   - Idle frames (null dominant color) do NOT reset the consecutive counter
///     for a pending candidate — they simply don't advance it.
///   - "Hold last" on idle: if no candidate reaches the threshold while idle,
///     the last confirmed color continues to be considered current.
///
/// THREADING: Feed() may be called from any background thread.
///            ColorChanged is raised on the same thread.
/// </summary>
public sealed class StateMachine
{
    // ── Events ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Raised when a color change is confirmed (after hysteresis).
    /// Arg: the newly confirmed PaletteColor.
    /// </summary>
    public event Action<PaletteColor>? ColorChanged;

    /// <summary>Raised on every frame with the latest analysis result (for UI display).</summary>
    public event Action<AnalysisResult>? FrameAnalyzed;

    // ── Configuration ─────────────────────────────────────────────────────────

    public int HysteresisFrames { get; }

    // ── State ─────────────────────────────────────────────────────────────────

    /// <summary>Last confirmed color (after hysteresis). Null until first confirmation.</summary>
    public PaletteColor? CurrentColor { get; private set; }

    private PaletteColor? _candidate;
    private int _consecutiveCount;

    // ─────────────────────────────────────────────────────────────────────────

    public StateMachine(int hysteresisFrames = 2)
    {
        if (hysteresisFrames < 1) throw new ArgumentOutOfRangeException(nameof(hysteresisFrames));
        HysteresisFrames = hysteresisFrames;
    }

    // ── Public API ────────────────────────────────────────────────────────────

    /// <summary>
    /// Feed the result of one analyzed frame into the state machine.
    /// </summary>
    public void Feed(AnalysisResult result)
    {
        // Always raise FrameAnalyzed for UI updates
        FrameAnalyzed?.Invoke(result);

        if (result.IsIdle)
        {
            // Idle frame: don't advance candidate counter, don't reset it either.
            // "Hold last" — CurrentColor stays unchanged.
            return;
        }

        var dominant = result.DominantColor!;

        if (_candidate?.Name != dominant.Name)
        {
            // New candidate — reset counter
            _candidate = dominant;
            _consecutiveCount = 1;
        }
        else
        {
            // Same candidate as previous — advance counter
            _consecutiveCount++;
        }

        if (_consecutiveCount >= HysteresisFrames && CurrentColor?.Name != _candidate.Name)
        {
            // Hysteresis threshold reached — confirm color change
            CurrentColor = _candidate;
            ColorChanged?.Invoke(CurrentColor);
        }
    }
}
