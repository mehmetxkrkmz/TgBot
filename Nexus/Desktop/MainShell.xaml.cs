using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Nexus.Infrastructure;
using Nexus.Shared;

namespace Nexus.Desktop;

/// <summary>
/// Main application shell window
/// </summary>
public partial class MainShell : Window
{
    private readonly ConfigurationSettings _config;
    private readonly TelegramService _telegramService;
    private readonly SystemTray _systemTray;

    public MainShell(ConfigurationSettings config, TelegramService telegramService, SystemTray systemTray)
    {
        InitializeComponent();
        _config = config;
        _telegramService = telegramService;
        _systemTray = systemTray;

        // Wire up events
        _telegramService.UpdateReceived += OnTelegramUpdate;
        _telegramService.ConnectionStatusChanged += OnConnectionStatusChanged;
        _systemTray.Disposed += OnSystemTrayDisposed;

        // Set up window properties
        Title = $"NEXUS PC Control - {_config.AppName}";
        Width = 1200;
        Height = 800;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        // Apply theme
        ApplyTheme(_config.DefaultTheme, _config.UseSystemTheme);

        // Initialize UI
        InitializeUI();

        // Show balloon tip
        _systemTray.ShowBalloonTip("NEXUS PC Control", "Uygulama başlatıldı", System.Windows.Forms.ToolTipIcon.Info);
    }

    private void InitializeUI()
    {
        // Set up navigation
        NavigateToDashboard();

        // Status bar
        StatusBar.Text = $"Uyum: {_config.DefaultTheme} Tema | Telegram: {(string.IsNullOrEmpty(_config.TelegramBotToken) ? "Bağlantı Bekliyor" : "Bağlı")}";
    }

    private void ApplyTheme(string themeName, bool useSystemTheme)
    {
        if (useSystemTheme)
        {
            // Let the system determine the theme
            // System theme is handled by system settings
        }
        else
        {
            var mergedDictionaries = this.Resources?.MergedDictionaries;
            if (mergedDictionaries != null)
            {
                // Remove any existing theme dictionary
                var existingTheme = mergedDictionaries.FirstOrDefault(d => d.Source?.OriginalString?.Contains("Theme") == true);
                if (existingTheme != null)
                    mergedDictionaries.Remove(existingTheme);

                // Add the new theme
                if (themeName == "Light")
                {
                    mergedDictionaries.Add(new ResourceDictionary
                    {
                        Source = new Uri("/Nexus.Desktop;component/Resources/LightTheme.xaml", UriKind.Relative)
                    });
                }
            }
        }
    }

    private void NavigateToDashboard()
    {
        // Clear and load dashboard content
        MainContent.Children.Clear();
        var dashboard = new Views.DashboardView(_config, _telegramService);
        MainContent.Children.Add(dashboard);
    }

    private void NavigateToComputerManagement()
    {
        MainContent.Children.Clear();
        MainContent.Children.Add(new Views.ComputerManagementView(_config, _telegramService));
    }

    private void NavigateToPlaceholder(string title)
    {
        MainContent.Children.Clear();
        MainContent.Children.Add(new Views.FeatureView(title, _config));
    }

    private void NavigateToMediaControl() => NavigateToPlaceholder("Medya Kontrolu");
    private void NavigateToSessionControl() => NavigateToPlaceholder("Ses Kontrolu");
    private void NavigateToSystemMonitor() => NavigateToPlaceholder("Sistem Izleme");
    private void NavigateToFileManagement() => NavigateToPlaceholder("Dosya Yonetimi");
    private void NavigateToSettings() => NavigateToPlaceholder("Windows Ayarlari");
    private void NavigateToLogs() => NavigateToPlaceholder("Loglar");
    private void NavigateToTelegramSettings()
    {
        MainContent.Children.Clear();
        MainContent.Children.Add(new Views.TelegramSettingsView(_config, _telegramService));
    }

    private void TitleBar_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.ButtonState == System.Windows.Input.MouseButtonState.Pressed)
            DragMove();
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Close_Click(object sender, RoutedEventArgs e) => Close();
    private void NavTheme_Click(object sender, RoutedEventArgs e)
    {
        _config.UseSystemTheme = !_config.UseSystemTheme;
        ApplyTheme(_config.DefaultTheme, _config.UseSystemTheme);
        StatusBar.Text = $"Uyum: {_config.DefaultTheme} Tema (Sistem: {(_config.UseSystemTheme ? "Aktif" : "Pasif")}) | Telegram: {(string.IsNullOrEmpty(_config.TelegramBotToken) ? "Bağlantı Bekliyor" : "Bağlı")}";

        // Save config change
        _config.SaveToEnv(".env");
    }

    private void OnTelegramUpdate(string update)
    {
        // Handle updates on UI thread
        Dispatcher.Invoke(() =>
        {
            // Update status or show notifications
            StatusBar.Text = $"Telegram: Mesaj alındı";
        });
    }

    private void OnConnectionStatusChanged(string status)
    {
        Dispatcher.Invoke(() =>
        {
            StatusBar.Text = $"Uyum: {_config.DefaultTheme} Tema | Telegram: {status}";
        });
    }

    private void OnSystemTrayDisposed()
    {
        // Application will exit
        Close();
    }

    // Navigation handlers
    private void BtnDashboard_Click(object sender, RoutedEventArgs e) => NavigateToDashboard();
    private void BtnComputerManagement_Click(object sender, RoutedEventArgs e) => NavigateToComputerManagement();
    private void BtnMediaControl_Click(object sender, RoutedEventArgs e) => NavigateToMediaControl();
    private void BtnSessionControl_Click(object sender, RoutedEventArgs e) => NavigateToSessionControl();
    private void BtnSystemMonitor_Click(object sender, RoutedEventArgs e) => NavigateToSystemMonitor();
    private void BtnFileManagement_Click(object sender, RoutedEventArgs e) => NavigateToFileManagement();
    private void BtnSettings_Click(object sender, RoutedEventArgs e) => NavigateToSettings();
    private void BtnLogs_Click(object sender, RoutedEventArgs e) => NavigateToLogs();
    private void BtnTelegramSettings_Click(object sender, RoutedEventArgs e) => NavigateToTelegramSettings();

    // Event handlers
    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        _systemTray?.Dispose();
    }
}