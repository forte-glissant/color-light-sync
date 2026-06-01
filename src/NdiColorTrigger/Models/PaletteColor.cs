using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace NdiColorTrigger.Models;

public partial class PaletteColor : ObservableObject
{
    private string _name = "";
    private string _hex = "";
    private string _oscCue = "";
    private int[] _rgb = new int[3];
    private int _rMin;
    private int _rMax;
    private int _gMin;
    private int _gMax;
    private int _bMin;
    private int _bMax;
    private bool _syncingHex;

    [JsonPropertyName("name")]
    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value);
    }

    [JsonPropertyName("hex")]
    public string Hex
    {
        get => _hex;
        set
        {
            if (!SetProperty(ref _hex, value))
                return;

            if (_syncingHex || !TryParseHex(value, out int r, out int g, out int b))
                return;

            _syncingHex = true;
            RValue = r;
            GValue = g;
            BValue = b;
            _syncingHex = false;
        }
    }

    [JsonPropertyName("osc_cue")]
    public string OscCue
    {
        get => _oscCue;
        set => SetProperty(ref _oscCue, value);
    }

    private string _oscPath = "";
    private string _oscArgument = "";

    [JsonPropertyName("osc_path")]
    public string OscPath
    {
        get => _oscPath;
        set => SetProperty(ref _oscPath, value);
    }

    [JsonPropertyName("osc_argument")]
    public string OscArgument
    {
        get => _oscArgument;
        set => SetProperty(ref _oscArgument, value);
    }

    [JsonPropertyName("rgb")]
    public int[] Rgb
    {
        get => _rgb;
        set
        {
            int[] next = value is { Length: >= 3 } ? value : new int[3];
            if (!SetProperty(ref _rgb, next))
                return;

            OnPropertyChanged(nameof(RValue));
            OnPropertyChanged(nameof(GValue));
            OnPropertyChanged(nameof(BValue));
            UpdateHexFromRgb();
        }
    }

    [JsonIgnore]
    public int RValue
    {
        get => GetRgbComponent(0);
        set => SetRgbComponent(0, value, nameof(RValue));
    }

    [JsonIgnore]
    public int GValue
    {
        get => GetRgbComponent(1);
        set => SetRgbComponent(1, value, nameof(GValue));
    }

    [JsonIgnore]
    public int BValue
    {
        get => GetRgbComponent(2);
        set => SetRgbComponent(2, value, nameof(BValue));
    }

    [JsonPropertyName("r_min")] public int RMin { get => _rMin; set => SetProperty(ref _rMin, Math.Clamp(value, 0, 255)); }
    [JsonPropertyName("r_max")] public int RMax { get => _rMax; set => SetProperty(ref _rMax, Math.Clamp(value, 0, 255)); }
    [JsonPropertyName("g_min")] public int GMin { get => _gMin; set => SetProperty(ref _gMin, Math.Clamp(value, 0, 255)); }
    [JsonPropertyName("g_max")] public int GMax { get => _gMax; set => SetProperty(ref _gMax, Math.Clamp(value, 0, 255)); }
    [JsonPropertyName("b_min")] public int BMin { get => _bMin; set => SetProperty(ref _bMin, Math.Clamp(value, 0, 255)); }
    [JsonPropertyName("b_max")] public int BMax { get => _bMax; set => SetProperty(ref _bMax, Math.Clamp(value, 0, 255)); }

    [JsonIgnore] public double LabL { get; set; }
    [JsonIgnore] public double LabA { get; set; }
    [JsonIgnore] public double LabB { get; set; }

    private int GetRgbComponent(int index)
    {
        if (_rgb.Length < 3)
            _rgb = new int[3];

        return _rgb[index];
    }

    private void SetRgbComponent(int index, int value, string propertyName)
    {
        if (_rgb.Length < 3)
            _rgb = new int[3];

        int next = Math.Clamp(value, 0, 255);
        if (_rgb[index] == next)
            return;

        _rgb[index] = next;
        OnPropertyChanged(propertyName);
        OnPropertyChanged(nameof(Rgb));

        if (!_syncingHex)
            UpdateHexFromRgb();
    }

    private void UpdateHexFromRgb()
    {
        _syncingHex = true;
        Hex = $"#{RValue:X2}{GValue:X2}{BValue:X2}";
        _syncingHex = false;
    }

    private static bool TryParseHex(string value, out int r, out int g, out int b)
    {
        r = g = b = 0;

        string hex = value.Trim();
        if (hex.StartsWith("#", StringComparison.Ordinal))
            hex = hex[1..];

        if (hex.Length != 6)
            return false;

        return int.TryParse(hex[..2], System.Globalization.NumberStyles.HexNumber, null, out r)
            && int.TryParse(hex[2..4], System.Globalization.NumberStyles.HexNumber, null, out g)
            && int.TryParse(hex[4..6], System.Globalization.NumberStyles.HexNumber, null, out b);
    }
}
