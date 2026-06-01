namespace NdiColorTrigger.Services;

/// <summary>
/// Gates the raw NDI frame stream to a fixed analysis rate (default 5 fps).
///
/// NDI sources typically emit at 25/30/60 fps. We only need 5 fps for color analysis.
/// This class drops excess frames using a time-based gate, so the ColorAnalyzer
/// never receives frames faster than the configured rate.
///
/// THREADING: Feed() may be called from any thread (NdiReceiver background thread).
///            FrameReady is raised on the same thread that called Feed().
/// </summary>
public sealed class FrameThrottle
{
    /// <summary>Raised when a frame passes the throttle gate. Args match NdiReceiver.FrameReceived.</summary>
    public event Action<byte[], int, int, int, long>? FrameReady;

    private readonly TimeSpan _interval;
    private DateTime _lastPassTime = DateTime.MinValue;

    /// <param name="fps">Target analysis frame rate. Default 5.</param>
    public FrameThrottle(int fps = 5)
    {
        if (fps <= 0) throw new ArgumentOutOfRangeException(nameof(fps));
        _interval = TimeSpan.FromSeconds(1.0 / fps);
    }

    /// <summary>
    /// Call this from NdiReceiver.FrameReceived.
    /// The frame is forwarded to FrameReady only if enough time has elapsed since the last pass.
    /// </summary>
    public void Feed(byte[] pixels, int width, int height, int stride, long timecode)
    {
        var now = DateTime.UtcNow;
        if (now - _lastPassTime < _interval)
            return; // drop this frame

        _lastPassTime = now;
        FrameReady?.Invoke(pixels, width, height, stride, timecode);
    }
}
