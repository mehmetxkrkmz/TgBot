using System;
using System.Windows.Controls;
using System.Windows.Media;
using Nexus.Infrastructure;
using Nexus.Shared;

namespace Nexus.Desktop.Views;

/// <summary>
/// Dashboard view showing system statistics
/// </summary>
public partial class DashboardView : UserControl
{
    private readonly ConfigurationSettings _config;
    private readonly TelegramService _telegramService;
    private readonly SystemMonitor _systemMonitor;

    public DashboardView(ConfigurationSettings config, TelegramService telegramService)
    {
        InitializeComponent();
        _config = config;
        _telegramService = telegramService;

        // Set up system monitor
        _systemMonitor = new SystemMonitor(OnSystemStatsUpdated, _config.MonitoringCheckInterval * 1000);

        // Initial update
        UpdateDisplayFromStats(_systemMonitor.GetCurrentStats());

        // Wire up Telegram service
        _telegramService.MessageReceived += OnTelegramMessage;
    }

    private void OnSystemStatsUpdated(SystemStats stats)
    {
        DispatcherInvoke(() => UpdateDisplayFromStats(stats));
    }

    private void DispatcherInvoke(Action action)
    {
        try
        {
            Application.Current.Dispatcher.Invoke(action);
        }
        catch { }
    }

    private void UpdateDisplayFromStats(SystemStats stats)
    {
        CpuUsage.Text = $"%{stats.CpuUsage:F1}";
        RamUsage.Text = $"{stats.MemoryUsage:F1}%";
        DiskUsage.Text = $"%{stats.DiskUsage:F1}";

        // Update status text
        StatusText.Text = $"CPU: {CpuUsage.Text} | RAM: {RamUsage.Text} | Disk: {DiskUsage.Text}";
    }

    private void OnTelegramMessage(string message)
    {
        Console.WriteLine($"Telegram mesaj: {message}");
    }

    protected override void OnUnloaded()
    {
        base.OnUnloaded();
        _systemMonitor?.Dispose();
    }
}