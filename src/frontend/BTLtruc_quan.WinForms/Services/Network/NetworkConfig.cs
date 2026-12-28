using BTLtruc_quan.Shared.Configuration;
using BTLtruc_quan.Shared.Constants;

namespace BTLtruc_quan.WinForms.Services.Network;

/// <summary>
/// Cấu hình kết nối mạng tập trung cho WinForms Client
/// Đọc từ file .env (API_BASE_URL, SIGNALR_HUB_URL), fallback về AppConstants
/// </summary>
public static class NetworkConfig
{
#if DEBUG
    private const string DefaultApiBaseUrl = AppConstants.ApiBaseUrl;
    private const string DefaultChatbotBaseUrl = "http://localhost:3001";
    private const int DefaultTimeoutSeconds = 20;
#else
    private const string DefaultApiBaseUrl = "https://sportchain-webapi.onrender.com";
    private const string DefaultChatbotBaseUrl = "https://sportchain-chatbot.onrender.com";
    private const int DefaultTimeoutSeconds = 60;
#endif

    static NetworkConfig()
    {
#if DEBUG
        EnvConfigLoader.Load();
        var envBaseUrl = EnvConfigLoader.Get("API_BASE_URL", DefaultApiBaseUrl).TrimEnd('/');
        BaseApiUrl = envBaseUrl + "/api";
        RealtimeHubUrl = EnvConfigLoader.Get("SIGNALR_HUB_URL", envBaseUrl + "/hubs/court");
        ChatbotBaseUrl = EnvConfigLoader.Get("CHATBOT_BASE_URL", DefaultChatbotBaseUrl).TrimEnd('/');
#else
        var exeEnvPath = Path.Combine(AppContext.BaseDirectory, ".env");
        if (File.Exists(exeEnvPath))
        {
            EnvConfigLoader.Load();
            var envBaseUrl = EnvConfigLoader.Get("API_BASE_URL", DefaultApiBaseUrl).TrimEnd('/');
            BaseApiUrl = envBaseUrl + "/api";
            RealtimeHubUrl = EnvConfigLoader.Get("SIGNALR_HUB_URL", envBaseUrl + "/hubs/court");
            ChatbotBaseUrl = EnvConfigLoader.Get("CHATBOT_BASE_URL", DefaultChatbotBaseUrl).TrimEnd('/');
        }
        else
        {
            BaseApiUrl = DefaultApiBaseUrl + "/api";
            RealtimeHubUrl = DefaultApiBaseUrl + "/hubs/court";
            ChatbotBaseUrl = DefaultChatbotBaseUrl;
        }
#endif
    }

    public static string BaseApiUrl { get; set; }
    public static string RealtimeHubUrl { get; set; }
    public static string ChatbotBaseUrl { get; set; }
    public static TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(DefaultTimeoutSeconds);
}
