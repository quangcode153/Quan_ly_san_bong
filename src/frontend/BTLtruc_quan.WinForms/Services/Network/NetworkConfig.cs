using BTLtruc_quan.Shared.Configuration;
using BTLtruc_quan.Shared.Constants;

namespace BTLtruc_quan.WinForms.Services.Network;

/// <summary>
/// Cấu hình kết nối mạng tập trung cho WinForms Client
/// Đọc từ file .env (API_BASE_URL, SIGNALR_HUB_URL), fallback về AppConstants
/// </summary>
public static class NetworkConfig
{
    static NetworkConfig()
    {
        EnvConfigLoader.Load();
        var envBaseUrl = EnvConfigLoader.Get("API_BASE_URL", AppConstants.ApiBaseUrl).TrimEnd('/');
        BaseApiUrl = envBaseUrl + "/api";
        RealtimeHubUrl = EnvConfigLoader.Get("SIGNALR_HUB_URL", envBaseUrl + "/hubs/court");
        ChatbotBaseUrl = EnvConfigLoader.Get("CHATBOT_BASE_URL", "http://localhost:3001").TrimEnd('/');
    }

    public static string BaseApiUrl { get; set; }
    public static string RealtimeHubUrl { get; set; }
    public static string ChatbotBaseUrl { get; set; }
    public static TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(15);
}
