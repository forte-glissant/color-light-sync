using System.Collections.Specialized;
using System.Windows;
using NdiColorTrigger.Config;
using NdiColorTrigger.Models;
using NdiColorTrigger.ViewModels;

namespace NdiColorTrigger.Views;

public partial class MainWindow : Window
{
    private AppConfig? _config;

    public MainWindow()
    {
        InitializeComponent();
    }

    // Called from App.xaml.cs after setting DataContext
    public void SetConfig(AppConfig config) => _config = config;

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);

        // Auto-scroll log to bottom when new entries arrive
        if (DataContext is MainViewModel vm)
            ((INotifyCollectionChanged)vm.LogEntries).CollectionChanged += (_, _) =>
            {
                LogScrollViewer.ScrollToEnd();
            };
    }

    private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        if (DataContext is MainViewModel vm)
        {
            if (_config is not null)
                ConfigManager.Save(_config, ConfigManager.RuntimeConfigPath);

            vm.Dispose();
        }
    }
}
