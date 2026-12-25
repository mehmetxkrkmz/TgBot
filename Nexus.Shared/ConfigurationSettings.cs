namespace Nexus.Shared;

/// <summary>
/// Application configuration settings loaded from JSON/ENV
/// </summary>
public class ConfigurationSettings
{
    /// <summary>
    /// Telegram bot token
    /// </summary>
    public string TelegramBotToken { get; set; } = string.Empty;

    /// <summary>
    /// Allowed Telegram user IDs (comma-separated)
    /// </summary>
    public string AllowedUserIds { get; set; } = string.Empty;

    /// <summary>
    /// Application name
    /// </summary>
    public string AppName { get; set; } = "Nexus PC Control";

    /// <summary>
    /// Default theme (Dark/Light)
    /// </summary>
    public string DefaultTheme { get; set; } = "Dark";

    /// <summary>
    /// Whether to automatically use system theme
    /// </summary>
    public bool UseSystemTheme { get; set; } = false;

    /// <summary>
    /// Check interval for system monitoring (seconds)
    /// </summary>
    public int MonitoringCheckInterval { get; set; } = 30;

    /// <summary>
    /// Log file path
    /// </summary>
    public string LogFilePath { get; set; } = "logs/nexus.log";

    /// <summary>
    /// Maximum log file size in MB before rotation
    /// </summary>
    public int MaxLogSizeMb { get; set; } = 10;

    /// <summary>
    /// Whether to run in system tray mode
    /// </summary>
    public bool SystemTrayMode { get; set; } = true;

    /// <summary>
    /// Auto-start with Windows
    /// </summary>
    public bool AutoStart { get; set; } = true;

    /// <summary>
    /// Rate limit per minute for API calls
    /// </summary>
    public int RateLimitPerMinute { get; set; } = 60;

    /// <summary>
    /// Load configuration from JSON file
    /// </summary>
    public static ConfigurationSettings LoadFromFile(string path)
    {
        var config = File.Exists(path)
            ? System.Text.Json.JsonSerializer.Deserialize<ConfigurationSettings>(File.ReadAllText(path)) ?? new ConfigurationSettings()
            : new ConfigurationSettings();

        LoadEnvironmentFile(config);

        var env = Environment.GetEnvironmentVariables();
        config.TelegramBotToken = GetEnvironmentValue(env, "TELEGRAM_BOT_TOKEN", config.TelegramBotToken);
        config.AllowedUserIds = GetEnvironmentValue(env, "TELEGRAM_ALLOWED_USER_ID", config.AllowedUserIds);
        config.AllowedUserIds = GetEnvironmentValue(env, "TELEGRAM_ALLOWED_USER_IDS", config.AllowedUserIds);
        config.AppName = GetEnvironmentValue(env, "APP_NAME", config.AppName);
        config.DefaultTheme = GetEnvironmentValue(env, "DEFAULT_THEME", config.DefaultTheme);
        config.LogFilePath = GetEnvironmentValue(env, "LOG_FILE_PATH", config.LogFilePath);
        if (int.TryParse(GetEnvironmentValue(env, "MONITORING_CHECK_INTERVAL", config.MonitoringCheckInterval.ToString()), out var interval))
            config.MonitoringCheckInterval = interval;
        if (int.TryParse(GetEnvironmentValue(env, "MAX_LOG_SIZE_MB", config.MaxLogSizeMb.ToString()), out var logSize))
            config.MaxLogSizeMb = logSize;
        if (int.TryParse(GetEnvironmentValue(env, "RATE_LIMIT_PER_MINUTE", config.RateLimitPerMinute.ToString()), out var rateLimit))
            config.RateLimitPerMinute = rateLimit;
        if (bool.TryParse(GetEnvironmentValue(env, "SYSTEM_TRAY_MODE", config.SystemTrayMode.ToString()), out var trayMode))
            config.SystemTrayMode = trayMode;
        if (bool.TryParse(GetEnvironmentValue(env, "AUTO_START", config.AutoStart.ToString()), out var autoStart))
            config.AutoStart = autoStart;

        return config;
    }

    public void SaveToEnv(string path)
    {
        var values = new Dictionary<string, string>
        {
            ["TELEGRAM_BOT_TOKEN"] = TelegramBotToken,
            ["TELEGRAM_ALLOWED_USER_ID"] = AllowedUserIds,
            ["APP_NAME"] = AppName,
            ["DEFAULT_THEME"] = DefaultTheme,
            ["MONITORING_CHECK_INTERVAL"] = MonitoringCheckInterval.ToString(),
            ["LOG_FILE_PATH"] = LogFilePath,
            ["MAX_LOG_SIZE_MB"] = MaxLogSizeMb.ToString(),
            ["SYSTEM_TRAY_MODE"] = SystemTrayMode.ToString(),
            ["AUTO_START"] = AutoStart.ToString(),
            ["RATE_LIMIT_PER_MINUTE"] = RateLimitPerMinute.ToString()
        };

        var lines = new List<string>
        {
            "# NEXUS PC Control - Environment Configuration",
            ""
        };
        foreach (var item in values)
            lines.Add($"{item.Key}={item.Value}");

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".");
        File.WriteAllLines(path, lines);
    }

    private static void LoadEnvironmentFile(ConfigurationSettings config)
    {
        var envPath = FindEnvironmentFile();
        if (envPath is null) return;

        foreach (var line in File.ReadAllLines(envPath))
        {
            var trimmed = line.Trim();
            if (string.IsNullOrEmpty(trimmed) || trimmed.StartsWith("#")) continue;
            var separator = trimmed.IndexOf('=');
            if (separator <= 0) continue;
            var key = trimmed[..separator].Trim();
            var value = trimmed[(separator + 1)..].Trim().Trim('"');
            Environment.SetEnvironmentVariable(key, value);
        }
    }

    private static string? FindEnvironmentFile()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, ".env");
            if (File.Exists(candidate)) return candidate;
            directory = directory.Parent;
        }
        return null;
    }

    private static string GetEnvironmentValue(System.Collections.IDictionary environment, string key, string fallback)
    {
        var value = environment[key]?.ToString();
        return string.IsNullOrWhiteSpace(value) ? fallback : value;
    }

    /// <summary>
    /// Save configuration to JSON file
    /// </summary>
    public void SaveToFile(string path)
    {
        var json = System.Text.Json.JsonSerializer.Serialize(this, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, json);
    }
}