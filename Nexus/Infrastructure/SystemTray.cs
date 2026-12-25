using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Nexus.Shared;

namespace Nexus.Infrastructure;

/// <summary>
/// Windows System Tray implementation
/// </summary>
public class SystemTray : IDisposable
{
    [DllImport("user32.dll")]
    private static extern bool LockWorkStation();

    private readonly NotifyIcon _notifyIcon;
    private readonly ConfigurationSettings _config;
    private readonly Action _onDefaultClick;
    private readonly Action _onDoubleClick;

    public event Action? Disposed;

    public SystemTray(ConfigurationSettings config, Action onDefaultClick, Action? onDoubleClick = null)
    {
        _config = config;
        _onDefaultClick = onDefaultClick;
        _onDoubleClick = onDoubleClick ?? (() => { });

        _notifyIcon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = $"{config.AppName} - Running",
            Visible = true,
            BalloonTipIcon = ToolTipIcon.Info
        };

        // Double-click opens main window
        _notifyIcon.DoubleClick += (s, e) => _onDefaultClick();

        // Context menu
        var menu = new ContextMenuStrip();
        var openItem = new ToolStripMenuItem("NEXUS'u Aç") { Tag = "open" };
        var dashboardItem = new ToolStripMenuItem("Dashboard") { Tag = "dashboard" };
        var telegramStatusItem = new ToolStripMenuItem($"Telegram: {(string.IsNullOrEmpty(config.TelegramBotToken) ? "Disconnected" : "Connected")}") { Tag = "telegram_status" };
        var lockItem = new ToolStripMenuItem("Bilgisayarı Kilitle") { Tag = "lock" };
        var sleepItem = new ToolStripMenuItem("Uyku Modu") { Tag = "sleep" };
        var restartItem = new ToolStripMenuItem("Yeniden Başlat") { Tag = "restart" };
        var shutdownItem = new ToolStripMenuItem("Bilgisayarı Kapat") { Tag = "shutdown" };
        var settingsItem = new ToolStripMenuItem("Ayarlar") { Tag = "settings" };
        var refreshItem = new ToolStripMenuItem("Telegram Bağlantısını Yenile") { Tag = "refresh" };
        var exitItem = new ToolStripMenuItem("Uygulamadan Çık") { Tag = "exit" };

        openItem.Click += (s, e) => _onDefaultClick();
        dashboardItem.Click += (s, e) => OnMenuItemClicked("dashboard");
        telegramStatusItem.Click += (s, e) => OnMenuItemClicked("telegram_status");
        lockItem.Click += (s, e) => OnMenuItemClicked("lock");
        sleepItem.Click += (s, e) => OnMenuItemClicked("sleep");
        restartItem.Click += (s, e) => OnMenuItemClicked("restart");
        shutdownItem.Click += (s, e) => OnMenuItemClicked("shutdown");
        settingsItem.Click += (s, e) => OnMenuItemClicked("settings");
        refreshItem.Click += (s, e) => OnMenuItemClicked("refresh");
        exitItem.Click += (s, e) => OnExit();

        menu.Items.AddRange(new ToolStripItem[]
        {
            openItem, dashboardItem, telegramStatusItem, new ToolStripSeparator(),
            lockItem, sleepItem, new ToolStripSeparator(),
            restartItem, shutdownItem, new ToolStripSeparator(),
            settingsItem, refreshItem, new ToolStripSeparator(),
            exitItem
        });
        _notifyIcon.ContextMenuStrip = menu;

        // Initial tooltip
        UpdateTooltip();
    }

    private void OnMenuItemClicked(string tag)
    {
        // Route to appropriate handler based on tag
        switch (tag)
        {
            case "open":
                _onDefaultClick();
                break;
            case "dashboard":
                _onDefaultClick?.Invoke();
                break;
            case "telegram_status":
                // Would show Telegram connection status
                break;
            case "lock":
                LockWorkStation();
                break;
            case "sleep":
                // SetSuspendState requires P/Invoke
                break;
            case "restart":
                // Would require elevation
                break;
            case "shutdown":
                // Would require elevation
                break;
            case "settings":
                _onDefaultClick?.Invoke();
                break;
            case "refresh":
                UpdateTooltip();
                break;
            case "exit":
                OnExit();
                break;
        }
    }

    private void UpdateTooltip()
    {
        _notifyIcon.Text = $"{_config.AppName} - {(string.IsNullOrEmpty(_config.TelegramBotToken) ? "Disconnected" : "Connected")}";
    }

    private void OnExit()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        Disposed?.Invoke();
        Environment.Exit(0);
    }

    public void ShowBalloonTip(string title, string message, ToolTipIcon icon = ToolTipIcon.Info)
    {
        _notifyIcon.ShowBalloonTip(3000, title, message, icon);
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            _notifyIcon?.Dispose();
        }
    }
}
