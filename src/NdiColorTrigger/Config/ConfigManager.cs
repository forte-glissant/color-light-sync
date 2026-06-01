using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using NdiColorTrigger.Models;

namespace NdiColorTrigger.Config;

/// <summary>
/// Loads and saves <see cref="AppConfig"/> to/from config.json next to the executable.
/// Creates a default config file if none exists.
/// </summary>
public static class ConfigManager
{
    public static string RuntimeConfigPath => Path.Combine(AppContext.BaseDirectory, "config.json");

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented          = true,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    /// <summary>
    /// Load config from <paramref name="path"/>. Creates defaults if file does not exist.
    /// </summary>
    public static AppConfig Load(string path)
    {
        if (!File.Exists(path))
        {
            var defaults = CreateDefaults();
            Save(defaults, path);
            return defaults;
        }

        string json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<AppConfig>(json, SerializerOptions)
               ?? CreateDefaults();
    }

    public static void Save(AppConfig config, string path)
    {
        string json = JsonSerializer.Serialize(config, SerializerOptions);
        File.WriteAllText(path, json);
    }

    // ── Default Config ────────────────────────────────────────────────────────

    /// <summary>
    /// Returns a fully-populated default config.
    /// Network IPs are placeholders — operator must fill in before first run.
    /// </summary>
    private static AppConfig CreateDefaults() => new()
    {
        NdiSourceName          = "",          // operator selects in GUI dropdown
        AnalysisFps            = 5,
        Downscale              = [256, 144],
        DominanceMethod        = "rgb_bounding_box_majority",
        MinDominanceThreshold  = 0.30,
        HysteresisFrames       = 2,
        IdleBehavior           = "hold_last",

        Palette =
        [
            new() { Name = "Red",     Hex = "#FF0000", OscCue = "Red",     Rgb = [255,   0,   0], RMin = 160, RMax = 255, GMin =   0, GMax =  90, BMin =   0, BMax =  90 },
            new() { Name = "Green",   Hex = "#00FF00", OscCue = "Green",   Rgb = [  0, 255,   0], RMin =   0, RMax =  90, GMin = 140, GMax = 255, BMin =   0, BMax = 110 },
            new() { Name = "Cyan",    Hex = "#00FFFF", OscCue = "Cyan",    Rgb = [  0, 255, 255], RMin =   0, RMax = 120, GMin = 140, GMax = 255, BMin = 140, BMax = 255 },
            new() { Name = "Magenta", Hex = "#FF00FF", OscCue = "Magenta", Rgb = [255,   0, 255], RMin = 140, RMax = 255, GMin =   0, GMax = 110, BMin = 140, BMax = 255 },
            new() { Name = "Amber",   Hex = "#FFBF00", OscCue = "Amber",   Rgb = [255, 191,   0], RMin = 180, RMax = 255, GMin = 110, GMax = 230, BMin =   0, BMax =  90 },
        ],

        Osc = new OscConfig
        {
            TargetIp         = "192.168.10.20",  // TODO: set to GrandMA 3 IP
            TargetPort       = 8000,
            CommandTemplate  = "/gma/cmd",        // TODO: verify against MA3 firmware
            ArgumentTemplate = "Go+ Cue {cue_name}",
        },

        ArtNet = new ArtNetConfig
        {
            BindNic      = "0.0.0.0",          // TODO: set to lighting NIC IP
            TargetIp     = "192.168.10.30",    // TODO: set to Pangolin Beyond IP
            Net          = 0,
            Subnet       = 0,
            Universe     = 1,                  // TODO: confirm in Beyond ArtNet settings
            StartChannel = 0,                  // R=0, G=1, B=2 (0-indexed)
            Keepalive    = true,
        },
    };
}
