using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Nexus.Shared;

namespace Nexus.Desktop.Views;

public partial class TelegramSettingsView : UserControl
{
    private readonly ConfigurationSettings _config;
    private readonly TelegramService _telegram;

    public TelegramSettingsView(ConfigurationSettings config, TelegramService telegram)
    {
        InitializeComponent();
        _config = config;
        _telegram = telegram;
        TokenBox.Password = config.TelegramBotToken;
        UserIdsBox.Text = config.AllowedUserIds;
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        StatusText.Text = _telegram.IsConnected
            ? "●  Bağlı"
            : string.IsNullOrWhiteSpace(_config.TelegramBotToken)
                ? "●  Bot anahtarı bekliyor"
                : "●  Bağlantı bekliyor";
        StatusText.Foreground = _telegram.IsConnected
            ? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(112, 214, 165))
            : new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(119, 124, 141));
    }

    private async void Test_Click(object sender, RoutedEventArgs e)
    {
        ApplyFields();
        StatusText.Text = "Bağlantı test ediliyor...";
        var result = await _telegram.TestConnectionAsync();
        StatusText.Text = result.Success ? $"●  Bağlı — @{result.Message.Trim('@')}" : $"●  Hata — {result.Message}";
        UpdateStatus();
    }

    private async void SendTest_Click(object sender, RoutedEventArgs e)
    {
        ApplyFields();
        var result = await _telegram.SendTestMessageAsync();
        StatusText.Text = result.Success ? $"●  {result.Message}" : $"●  Hata — {result.Message}";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!ValidateFields()) return;
        ApplyFields();
        _config.SaveToFile("config.json");
        _config.SaveToEnv(".env");
        _telegram.Configure(_config);
        StatusText.Text = "●  Kaydedildi";
        MessageBox.Show("Telegram ayarları kaydedildi.", "NEXUS", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private bool ValidateFields()
    {
        var ids = UserIdsBox.Text.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToArray();
        if (ids.Any(id => !long.TryParse(id, out _)))
        {
            MessageBox.Show("Kullanıcı ID'leri virgülle ayrılmış sayılar olmalıdır.", "NEXUS", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        return true;
    }

    private void ApplyFields()
    {
        _config.TelegramBotToken = TokenBox.Password.Trim();
        _config.AllowedUserIds = string.Join(",", UserIdsBox.Text.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()));
        _telegram.Configure(_config);
    }

    private void ToggleToken_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show("Güvenlik nedeniyle anahtar yalnızca maskeli alan içinde düzenlenebilir.", "NEXUS",
            MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void Help_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show("Telegram’da @userinfobot hesabına /start gönderin. Bot size Telegram kullanıcı ID'nizi verecektir.", "NEXUS");
    }
}
