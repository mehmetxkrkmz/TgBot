using System.Windows;
using Nexus.Infrastructure;
using Nexus.Shared;

namespace Nexus.Desktop;

/// <summary>
/// Application resource dictionaries and merged dictionaries
/// </summary>
public partial class App : Application
{
    private ConfigurationSettings? _config;
    private TelegramService? _telegramService;
    private SystemTray? _systemTray;

    private void OnStartup(object sender, StartupEventArgs e)
    {
        _config = ConfigurationSettings.LoadFromFile("config.json");
        _telegramService = new TelegramService(_config);
        _systemTray = new SystemTray(_config, () =>
        {
            MainWindow?.Show();
            if (MainWindow is Window window)
            {
                window.WindowState = WindowState.Normal;
                window.Activate();
            }
        });

        var mainWindow = new MainShell(_config, _telegramService, _systemTray);
        mainWindow.Show();
    }
}