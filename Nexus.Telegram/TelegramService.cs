using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Nexus.Shared;

namespace Nexus.Telegram;

/// <summary>
/// Telegram bot service for remote control
/// </summary>
public class TelegramService : IDisposable
{
    private readonly TelegramBotClient _botClient;
    private readonly ConfigurationSettings _config;
    private readonly CancellationTokenSource _cts;
    private readonly Func<Update, CancellationToken, Task> _handleUpdate;
    private readonly Action<string> _onLog;
    private bool _isRunning;

    public event Action<Update>? UpdateReceived;
    public event Action<string>? ConnectionStatusChanged;
    public event Action<string>? MessageReceived;

    public bool IsConnected => _botClient is not null && _isRunning;

    // Confirmation tracking for dangerous operations
    private readonly Dictionary<long, OperationConfirmation> _pendingConfirmations = new();

    public TelegramService(ConfigurationSettings config, Action<string> onLog)
    {
        _config = config;
        _onLog = onLog;
        _cts = new CancellationTokenSource();

        if (!string.IsNullOrEmpty(config.TelegramBotToken))
        {
            _botClient = new TelegramBotClient(config.TelegramBotToken);
            _handleUpdate = HandleUpdateAsync;
        }
        else
        {
            _botClient = null!;
            _handleUpdate = _ = Task.FromResult(0);
        }
    }

    public async Task StartAsync()
    {
        if (_botClient is null || _isRunning) return;

        try
        {
            await _botClient.SetWebhookAsync("");
            _isRunning = true;
            ConnectionStatusChanged?.Invoke("Connected");

            _onLog("🤖 Telegram bot başlatıldı");

            // Start receiving updates
            var receiverOptions = new ReceiverOptions
            {
                AllowedUpdates = { UpdateType.Message, UpdateType.CallbackQuery }
            };

            _botClient.StartReceiving(
                _handleUpdate,
                receiverOptions,
                _cts.Token
            );

            _onLog("✅ Telegram updates alınıyor...");
        }
        catch (Exception ex)
        {
            _onLog($"❌ Telegram başlatma hatası: {ex.Message}");
            ConnectionStatusChanged?.Invoke($"Error: {ex.Message}");
        }
    }

    public async Task StopAsync()
    {
        if (!_isRunning) return;

        _isRunning = false;
        _cts.Cancel();

        try
        {
            _botClient?.StopReceiving();
            ConnectionStatusChanged?.Invoke("Disconnected");
            _onLog("📴 Telegram bot durduruldu");
        }
        catch (Exception ex)
        {
            _onLog($"❌ Telegram durdurma hatası: {ex.Message}");
        }
    }

    private async Task HandleUpdateAsync(Update update, CancellationToken cancellationToken)
    {
        try
        {
            UpdateReceived?.Invoke(update);
            MessageReceived?.Invoke(update.ToString());

            if (update.Message is { } message)
            {
                await HandleMessageAsync(message, cancellationToken);
            }
            else if (update.CallbackQuery is { } callbackQuery)
            {
                await HandleCallbackQueryAsync(callbackQuery, cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _onLog($"❌ Update handler hatası: {ex.Message}");
        }
    }

    private async Task HandleMessageAsync(Message message, CancellationToken cancellationToken)
    {
        var userId = message.From?.Id ?? 0;
        var text = message.Text ?? string.Empty;

        // Check if user is allowed
        if (!IsAllowedUser(userId))
        {
            await _botClient!.SendTextMessageAsync(
                chatId: message.Chat.Id,
                text: "❌ Yetkili kullanıcı değil. Erişim reddedildi."
            );
            return;
        }

        _onLog($"💬 Mesaj alındı: {text} (Kullanıcı: {userId})");

        // Parse commands
        var lowerText = text.ToLowerInvariant();

        if (lowerText.StartsWith("/"))
        {
            await HandleCommandAsync(message, lowerText, userId);
            return;
        }

        // Handle inline queries and other message types
        await _botClient!.SendTextMessageAsync(
            chatId: message.Chat.Id,
            text: $"📥 Mesaj alındı: {text.Substring(0, Math.Min(50, text.Length))}..."
        );
    }

    private async Task HandleCallbackQueryAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
    {
        var userId = callbackQuery.From?.Id ?? 0;
        var data = callbackQuery.Data ?? string.Empty;

        if (!IsAllowedUser(userId)) return;

        _onLog($"🔘 Callback: {data} (Kullanıcı: {userId})");

        // Handle confirmation callbacks
        if (data.StartsWith("confirm:"))
        {
            var parts = data.Split(':', 2);
            var opType = parts[1];
            var pending = _pendingConfirmations.FirstOrDefault(kvp => kvp.Value.Type == opType && kvp.Value.UserId == userId);

            if (pending.Value != null)
            {
                await pending.Value.CompletedTask(true);
                _pendingConfirmations.Remove(pending.Key);
            }
            return;
        }
        else if (data.StartsWith("cancel:"))
        {
            var opType = data.Substring(7);
            var pending = _pendingConfirmations.FirstOrDefault(kvp => kvp.Value.Type == opType && kvp.Value.UserId == userId);

            if (pending.Value != null)
            {
                await pending.Value.CompletedTask(false);
                _pendingConfirmations.Remove(pending.Key);
            }
            return;
        }

        switch (data)
        {
            case "dashboard":
                await _botClient!.SendTextMessageAsync(
                    chatId: callbackQuery.Message?.Chat.Id ?? "",
                    text: "🏠 Dashboard komutu alındı"
                );
                break;
            case "lock":
                // Request confirmation before locking
                var lockMsg = await _botClient!.SendTextMessageAsync(
                    chatId: callbackQuery.Message?.Chat.Id ?? "",
                    text: "🔒 Bilgisayarı kilitlemek istediğinize emin misiniz?\n\n" +
                          "✅ /confirmlock komutunu göndererek kilitlemeyi onaylayın.\n" +
                          "❌ /cancellock komutuyla iptal edebilirsiniz.",
                    parseMode: Telegram.Bot.Types.Enums.ParseMode.Markdown
                );

                // Store confirmation pending
                _pendingConfirmations[callbackQuery.Id] = new OperationConfirmation
                {
                    Type = "lock",
                    UserId = userId,
                    ChatId = callbackQuery.Message?.Chat.Id ?? "",
                    MessageId = lockMsg.MessageId,
                    BotClient = _botClient,
                    CompletedTask = (task, approved) =>
                    {
                        // This will be triggered by the callback query
                        return Task.CompletedTask;
                    }
                };
                break;
            case "restart":
                // Request confirmation before restart
                var restartMsg = await _botClient!.SendTextMessageAsync(
                    chatId: callbackQuery.Message?.Chat.Id ?? "",
                    text: "⚠️ Bilgisayarı yeniden başlatmak istediğinize emin misiniz?\n\n" +
                          "✅ /confirmrestart komutunu göndererek yeniden başlatmayi onaylayın.\n" +
                          "❌ /cancelrestart komutuyla iptal edebilirsiniz.",
                    parseMode: Telegram.Bot.Types.Enums.ParseMode.Markdown
                );

                _pendingConfirmations[callbackQuery.Id] = new OperationConfirmation
                {
                    Type = "restart",
                    UserId = userId,
                    ChatId = callbackQuery.Message?.Chat.Id ?? "",
                    MessageId = restartMsg.MessageId,
                    BotClient = _botClient,
                    CompletedTask = (task, approved) =>
                    {
                        return Task.CompletedTask;
                    }
                };
                break;
            case "shutdown":
                // Request confirmation before shutdown
                var shutdownMsg = await _botClient!.SendTextMessageAsync(
                    chatId: callbackQuery.Message?.Chat.Id ?? "",
                    text: "⏻ Bilgisayarı kapatmak istediğinize emin misiniz?\n\n" +
                          "✅ /confirmshutdown komutunu göndererek kapatmayı onaylayın.\n" +
                          "❌ /cancelshutdown komutuyla iptal edebilirsiniz.\n\n" +
                          "⚠️ Uyarı: Kapatma işlemi 10 saniye gecikme ile gerçekleştirilir.",
                    parseMode: Telegram.Bot.Types.Enums.ParseMode.Markdown
                );

                _pendingConfirmations[callbackQuery.Id] = new OperationConfirmation
                {
                    Type = "shutdown",
                    UserId = userId,
                    ChatId = callbackQuery.Message?.Chat.Id ?? "",
                    MessageId = shutdownMsg.MessageId,
                    BotClient = _botClient,
                    CompletedTask = (task, approved) =>
                    {
                        return Task.CompletedTask;
                    }
                };
                break;
            default:
                await _botClient!.SendTextMessageAsync(
                    chatId: callbackQuery.Message?.Chat.Id ?? "",
                    text: $"🔘 Callback işlendi: {data}"
                );
                break;
        }
    }

    private async Task HandleCommandAsync(Message message, string command, long userId)
    {
        // Response sender
        async Task SendResponse(string text)
        {
            await _botClient!.SendTextMessageAsync(
                chatId: message.Chat.Id,
                text: text
            );
        }

        // Confirmation handlers
        async Task HandleConfirmation(Message msg, string cmd, long uid)
        {
            switch (cmd)
            {
                case "/confirmlock":
                    // User confirmed lock
                    LockWorkStation();
                    await SendResponse("🔒 Bilgisayar kilitlendi - Onaylandı");
                    // Remove pending confirmation
                    _pendingConfirmations.Remove(msg.From?.Id ?? 0);
                    break;
                case "/cancellock":
                    await SendResponse("❌ Kilitleme işlemi iptal edildi");
                    _pendingConfirmations.Remove(msg.From?.Id ?? 0);
                    break;
                case "/confirmrestart":
                    // User confirmed restart - would need admin privileges
                    await SendResponse("⚠️ Yeniden başlatma onaylandı (yönetici hakları gerektirir)");
                    _pendingConfirmations.Remove(msg.From?.Id ?? 0);
                    break;
                case "/cancelrestart":
                    await SendResponse("❌ Yeniden başlatma iptal edildi");
                    _pendingConfirmations.Remove(msg.From?.Id ?? 0);
                    break;
                case "/confirmshutdown":
                    // User confirmed shutdown with countdown
                    await SendResponse("⏻ Kapatma işlemi 10 saniye gecikmeyle başlıyor...");
                    // Start countdown and shutdown
                    _ = ShutdownWithCountdownAsync();
                    _pendingConfirmations.Remove(msg.From?.Id ?? 0);
                    break;
                case "/cancelshutdown":
                    await SendResponse("❌ Kapatma işlemi iptal edildi");
                    _pendingConfirmations.Remove(msg.From?.Id ?? 0);
                    break;
                default:
                    await SendResponse($"❓ Bilinmehen onay tipi: {cmd}");
                    break;
            }
        }

        switch (command)
        {
            case "/start":
            case "/help":
                await SendResponse($"🤖 NEXUS PC Control Bot\n\n" +
                    $"Kullanılabilir komutlar:\n" +
                    $"/dashboard - Dashboard\n" +
                    $"/lock - Bilgisayarı kilitle (onay required)\n" +
                    $"/confirmlock - Kilitleme onayı\n" +
                    $"/cancellock - Kilitleme iptali\n" +
                    $"/restart - Yeniden başlat (yönetici + onay required)\n" +
                    $"/confirmrestart - Yeniden başlatma onayı\n" +
                    $"/cancelrestart - Yeniden başlatma iptali\n" +
                    $"/shutdown - Bilgisayarı kapat (onay + countdown required)\n" +
                    $"/confirmshutdown - Kapatma onayı\n" +
                    $"/cancelshutdown - Kapatma iptali\n" +
                    $"/status - Sistem durumu\n" +
                    $"/lockdown - Güvenli kilitle");

                break;
            case "/dashboard":
                await SendResponse("🏠 Dashboard bilgileri");
                break;
            case "/lock":
                // Show confirmation message with inline buttons
                await _botClient!.SendTextMessageAsync(
                    chatId: message.Chat.Id,
                    text: "🔒 Bilgisayarı kilitlemek istediğinize emin misiniz?\n\n" +
                          "✅ /confirmlock - Onayla\n" +
                          "❌ /cancellock - İptal",
                    parseMode: Telegram.Bot.Types.Enums.ParseMode.Markdown
                );
                // Store pending confirmation
                _pendingConfirmations[message.From?.Id ?? 0] = new OperationConfirmation
                {
                    Type = "lock",
                    UserId = userId,
                    ChatId = message.Chat.Id,
                    CompletedTask = (task, approved) => HandleConfirmation(message, "/confirmlock", userId)
                };
                break;
            case "/restart":
                await SendResponse("⚠️ Yeniden başlatma onayı required\n\n" +
                    "✅ /confirmrestart - Onayla\n" +
                    "❌ /cancelrestart - İptal");
                _pendingConfirmations[message.From?.Id ?? 0] = new OperationConfirmation
                {
                    Type = "restart",
                    UserId = userId,
                    ChatId = message.Chat.Id,
                    CompletedTask = (task, approved) => HandleConfirmation(message, "/confirmrestart", userId)
                };
                break;
            case "/shutdown":
                await SendResponse("⏻ Bilgisayarı kapatmak istediğinize emin misiniz?\n\n" +
                    "✅ /confirmshutdown - Onayla (10sn gecikme ile)\n" +
                    "❌ /cancelshutdown - İptal\n\n" +
                    "⚠️ Uyarı: 10 saniye gecikme ile kapatılır.");
                _pendingConfirmations[message.From?.Id ?? 0] = new OperationConfirmation
                {
                    Type = "shutdown",
                    UserId = userId,
                    ChatId = message.Chat.Id,
                    CompletedTask = (task, approved) => HandleConfirmation(message, "/confirmshutdown", userId)
                };
                break;
            case "/status":
                await SendResponse(GetSystemStatus());
                break;
            case "/lockdown":
                LockWorkStation();
                await SendResponse("🔒 Güvenilir kilitleme uygulandı");
                break;
            default:
                await SendResponse($"❓ Bilinmeyen komut: {command}");
                break;
        }
    }

    /// <summary>
    /// Shutdown with 10-second countdown
    /// </summary>
    private async Task ShutdownWithCountdownAsync()
    {
        try
        {
            for (int i = 10; i > 0; i--)
            {
                await Task.Delay(1000);
                // Could send intermediate messages if needed
            }

            // Actual shutdown
            // Using P/Invoke or system call
            // For now, just log
            Console.WriteLine("Shutdown initiated with 10-second countdown");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Shutdown error: {ex.Message}");
        }
    }

    private bool IsAllowedUser(long userId)
    {
        if (string.IsNullOrEmpty(_config.AllowedUserIds)) return true; // No restriction
        var allowedIds = _config.AllowedUserIds.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(x => long.Parse(x.Trim()));
        return allowedIds.Contains(userId);
    }

    private string GetSystemStatus()
    {
        // Would integrate with system monitoring
        return "📊 Sistem durumu: (bilgi tamamlanıyor)";
    }

    public async Task SendMessageAsync(string text, ParseMode? parseMode = null)
    {
        if (_botClient is null) return;
        try
        {
            await _botClient.SendTextMessageAsync(
                chatId: _config.AllowedUserIds.Split(',', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "0",
                text: text,
                parseMode: parseMode
            );
        }
        catch (Exception) { }
    }

    public void Dispose()
    {
        _cts.Cancel();
        _botClient?.StopReceiving();
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Operation confirmation tracking
    /// </summary>
    private class OperationConfirmation
    {
        public string Type { get; set; } = string.Empty;
        public long UserId { get; set; }
        public string ChatId { get; set; } = string.Empty;
        public ITelegramBotClient? BotClient { get; set; }
        public Func<Task, bool, Task> CompletedTask { get; set; } = (task, approved) => Task.CompletedTask;
    }
}