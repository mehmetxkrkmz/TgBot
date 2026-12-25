using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Nexus.Shared;

namespace Nexus.Desktop.Views;

/// <summary>
/// Computer management view
/// </summary>
public partial class ComputerManagementView : UserControl
{
    private ObservableCollection<ProcessInfo> _processes = new();
    private readonly ConfigurationSettings _config;
    private readonly TelegramService _telegramService;
    private readonly System.Timers.Timer _refreshTimer;

    public ObservableCollection<ProcessInfo> Processes => _processes;

    public ComputerManagementView(ConfigurationSettings config, TelegramService telegramService)
    {
        InitializeComponent();
        _config = config;
        _telegramService = telegramService;

        DataContext = this;

        // Set up refresh timer
        _refreshTimer = new System.Timers.Timer(5000); // 5 seconds
        _refreshTimer.Elapsed += OnRefreshElapsed;
        _refreshTimer.AutoReset = true;
        _refreshTimer.Start();

        // Initial load
        RefreshProcesses();

        // Wire up Telegram service
        _telegramService.MessageReceived += OnTelegramMessage;
        Unloaded += OnUnloaded;
    }

    private void OnRefreshElapsed(object? sender, EventArgs e)
    {
        DispatcherInvoke(() => RefreshProcesses());
    }

    private void DispatcherInvoke(Action action)
    {
        try
        {
            Application.Current.Dispatcher.Invoke(action);
        }
        catch { }
    }

    private string _processSearchText = "";

    private void RefreshProcesses()
    {
        try
        {
            _processes.Clear();
            var processList = Process.GetProcesses();

            foreach (var proc in processList)
            {
                try
                {
                    var info = new ProcessInfo
                    {
                        Id = proc.Id,
                        Name = proc.ProcessName,
                        Cpu = GetCpuString(proc),
                        Ram = GetRamString(proc)
                    };
                    _processes.Add(info);
                }
                catch { }
            }

            // Apply search filter if active
            if (!string.IsNullOrWhiteSpace(_processSearchText))
            {
                var filter = _processSearchText.ToLowerInvariant();
                _processes = new ObservableCollection<ProcessInfo>(
                    _processes.Where(p => p.Name.ToLowerInvariant().Contains(filter) || p.Id.ToString().Contains(filter))
                );
            }

            // Sort by CPU usage descending
            var sorted = _processes.OrderByDescending(p => p.CpuValue).ToList();
            // Update UI on main thread
            DispatcherInvoke(() => { /* ItemsControl will pick up changes */ });
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Process refresh error: {ex.Message}");
        }
    }

    private void ProcessSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var searchBox = sender as TextBox;
        if (searchBox != null)
        {
            _processSearchText = searchBox.Text;
            RefreshProcesses();
        }
    }

    private void RefreshProcesses_Click(object sender, RoutedEventArgs e)
    {
        RefreshProcesses();
    }

    private void RunAsAdmin_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = Environment.ProcessPath,
                UseShellExecute = true,
                Verb = "runas"
            };
            Process.Start(startInfo);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Uygulama yönetici olarak baslatilamadi: {ex.Message}",
                "NEXUS", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void KillProcess_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: int processId })
        {
            return;
        }

        try
        {
            using var process = Process.GetProcessById(processId);
            process.Kill();
            RefreshProcesses();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Islem sonlandirilamadi: {ex.Message}",
                "NEXUS", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private string GetCpuString(Process proc)
    {
        try
        {
            // Try to get CPU usage
            return "%0"; // Simplified - real implementation would use PerformanceCounter
        }
        catch { return "%0"; }
    }

    private string GetRamString(Process proc)
    {
        try
        {
            var mem = proc.WorkingSet64;
            return $"{(mem / 1024 / 1024):F1} MB";
        }
        catch { return "0 MB"; }
    }

    private void OnTelegramMessage(string message)
    {
        Console.WriteLine($"Telegram mesaj: {message}");
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _refreshTimer?.Stop();
        _refreshTimer?.Dispose();
    }

    // Helper class for process data
    public class ProcessInfo
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Cpu { get; set; } = "%0";
        public string Ram { get; set; } = "0 MB";
        public float CpuValue { get; set; }
    }
}