using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Diagnostics;
using System.Runtime.InteropServices;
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
        Unloaded += OnUnloaded;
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

    [DllImport("user32.dll")] private static extern bool LockWorkStation();

    private void Lock_Click(object sender, RoutedEventArgs e) => LockWorkStation();

    private void VolumeUp_Click(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo("explorer.exe", "ms-settings:sound") { UseShellExecute = true }); }
        catch (Exception ex) { StatusText.Text = $"Ses ayarları açılamadı: {ex.Message}"; }
    }

    private void Status_Click(object sender, RoutedEventArgs e)
    {
        UpdateDisplayFromStats(_systemMonitor.GetCurrentStats());
        StatusText.Text = "Sistem durumu yenilendi";
    }

    private void Refresh_Click(object sender, RoutedEventArgs e)
    {
        UpdateDisplayFromStats(_systemMonitor.GetCurrentStats());
        StatusText.Text = $"Güncellendi: {DateTime.Now:HH:mm:ss}";
    }

    private void OnTelegramMessage(string message)
    {
        Console.WriteLine($"Telegram mesaj: {message}");
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _systemMonitor?.Dispose();
    }
}