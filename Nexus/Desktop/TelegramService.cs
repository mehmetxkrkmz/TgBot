using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Nexus.Shared;

namespace Nexus.Desktop;

public sealed class TelegramService : IDisposable
{
    [DllImport("user32.dll")] private static extern bool LockWorkStation();
    [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
    [DllImport("PowrProf.dll", SetLastError = true)] private static extern bool SetSuspendState(bool hibernate, bool forceCritical, bool disableWakeEvent);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetDiskFreeSpaceEx(string directoryName, out ulong freeBytesAvailable, out ulong totalBytes, out ulong totalFreeBytes);
    [DllImport("kernel32.dll")] private static extern bool GetPhysicallyInstalledSystemMemory(out ulong totalKilobytes);

    private readonly HttpClient _http = new();
    private readonly Dictionary<string, DateTime> _pendingConfirmations = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTime> _rateLimits = new(StringComparer.OrdinalIgnoreCase);
    private ConfigurationSettings _config;
    private CancellationTokenSource? _pollingCancellation;
    private Task? _pollingTask;
    private long _lastUpdateId;

    public event Action<string>? UpdateReceived;
    public event Action<string>? ConnectionStatusChanged;
    public event Action<string>? MessageReceived;

    public bool IsConnected { get; private set; }

    public TelegramService() : this(new ConfigurationSettings()) { }

    public TelegramService(ConfigurationSettings config)
    {
        _config = config;
        if (!string.IsNullOrWhiteSpace(config.TelegramBotToken))
            Start();
    }

    public void Configure(ConfigurationSettings config)
    {
        StopPolling();
        _config = config;
        IsConnected = false;
        _lastUpdateId = 0;
        if (!string.IsNullOrWhiteSpace(config.TelegramBotToken))
            Start();
    }

    public async Task<(bool Success, string Message)> TestConnectionAsync()
    {
        if (string.IsNullOrWhiteSpace(_config.TelegramBotToken))
            return (false, "Bot anahtarı tanımlı değil.");
        try
        {
            using var response = await TelegramGetAsync("getMe");
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var root = document.RootElement;
            if (root.TryGetProperty("ok", out var ok) && ok.GetBoolean())
            {
                var username = root.GetProperty("result").GetProperty("username").GetString();
                IsConnected = true;
                ConnectionStatusChanged?.Invoke("Connected");
                return (true, $"@{username}");
            }
            return (false, "Telegram bot anahtarı doğrulanamadı.");
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    public async Task<(bool Success, string Message)> SendTestMessageAsync()
    {
        var userId = FirstAllowedUser();
        if (string.IsNullOrEmpty(userId))
            return (false, "Test mesajı için en az bir Telegram kullanıcı ID girin.");
        var sent = await SendTextAsync(userId,
            "NEXUS PC Control\nBağlantı testi başarılı.\nKomutlar için /start gönderin.");
        return sent ? (true, "Test mesajı gönderildi.") : (false, "Telegram test mesajı gönderilemedi.");
    }

    private void Start()
    {
        StopPolling();
        _pollingCancellation = new CancellationTokenSource();
        _pollingTask = Task.Run(() => PollUpdatesAsync(_pollingCancellation.Token));
    }

    private async Task PollUpdatesAsync(CancellationToken cancellationToken)
    {
        await Task.Delay(500, cancellationToken);
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var offset = _lastUpdateId > 0 ? _lastUpdateId + 1 : 0;
                using var response = await _http.GetAsync(
                    $"https://api.telegram.org/bot{_config.TelegramBotToken}/getUpdates?timeout=20&offset={offset}",
                    cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    IsConnected = false;
                    continue;
                }

                using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
                var root = document.RootElement;
                if (!root.TryGetProperty("ok", out var ok) || !ok.GetBoolean())
                {
                    IsConnected = false;
                    continue;
                }

                IsConnected = true;
                if (root.TryGetProperty("result", out var updates))
                {
                    foreach (var update in updates.EnumerateArray())
                    {
                        _lastUpdateId = update.GetProperty("update_id").GetInt64();
                        await HandleUpdateAsync(update);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                IsConnected = false;
                await Task.Delay(5000, cancellationToken);
            }
        }
    }

    private async Task HandleUpdateAsync(JsonElement update)
    {
        if (update.TryGetProperty("callback_query", out var callback))
            await HandleCallbackAsync(callback);

        if (!update.TryGetProperty("message", out var message)) return;
        var chatId = message.GetProperty("chat").GetProperty("id").ToString();
        var userId = message.TryGetProperty("from", out var from) && from.TryGetProperty("id", out var id)
            ? id.ToString()
            : "";
        if (!IsAllowedUser(userId))
        {
            await SendTextAsync(chatId, "Yetkisiz kullanıcı. Bu bot sizin hesabınıza bağlı değil.");
            return;
        }

        var text = message.TryGetProperty("text", out var textElement)
            ? textElement.GetString()?.Trim() ?? ""
            : "";
        MessageReceived?.Invoke(text);
        UpdateReceived?.Invoke(text);
        await HandleCommandAsync(chatId, text);
    }

    private async Task HandleCallbackAsync(JsonElement callback)
    {
        if (!callback.TryGetProperty("message", out var message)) return;
        var chatId = message.GetProperty("chat").GetProperty("id").ToString();
        var data = callback.TryGetProperty("data", out var dataElement) ? dataElement.GetString() ?? "" : "";
        await HandleCommandAsync(chatId, data);
    }

    private async Task HandleCommandAsync(string chatId, string text)
    {
        var commandLine = text.Trim();
        var lower = commandLine.ToLowerInvariant();
        var parts = lower.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        var command = parts.Length > 0 ? parts[0] : "";
        var argument = parts.Length > 1 ? parts[1].Trim() : "";

        if (!IsWithinRateLimit(chatId, command))
        {
            await SendTextAsync(chatId, "Çok hızlı komut gönderiyorsunuz. Birkaç saniye bekleyin.");
            return;
        }

        var response = command switch
        {
            "/start" or "/help" or "help" => HelpText(),
            "/status" or "status" => GetStatusText(),
            "/ip" or "ip" => GetNetworkText(),
            "/lock" or "lock" => LockAndRespond(),
            "/sleep" or "sleep" => SleepAndRespond(),
            "/volumeup" or "volup" => MediaKeyAndRespond(175, "Ses artırıldı."),
            "/volumedown" or "voldown" => MediaKeyAndRespond(174, "Ses azaltıldı."),
            "/mute" or "mute" => MediaKeyAndRespond(173, "Ses durumu değiştirildi."),
            "/play" or "/pause" or "play" or "pause" => MediaKeyAndRespond(179, "Medya oynatma durumu değiştirildi."),
            "/next" or "next" => MediaKeyAndRespond(176, "Sonraki medya."),
            "/previous" or "prev" => MediaKeyAndRespond(177, "Önceki medya."),
            "/processes" or "/tasklist" or "processes" => GetProcessText(),
            "/kill" or "kill" => KillProcessAndRespond(argument),
            "/open" or "open" => OpenAndRespond(argument),
            "/restart" or "restart" => CreateConfirmation(chatId, "restart", "Bilgisayarı yeniden başlatmak için /confirm restart komutunu gönderin."),
            "/shutdown" or "shutdown" => CreateConfirmation(chatId, "shutdown", "Bilgisayarı kapatmak için /confirm shutdown komutunu gönderin."),
            "/confirm" or "confirm" => ConfirmAndRespond(chatId, argument),
            "/cancel" or "cancel" => CancelAndRespond(chatId),
            "/screenshot" or "screenshot" => "Ekran görüntüsü komutu Windows masaüstü tuşuna istek gönderebilir: bu sürümde güvenlik nedeniyle manuel ekran paylaşımı önerilir.",
            "/notify" or "notify" => NotifyAndRespond(argument),
            "/uptime" or "uptime" => $"Çalışma süresi: {GetUptime()}",
            "/disk" or "disk" => GetDiskText(),
            "/battery" or "battery" => "Pille ilgili değerler bu sürümde Windows durumundan okunuyor.",
            "/refresh" or "refresh" => "Sistem verileri yenilendi.",
            "/menu" or "menu" => HelpText(),
            _ => $"Bilinmeyen komut: {text}\nKomut listesi için /help."
        };

        await SendTextAsync(chatId, response);
    }

    private bool IsWithinRateLimit(string chatId, string command)
    {
        var now = DateTime.UtcNow;
        var key = $"{chatId}:{command}";
        if (_rateLimits.TryGetValue(key, out var previous) && (now - previous).TotalSeconds < 1)
            return false;
        _rateLimits[key] = now;
        return true;
    }

    private static string HelpText() => """
NEXUS PC CONTROL

Sistem
/status - CPU, RAM, disk
/uptime - Çalışma süresi
/disk - Disk kapasitesi
/ip - Ağ adresleri

Oturum
/lock - Ekranı kilitle
/sleep - Uyku modu
/restart - Yeniden başlat
/shutdown - Bilgisayarı kapat

Medya
/volumeup /volumedown
/mute
/play /next /previous

Yönetim
/processes - İşlem listesi
/kill <PID veya isim>
/open taskmgr|settings|downloads|documents|desktop|browser
/notify <mesaj>
/refresh

Güvenlik
/confirm restart veya /confirm shutdown
/cancel
""";

    private static string LockAndRespond()
    {
        LockWorkStation();
        return "Ekran kilitlendi.";
    }

    private static string SleepAndRespond()
    {
        SetSuspendState(false, false, false);
        return "Uyku modu başlatıldı.";
    }

    private static string MediaKeyAndRespond(byte key, string message)
    {
        keybd_event(key, 0, 1, UIntPtr.Zero);
        keybd_event(key, 0, 3, UIntPtr.Zero);
        return message;
    }

    private string CreateConfirmation(string chatId, string operation, string message)
    {
        _pendingConfirmations[$"{chatId}:{operation}"] = DateTime.UtcNow.AddMinutes(2);
        return message;
    }

    private string ConfirmAndRespond(string chatId, string argument)
    {
        if (string.IsNullOrWhiteSpace(argument))
            return "Kullanım: /confirm restart veya /confirm shutdown";
        var operation = argument.Trim();
        var key = $"{chatId}:{operation}";
        if (!_pendingConfirmations.TryGetValue(key, out var expires) || expires < DateTime.UtcNow)
            return "Bekleyen onay bulunamadı veya süresi doldu.";
        _pendingConfirmations.Remove(key);

        if (operation.Equals("restart", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                Process.Start(new ProcessStartInfo("shutdown", "/r /t 5") { UseShellExecute = true, Verb = "runas" });
                return "Yeniden başlatma işlemi 5 saniye gecikmeyle başlatıldı.";
            }
            catch (Exception ex) { return $"Yeniden başlatma başlatılamadı: {ex.Message}"; }
        }
        if (operation.Equals("shutdown", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                Process.Start(new ProcessStartInfo("shutdown", "/s /t 5") { UseShellExecute = true, Verb = "runas" });
                return "Kapatma işlemi 5 saniye gecikmeyle başlatıldı.";
            }
            catch (Exception ex) { return $"Kapatma işlemi başlatılamadı: {ex.Message}"; }
        }
        return "Geçersiz işlem.";
    }

    private string CancelAndRespond(string chatId)
    {
        var removed = _pendingConfirmations.Keys.Where(k => k.StartsWith(chatId + ":", StringComparison.Ordinal)).ToList();
        foreach (var key in removed) _pendingConfirmations.Remove(key);
        return removed.Count > 0 ? "Bekleyen işlem iptal edildi." : "İptal edilecek işlem bulunamadı.";
    }

    private static string GetUptime()
    {
        var uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);
        return $"{(int)uptime.TotalHours} sa {uptime.Minutes} dk";
    }

    private static string GetStatusText()
    {
        var drive = DriveInfo.GetDrives().FirstOrDefault(d => d.IsReady && d.Name == Path.GetPathRoot(Environment.SystemDirectory));
        var disk = drive is null ? "Veri alınamadı" : $"{100 - (double)drive.AvailableFreeSpace / drive.TotalSize * 100:F1}%";
        var memory = GetMemoryStatus();
        return $"NEXUS DURUMU\n" +
               $"Bilgisayar: {Environment.MachineName}\n" +
               $"İşletim sistemi: {Environment.OSVersion}\n" +
               $"Çalışan işlem: {Process.GetProcesses().Length}\n" +
               $"RAM kurulu: {memory.TotalGb:F1} GB\n" +
               $"Disk kullanım: %{disk.TrimEnd('%')}\n" +
               $"Çalışma süresi: {GetUptime()}";
    }

    private static string GetDiskText()
    {
        var result = new StringBuilder("DISK DURUMU");
        foreach (var drive in DriveInfo.GetDrives().Where(d => d.IsReady))
        {
            var used = (double)(drive.TotalSize - drive.AvailableFreeSpace) / drive.TotalSize * 100;
            result.Append($"\n{drive.Name} %{used:F1} dolu - {drive.AvailableFreeSpace / 1073741824:F1} GB boş");
        }
        return result.ToString();
    }

    private static string GetNetworkText()
    {
        var addresses = NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up)
            .SelectMany(n => n.GetIPProperties().UnicastAddresses)
            .Select(a => a.Address)
            .Where(a => a.AddressFamily == AddressFamily.InterNetwork)
            .Select(a => a.ToString())
            .Distinct()
            .ToArray();
        return addresses.Length > 0 ? $"Yerel IP\n{string.Join("\n", addresses)}" : "Ağ adresi bulunamadı.";
    }

    private static string GetProcessText()
    {
        var processes = Process.GetProcesses()
            .Select(p => { try { return new { p.Id, p.ProcessName, Memory = p.WorkingSet64 }; } catch { return null; } })
            .Where(p => p is not null)
            .OrderByDescending(p => p!.Memory)
            .Take(15);
        var lines = processes.Select(p => $"{p!.ProcessName} | PID {p.Id} | {p.Memory / 1048576:F0} MB");
        return "EN YÜKSEK BELLEK KULLANIMI\n" + string.Join("\n", lines);
    }

    private static string KillProcessAndRespond(string argument)
    {
        if (string.IsNullOrWhiteSpace(argument))
            return "Kullanım: /kill <PID veya işlem adı>";
        var killed = 0;
        try
        {
            if (int.TryParse(argument, out var pid))
            {
                try { Process.GetProcessById(pid).Kill(); killed++; } catch { }
            }
            else
            {
                foreach (var process in Process.GetProcessesByName(argument))
                {
                    try { process.Kill(); killed++; } catch { }
                }
            }
        }
        catch (Exception ex) { return $"İşlem sonlandırılamadı: {ex.Message}"; }
        return killed > 0 ? $"{killed} işlem sonlandırıldı." : "Eşleşen işlem bulunamadı.";
    }

    private static string OpenAndRespond(string argument)
    {
        if (string.IsNullOrWhiteSpace(argument))
            return "Kullanım: /open taskmgr|settings|downloads|documents|desktop|browser";
        string? target = argument switch
        {
            "taskmgr" => "taskmgr.exe",
            "settings" => "ms-settings:",
            "downloads" => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + "\\Downloads",
            "documents" => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "desktop" => Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            "browser" => "https://www.google.com",
            "calculator" => "calc.exe",
            "control" => "control.exe",
            "explorer" => "explorer.exe",
            _ => null
        };
        if (target is null) return "Geçersiz hedef.";
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            return $"{argument} açıldı.";
        }
        catch (Exception ex) { return $"Açılamadı: {ex.Message}"; }
    }

    private string NotifyAndRespond(string argument)
    {
        if (string.IsNullOrWhiteSpace(argument)) return "Kullanım: /notify <mesaj>";
        _ = SendDesktopNotificationAsync(argument);
        return "Masaüstü bildirimi gönderildi.";
    }

    private static Task SendDesktopNotificationAsync(string message)
    {
        return Task.Run(() =>
        {
            Process.Start(new ProcessStartInfo("powershell.exe",
                $"-NoProfile -Command \"[Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType = WindowsRuntime] | Out-Null; [Windows.Data.Xml.Dom.XmlDocument, Windows.Data.Xml.Dom.XmlDocument, ContentType = WindowsRuntime] | Out-Null; $xml = [Windows.UI.Notifications.ToastNotificationManager]::GetTemplateContent([Windows.UI.Notifications.ToastTemplateType]::ToastText02); $nodes = $xml.GetElementsByTagName('text'); $nodes.Item(0).InnerText='NEXUS'; $nodes.Item(1).InnerText='{message.Replace("'", "''")}'; $toast=[Windows.UI.Notifications.ToastNotification]::new($xml); [Windows.UI.Notifications.ToastNotificationManager]::CreateToastNotifier('NEXUS').Show($toast)\"")
            { UseShellExecute = false, CreateNoWindow = true });
        });
    }

    private static (double TotalGb, double UsedGb) GetMemoryStatus()
    {
        var total = 0ul;
        GetPhysicallyInstalledSystemMemory(out total);
        return (total / 1048576.0, 0);
    }

    private string? FirstAllowedUser()
    {
        return _config.AllowedUserIds.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim())
            .FirstOrDefault();
    }

    private bool IsAllowedUser(string userId)
    {
        if (string.IsNullOrWhiteSpace(_config.AllowedUserIds)) return true;
        var allowed = _config.AllowedUserIds.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim());
        return allowed.Contains(userId);
    }

    private async Task<HttpResponseMessage> TelegramGetAsync(string method)
    {
        return await _http.GetAsync($"https://api.telegram.org/bot{_config.TelegramBotToken}/{method}");
    }

    private async Task<bool> SendTextAsync(string chatId, string text)
    {
        try
        {
            var payload = JsonSerializer.Serialize(new
            {
                chat_id = chatId,
                text,
                parse_mode = "Markdown"
            });
            using var response = await _http.PostAsync(
                $"https://api.telegram.org/bot{_config.TelegramBotToken}/sendMessage",
                new StringContent(payload, Encoding.UTF8, "application/json"));
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    private void StopPolling()
    {
        _pollingCancellation?.Cancel();
        _pollingCancellation?.Dispose();
        _pollingCancellation = null;
    }

    public void Dispose()
    {
        StopPolling();
        _http.Dispose();
    }
}
