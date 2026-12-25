using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using Nexus.Shared;

namespace Nexus.Desktop.Views;

public partial class FeatureView : UserControl
{
    [DllImport("user32.dll")] private static extern bool LockWorkStation();
    [DllImport("PowrProf.dll", SetLastError = true)] private static extern bool SetSuspendState(bool hibernate, bool forceCritical, bool disableWakeEvent);

    private readonly ConfigurationSettings _config;
    private readonly string _feature;

    public FeatureView(string feature, ConfigurationSettings config)
    {
        InitializeComponent();
        _feature = feature;
        _config = config;
        ConfigureFeature();
    }

    private void ConfigureFeature()
    {
        switch (_feature)
        {
            case "Medya Kontrolu":
                TitleText.Text = "Medya";
                SubtitleText.Text = "Ses ve medya kontrolları";
                AddCard("Ses Ayarları", "Windows ses panelini aç", "Ayarları aç", () => OpenUri("ms-settings:sound"));
                AddCard("Ses Seviyesini Artır", "Sistem sesini artır", "Ses +", () => SendMediaKey(175));
                AddCard("Ses Seviyesini Azalt", "Sistem sesini azalt", "Ses -", () => SendMediaKey(174));
                break;
            case "Ses Kontrolu":
                TitleText.Text = "Oturum";
                SubtitleText.Text = "Oturum ve güç işlemleri";
                AddCard("Ekranı Kilitle", "Oturumu güvenle kilitle", "Kilitle", () => LockWorkStation());
                AddCard("Uyku Modu", "Bilgisayarı uykuya geçir", "Uykuya geçir", () => { SetSuspendState(false, false, false); });
                AddCard("Yeniden Başlat", "Yeniden başlatma işlemini yönetici komutuyla başlat", "Yeniden başlat", () => ConfirmAndRun("shutdown", "/r /t 5"));
                AddCard("Kapat", "Kapatma işlemini 5 saniye gecikmeyle başlat", "Kapat", () => ConfirmAndRun("shutdown", "/s /t 5"));
                break;
            case "Sistem Izleme":
                TitleText.Text = "Sistem İzleme";
                SubtitleText.Text = "Donanım ve görev yöneticisi";
                AddCard("Görev Yöneticisi", "Windows görev yöneticisini aç", "Aç", () => Run("taskmgr.exe"));
                AddCard("Kaynak İzleyici", "Aktif kaynakları görüntüle", "Aç", () => Run("resmon.exe"));
                AddCard("Bilgi Merkezi", "Sistem bilgilerini görüntüle", "Aç", () => Run("msinfo32.exe"));
                break;
            case "Dosya Yonetimi":
                TitleText.Text = "Dosyalar";
                SubtitleText.Text = "Hızlı klasör ve dosya işlemleri";
                AddCard("İndirilenler", "İndirilenler klasörünü aç", "Aç", () => OpenUri(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + "\\Downloads"));
                AddCard("Belgeler", "Belgeler klasörünü aç", "Aç", () => OpenUri(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)));
                AddCard("Masaüstü", "Masaüstü klasörünü aç", "Aç", () => OpenUri(Environment.GetFolderPath(Environment.SpecialFolder.Desktop)));
                break;
            case "Windows Ayarlari":
                TitleText.Text = "Ayarlar";
                SubtitleText.Text = "Windows ayarlarını hızlıca aç";
                AddCard("Sistem", "Ekran, bildirim ve güç", "Aç", () => OpenUri("ms-settings:system"));
                AddCard("Ağ", "Wi-Fi ve internet", "Aç", () => OpenUri("ms-settings:network"));
                AddCard("Bluetooth", "Cihaz eşleme", "Aç", () => OpenUri("ms-settings:bluetooth"));
                AddCard("Güncelleme", "Windows Update", "Aç", () => OpenUri("ms-settings:windowsupdate"));
                AddCard("Gizlilik", "İzinler ve gizlilik", "Aç", () => OpenUri("ms-settings:privacy"));
                AddCard("Uygulamalar", "Yüklü uygulamalar", "Aç", () => OpenUri("ms-settings:appsfeatures"));
                break;
            case "Loglar":
                TitleText.Text = "Günlükler";
                SubtitleText.Text = "Uygulama günlükleri";
                AddCard("NEXUS Günlüğü", "Log dosyasını aç", "Aç", () =>
                {
                    Directory.CreateDirectory("logs");
                    var path = Path.GetFullPath(_config.LogFilePath);
                    Directory.CreateDirectory(Path.GetDirectoryName(path) ?? "logs");
                    if (!File.Exists(path)) File.WriteAllText(path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} - NEXUS başlatıldı{Environment.NewLine}");
                    OpenUri(path);
                });
                AddCard("Windows Olay Görüntüleyicisi", "Windows sistem günlükleri", "Aç", () => Run("eventvwr.msc"));
                break;
            case "Telegram Ayarlari":
                TitleText.Text = "Telegram";
                SubtitleText.Text = "Bot bağlantı bilgilerini düzenle";
                AddCard("Bot Anahtarı", "config.json dosyasını aç", "Aç", () =>
                {
                    if (!File.Exists("config.json")) _config.SaveToFile("config.json");
                    OpenUri(Path.GetFullPath("config.json"));
                });
                AddCard("Bağlantı Durumu", string.IsNullOrEmpty(_config.TelegramBotToken) ? "Bağlantı bekliyor" : "Anahtar yapılandırılmış", "Kontrol et", () =>
                    MessageBox.Show(string.IsNullOrEmpty(_config.TelegramBotToken) ? "Telegram bot anahtarı tanımlı değil." : "Telegram bot anahtarı yapılandırılmış.",
                        "NEXUS"));
                break;
        }
    }

    private void AddCard(string title, string description, string actionText, Action action)
    {
        var card = new Border
        {
            Margin = new Thickness(7),
            Padding = new Thickness(20),
            CornerRadius = new CornerRadius(18),
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(26, 28, 36)),
            BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(32, 255, 255, 255)),
            BorderThickness = new Thickness(1)
        };
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock { Text = title, FontSize = 16, FontWeight = FontWeights.SemiBold, Foreground = System.Windows.Media.Brushes.White });
        panel.Children.Add(new TextBlock
        {
            Text = description,
            FontSize = 12,
            Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(119, 124, 141)),
            Margin = new Thickness(0, 8, 0, 16)
        });
        var button = new Button { Content = actionText, Style = (Style)FindResource("GlassButtonStyle"), Height = 40 };
        button.Click += (s, e) =>
        {
            try { action(); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "NEXUS", MessageBoxButton.OK, MessageBoxImage.Warning); }
        };
        panel.Children.Add(button);
        card.Child = panel;
        ActionCards.Items.Add(card);
    }

    private void ConfirmAndRun(string fileName, string arguments)
    {
        var result = MessageBox.Show("Bu işlem hemen uygulanabilir. Devam etmek istiyor musunuz?", "NEXUS",
            MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (result == MessageBoxResult.Yes)
            RunElevated(fileName, arguments);
    }

    private static void RunElevated(string fileName, string arguments)
    {
        Process.Start(new ProcessStartInfo(fileName, arguments) { UseShellExecute = true, Verb = "runas" });
    }

    private static void Run(string fileName) => Process.Start(new ProcessStartInfo(fileName) { UseShellExecute = true });
    private static void OpenUri(string uri) => Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

    private static void SendMediaKey(byte vk)
    {
        keybd_event(vk, 0, 1, UIntPtr.Zero);
        keybd_event(vk, 0, 3, UIntPtr.Zero);
    }
}
