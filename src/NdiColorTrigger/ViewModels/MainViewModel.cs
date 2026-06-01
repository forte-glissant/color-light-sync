using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NdiColorTrigger.Config;
using NdiColorTrigger.Models;
using NdiColorTrigger.Services;

namespace NdiColorTrigger.ViewModels;

/// <summary>
/// Main ViewModel — binds the pipeline services to the WPF UI.
/// </summary>
public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly AppConfig        _config;
    private readonly NdiReceiver      _ndiReceiver;
    private readonly StateMachine     _stateMachine;
    private readonly OscSender        _oscSender;
    private readonly ArtNetSender     _artNetSender;
    private readonly Dispatcher       _dispatcher;

    // ─────────────────────────────────────────────────────────────────────────

    public MainViewModel(
        AppConfig    config,
        NdiReceiver  ndiReceiver,
        StateMachine stateMachine,
        OscSender    oscSender,
        ArtNetSender artNetSender)
    {
        _config       = config;
        _ndiReceiver  = ndiReceiver;
        _stateMachine = stateMachine;
        _oscSender    = oscSender;
        _artNetSender = artNetSender;
        _dispatcher   = Dispatcher.CurrentDispatcher;
        _oscSender.IsEnabled = OutputEnabled;
        _artNetSender.IsEnabled = OutputEnabled;

        // Subscribe to pipeline events
        _ndiReceiver.FrameReceived    += OnFrameReceived;
        _stateMachine.FrameAnalyzed   += OnFrameAnalyzed;
        _stateMachine.ColorChanged    += OnColorChanged;
        _oscSender.Error              += OnSenderError;
        _artNetSender.Error           += OnSenderError;

        // Seed vote list from palette
        foreach (var color in config.Palette)
        {
            color.PropertyChanged += OnPaletteColorPropertyChanged;
            ColorVotes.Add(new ColorVoteItem { Name = color.Name, Percent = 0, ColorBrush = HexToBrush(color.Hex) });
        }

        // Seed list untuk Dropdown Live Calibration
        foreach (var color in config.Palette)
            PaletteColors.Add(color);

        // Set default warna yang diedit pertama kali ke index 0
        if (PaletteColors.Count > 0)
        {
            SelectedColorToEdit = PaletteColors[0];
            SelectedOutputColor = PaletteColors[0];
        }

        SelectedNdiSource = config.NdiSourceName;

        if (!_ndiReceiver.IsAvailable)
            Log($"[ERROR] NDI runtime unavailable: {_ndiReceiver.InitializationError}");
    }

    // ── Live RGB Calibration (New Feature) ────────────────────────────────────

    public ObservableCollection<PaletteColor> PaletteColors { get; } = [];

    public AppConfig Config => _config;
    public OscConfig Osc => _config.Osc;
    public ArtNetConfig ArtNet => _config.ArtNet;

    [ObservableProperty]
    private PaletteColor? _selectedColorToEdit;

    [ObservableProperty]
    private PaletteColor? _selectedOutputColor;

    public double MinDominancePercent
    {
        get => _config.MinDominanceThreshold * 100.0;
        set
        {
            double clamped = Math.Clamp(value, 0.0, 100.0);
            if (Math.Abs(_config.MinDominanceThreshold - (clamped / 100.0)) < 0.001)
                return;

            _config.MinDominanceThreshold = clamped / 100.0;
            OnPropertyChanged();
        }
    }

    public double MinFallbackPercent
    {
        get => _config.MinFallbackThreshold * 100.0;
        set
        {
            double clamped = Math.Clamp(value, 0.0, 100.0);
            if (Math.Abs(_config.MinFallbackThreshold - (clamped / 100.0)) < 0.001)
                return;

            _config.MinFallbackThreshold = clamped / 100.0;
            OnPropertyChanged();
        }
    }

    public int DownscaleWidth
    {
        get => _config.Downscale.Length > 0 ? _config.Downscale[0] : 256;
        set
        {
            EnsureDownscale();
            int next = Math.Clamp(value, 16, 4096);
            if (_config.Downscale[0] == next)
                return;

            _config.Downscale[0] = next;
            OnPropertyChanged();
        }
    }

    public int DownscaleHeight
    {
        get => _config.Downscale.Length > 1 ? _config.Downscale[1] : 144;
        set
        {
            EnsureDownscale();
            int next = Math.Clamp(value, 16, 4096);
            if (_config.Downscale[1] == next)
                return;

            _config.Downscale[1] = next;
            OnPropertyChanged();
        }
    }

    [RelayCommand]
    private void SaveConfig()
    {
        try
        {
            ConfigManager.Save(_config, ConfigManager.RuntimeConfigPath);
            OnPropertyChanged(nameof(OscStatus));
            OnPropertyChanged(nameof(ArtNetStatus));
            OnPropertyChanged(nameof(FrameRateStatus));
            Log($"Filter configuration saved to {ConfigManager.RuntimeConfigPath}");
        }
        catch (Exception ex)
        {
            Log($"[ERROR] Failed to save config: {ex.Message}");
        }
    }

    // ── NDI source list ───────────────────────────────────────────────────────

    [ObservableProperty]
    private ObservableCollection<string> _ndiSources = [];

    [ObservableProperty]
    private string _selectedNdiSource = string.Empty;

    partial void OnSelectedNdiSourceChanged(string value)
    {
        _config.NdiSourceName = value;
    }

    [RelayCommand]
    private async Task RefreshSourcesAsync()
    {
        if (!_ndiReceiver.IsAvailable)
        {
            Log($"[ERROR] Cannot scan NDI sources: {_ndiReceiver.InitializationError}");
            return;
        }

        Log("Scanning for NDI sources…");
        try
        {
            var sources = await _ndiReceiver.RefreshSourcesAsync();
            NdiSources.Clear();
            foreach (var s in sources) NdiSources.Add(s);
            if (!string.IsNullOrWhiteSpace(_config.NdiSourceName) && NdiSources.Contains(_config.NdiSourceName))
                SelectedNdiSource = _config.NdiSourceName;
            Log($"Found {sources.Count} NDI source(s).");
        }
        catch (Exception ex)
        {
            Log($"[ERROR] Refresh failed: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task ConnectAsync()
    {
        if (!_ndiReceiver.IsAvailable)
        {
            Log($"[ERROR] Cannot connect NDI: {_ndiReceiver.InitializationError}");
            return;
        }

        if (string.IsNullOrEmpty(SelectedNdiSource)) { Log("Select an NDI source first."); return; }
        Log($"Connecting to '{SelectedNdiSource}'…");
        try
        {
            await _ndiReceiver.ConnectAsync(SelectedNdiSource);
            Log($"Connected: {SelectedNdiSource}");
        }
        catch (Exception ex)
        {
            Log($"[ERROR] Connect failed: {ex.Message}");
        }
    }

    // ── Output enable/disable ─────────────────────────────────────────────────

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OutputEnabledLabel))]
    private bool _outputEnabled = false;

    public string OutputEnabledLabel => OutputEnabled ? "OUTPUT  ON" : "OUTPUT  OFF";

    partial void OnOutputEnabledChanged(bool value)
    {
        _oscSender.IsEnabled    = value;
        _artNetSender.IsEnabled = value;
        Log(value ? "Output ENABLED." : "Output DISABLED (panic).");
    }

    // ── NDI Preview ───────────────────────────────────────────────────────────

    [ObservableProperty]
    private WriteableBitmap? _previewBitmap;

    private void OnFrameReceived(byte[] pixels, int width, int height, int stride, long timecode)
    {
        _dispatcher.InvokeAsync(() =>
        {
            if (PreviewBitmap is null || PreviewBitmap.PixelWidth != width || PreviewBitmap.PixelHeight != height)
                PreviewBitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgra32, null);

            PreviewBitmap.Lock();
            try
            {
                PreviewBitmap.WritePixels(
                    new System.Windows.Int32Rect(0, 0, width, height),
                    pixels, stride, 0);
                PreviewBitmap.AddDirtyRect(new System.Windows.Int32Rect(0, 0, width, height));
            }
            finally { PreviewBitmap.Unlock(); }
        }, DispatcherPriority.Render);
    }

    // ── Color status ──────────────────────────────────────────────────────────

    [ObservableProperty] private string  _detectedColorName  = "—";
    [ObservableProperty] private Brush   _detectedColorBrush = Brushes.DimGray;
    [ObservableProperty] private double  _dominancePercent   = 0;

    public ObservableCollection<ColorVoteItem> ColorVotes { get; } = [];

    private void OnFrameAnalyzed(AnalysisResult result)
    {
        _artNetSender.SendKeepalive();

        _dispatcher.InvokeAsync(() =>
        {
            DominancePercent = result.DominanceRatio * 100.0;

            for (int i = 0; i < result.VoteRatios.Count && i < ColorVotes.Count; i++)
                ColorVotes[i].Percent = result.VoteRatios[i] * 100.0;

            if (result.DominantColor is { } c)
            {
                DetectedColorName  = c.Name;
                DetectedColorBrush = HexToBrush(c.Hex);
            }
            else
            {
                DetectedColorName  = "idle";
                DetectedColorBrush = Brushes.DimGray;
            }
        }, DispatcherPriority.Background);
    }

    private void OnColorChanged(PaletteColor color)
    {
        _dispatcher.InvokeAsync(() =>
        {
            Log($"→ Color confirmed: {color.Name}  (OSC: '{color.OscCue}'  RGB: {color.Rgb[0]},{color.Rgb[1]},{color.Rgb[2]})");
        });
    }

    [RelayCommand]
    private void TestSelectedColor()
    {
        if (SelectedColorToEdit is null)
        {
            Log("Select a palette color first.");
            return;
        }

        if (!OutputEnabled)
        {
            Log("Output is OFF. Enable output before sending a test color.");
            return;
        }

        _oscSender.Send(SelectedColorToEdit);
        _artNetSender.Send(SelectedColorToEdit);
        Log($"Test output sent for {SelectedColorToEdit.Name}.");
    }

    // ── Status labels ─────────────────────────────────────────────────────────

    public string OscStatus    => $"OSC → {_config.Osc.TargetIp}:{_config.Osc.TargetPort}";
    public string ArtNetStatus => $"ArtNet → {_config.ArtNet.TargetIp}  U{_config.ArtNet.Universe}  ch{_config.ArtNet.StartChannel}";
    public string FrameRateStatus => $"Analysis: {_config.AnalysisFps} fps  |  Hysteresis: {_config.HysteresisFrames} frames";

    // ── Log ───────────────────────────────────────────────────────────────────

    public ObservableCollection<string> LogEntries { get; } = [];

    [RelayCommand]
    private void ClearLog() => LogEntries.Clear();

    private void Log(string msg)
    {
        string line = $"[{DateTime.Now:HH:mm:ss.fff}]  {msg}";
        _dispatcher.InvokeAsync(() =>
        {
            LogEntries.Add(line);
            while (LogEntries.Count > 200) LogEntries.RemoveAt(0);
        });
    }

    private void OnPaletteColorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not PaletteColor color)
            return;

        int index = _config.Palette.IndexOf(color);
        if (index < 0 || index >= ColorVotes.Count)
            return;

        _dispatcher.InvokeAsync(() =>
        {
            ColorVotes[index].Name = color.Name;
            ColorVotes[index].ColorBrush = HexToBrush(color.Hex);
        });
    }

    private void OnSenderError(string message) => Log($"[ERROR] {message}");

    private void EnsureDownscale()
    {
        if (_config.Downscale.Length >= 2)
            return;

        _config.Downscale = [DownscaleWidth, DownscaleHeight];
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static SolidColorBrush HexToBrush(string hex)
    {
        try { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); }
        catch { return Brushes.Gray; }
    }

    public void Dispose()
    {
        _ndiReceiver.FrameReceived   -= OnFrameReceived;
        _stateMachine.FrameAnalyzed  -= OnFrameAnalyzed;
        _stateMachine.ColorChanged   -= OnColorChanged;
        _oscSender.Error             -= OnSenderError;
        _artNetSender.Error          -= OnSenderError;
        foreach (var color in _config.Palette)
            color.PropertyChanged -= OnPaletteColorPropertyChanged;
        _ndiReceiver.Dispose();
        _oscSender.Dispose();
        _artNetSender.Dispose();
    }
}

/// <summary>Per-color vote bar item for UI binding.</summary>
public sealed class ColorVoteItem : ObservableObject
{
    private string _name = string.Empty;
    private Brush _colorBrush = Brushes.Gray;

    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value);
    }

    public Brush ColorBrush
    {
        get => _colorBrush;
        set => SetProperty(ref _colorBrush, value);
    }

    private double _percent;
    public double Percent
    {
        get => _percent;
        set => SetProperty(ref _percent, value);
    }
}
