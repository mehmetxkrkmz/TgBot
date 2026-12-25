using System.Windows;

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

        // Initialize UI
        InitializeUI();

        // Show balloon tip
        _systemTray.ShowBalloonTip("NEXUS PC Control", "Uygulama başlatıldı", ToolTipIcon.Info);
    }

    private void InitializeUI()
    {
        // Set up navigation
        NavigateToDashboard();

        // Status bar
        StatusBar.Text = $"Uyum: {_config.DefaultTheme} Tema | Telegram: {(string.IsNullOrEmpty(_config.TelegramBotToken) ? "Bağlantı Bekliyor" : "Bağlı")}";
    }

    private void NavigateToDashboard()
    {
        // Clear and load dashboard content
        MainContent.Children.Clear();
        var dashboard = new DashboardView(_config, _telegramService);
        MainContent.Children.Add(dashboard);
    }

    private void OnTelegramUpdate(Update update)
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
    private void BtnFileManagement_Click(object sender, RoutedEventArgs e) => NavigateToFileManagement();
    private void BtnSettings_Click(object sender, RoutedEventArgs e) => NavigateToSettings();
    private void BtnLogs_Click(object sender, RoutedEventArgs e) => NavigateToLogs();

    // Event handlers
    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        _systemTray?.Dispose();
    }
}