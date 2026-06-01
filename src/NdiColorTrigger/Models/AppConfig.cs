using System.Text.Json.Serialization;

namespace NdiColorTrigger.Models;

/// <summary>Root config object — maps 1:1 to config.json.</summary>
public sealed class AppConfig
{
    [JsonPropertyName("ndi_source_name")]
    public string NdiSourceName { get; set; } = string.Empty;

    [JsonPropertyName("analysis_fps")]
    public int AnalysisFps { get; set; } = 5;

    /// <summary>[width, height] — frame is downscaled to this before analysis.</summary>
    [JsonPropertyName("downscale")]
    public int[] Downscale { get; set; } = [256, 144];

    [JsonPropertyName("dominance_method")]
    public string DominanceMethod { get; set; } = "per_pixel_majority";

    /// <summary>
    /// Fraction of pixels that must vote for a color before it is declared dominant.
    /// Below this ratio → idle / hold-last behavior.
    /// </summary>
    [JsonPropertyName("min_dominance_threshold")]
    public double MinDominanceThreshold { get; set; } = 0.30;

    /// <summary>
    /// If the scene is idle (below MinDominanceThreshold) but the leading color's
    /// pixel ratio exceeds this value, that color is still declared dominant.
    /// Handles dark/low-light scenes where no color reaches the full threshold.
    /// </summary>
    [JsonPropertyName("min_fallback_threshold")]
    public double MinFallbackThreshold { get; set; } = 0.15;

    /// <summary>
    /// Number of consecutive frames a color must stay dominant before emitting a ColorChanged event.
    /// At 5 fps, 2 frames ≈ 400 ms.
    /// </summary>
    [JsonPropertyName("hysteresis_frames")]
    public int HysteresisFrames { get; set; } = 2;

    [JsonPropertyName("idle_behavior")]
    public string IdleBehavior { get; set; } = "hold_last";

    [JsonPropertyName("palette")]
    public List<PaletteColor> Palette { get; set; } = [];

    [JsonPropertyName("osc")]
    public OscConfig Osc { get; set; } = new();

    [JsonPropertyName("artnet")]
    public ArtNetConfig ArtNet { get; set; } = new();
}

/// <summary>Single entry in the color palette.</summary>

/// <summary>OSC connection settings for GrandMA 3.</summary>
public sealed class OscConfig
{
    [JsonPropertyName("target_ip")]
    public string TargetIp { get; set; } = "192.168.10.20";

    [JsonPropertyName("target_port")]
    public int TargetPort { get; set; } = 8000;

    /// <summary>
    /// OSC command template. {cue_name} is replaced with the palette color's OscCue value.
    /// Verify the exact path against your MA3 firmware OSC documentation.
    /// Common options:
    ///   "/gma/cmd"  with arg  "Go+ Cue {cue_name}"
    ///   "/gma3/cmd" with arg  "Go+ Cue {cue_name}"
    /// </summary>
    [JsonPropertyName("command_template")]
    public string CommandTemplate { get; set; } = "/gma/cmd";

    [JsonPropertyName("argument_template")]
    public string ArgumentTemplate { get; set; } = "Go+ Cue {cue_name}";
}

/// <summary>ArtNet connection settings for Pangolin Beyond.</summary>
public sealed class ArtNetConfig
{
    /// <summary>Local NIC IP to bind the UDP socket to. Use the lighting network NIC.</summary>
    [JsonPropertyName("bind_nic")]
    public string BindNic { get; set; } = "0.0.0.0";

    [JsonPropertyName("target_ip")]
    public string TargetIp { get; set; } = "192.168.10.30";

    [JsonPropertyName("net")]
    public int Net { get; set; } = 0;

    [JsonPropertyName("subnet")]
    public int Subnet { get; set; } = 0;

    [JsonPropertyName("universe")]
    public int Universe { get; set; } = 1;

    /// <summary>DMX channel for Red (0-indexed). Green = StartChannel+1, Blue = StartChannel+2.</summary>
    [JsonPropertyName("start_channel")]
    public int StartChannel { get; set; } = 0;

    /// <summary>
    /// When true, sends an ArtNet packet on every analysis frame (5 fps) even if color hasn't changed.
    /// Recommended: prevents Beyond from timing out on DMX-In.
    /// </summary>
    [JsonPropertyName("keepalive")]
    public bool Keepalive { get; set; } = true;
}
