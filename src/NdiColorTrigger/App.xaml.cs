using System.Windows;
using NdiColorTrigger.Config;
using NdiColorTrigger.Services;
using NdiColorTrigger.ViewModels;
using NdiColorTrigger.Views;

namespace NdiColorTrigger;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // 1. Load config
        var config = ConfigManager.Load(ConfigManager.RuntimeConfigPath);

        // 2. Build services
        var ndiReceiver  = new NdiReceiver();
        var throttle     = new FrameThrottle(config.AnalysisFps);
        var analyzer     = new ColorAnalyzer(config.Palette, config.Downscale, config.MinDominanceThreshold, config.MinFallbackThreshold);
        var stateMachine = new StateMachine(config.HysteresisFrames);
        var oscSender    = new OscSender(config.Osc);
        var artNetSender = new ArtNetSender(config.ArtNet);

        // 3. Wire pipeline:
        //    NdiReceiver.FrameReceived → FrameThrottle → ColorAnalyzer → StateMachine → Senders
        ndiReceiver.FrameReceived += (pixels, w, h, stride, tc) => throttle.Feed(pixels, w, h, stride, tc);
        throttle.FrameReady       += (pixels, w, h, stride, tc) => _ = analyzer.AnalyzeAsync(pixels, w, h, stride, tc);
        analyzer.AnalysisComplete += result => stateMachine.Feed(result);

        stateMachine.ColorChanged += color =>
        {
            oscSender.Send(color);
            artNetSender.Send(color);
        };

        // 4. Build ViewModel and open window
        var vm = new MainViewModel(config, ndiReceiver, stateMachine, oscSender, artNetSender);
        var window = new MainWindow { DataContext = vm };
        window.SetConfig(config);
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // Services that implement IDisposable are cleaned up via ViewModel
        base.OnExit(e);
    }
}
