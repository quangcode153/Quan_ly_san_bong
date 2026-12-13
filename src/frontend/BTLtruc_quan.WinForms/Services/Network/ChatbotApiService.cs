using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace BTLtruc_quan.WinForms.Services.Network
{
    public sealed class ChatHistoryItem
    {
        public string role { get; set; } = "user";
        public string content { get; set; } = string.Empty;
    }

    public sealed class ChatbotReplyResult
    {
        public bool Success { get; set; }
        public string Reply { get; set; } = string.Empty;
        public string ErrorMessage { get; set; } = string.Empty;
    }

    public static class ChatbotApiService
    {
        private static readonly HttpClient _httpClient = new HttpClient
        {
            BaseAddress = new Uri(NetworkConfig.ChatbotBaseUrl),
            Timeout = TimeSpan.FromSeconds(30)
        };

        private static readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };

        public static async Task<bool> CheckHealthAsync()
        {
            try
            {
                using var response = await _httpClient.GetAsync("/api/health");
                return response.IsSuccessStatusCode;
            }
            catch
            {
                return false;
            }
        }

        public static async Task<ChatbotReplyResult> SendMessageAsync(string message, IReadOnlyList<ChatHistoryItem>? history = null)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return new ChatbotReplyResult { Success = false, ErrorMessage = "Vui lòng nhập nội dung câu hỏi." };
            }

            try
            {
                var payload = JsonSerializer.Serialize(new
                {
                    message = message.Trim(),
                    history = history ?? Array.Empty<ChatHistoryItem>()
                });
                using var request = new HttpRequestMessage(HttpMethod.Post, "/api/chat");
                request.Content = new StringContent(payload, Encoding.UTF8, "application/json");
                if (!string.IsNullOrWhiteSpace(UserSession.AccessToken))
                {
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", UserSession.AccessToken);
                }

                using var response = await _httpClient.SendAsync(request);

                var json = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode)
                {
                    return new ChatbotReplyResult
                    {
                        Success = false,
                        ErrorMessage = $"Máy chủ AI trả về mã lỗi {(int)response.StatusCode}."
                    };
                }

                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("reply", out var replyProp))
                {
                    return new ChatbotReplyResult
                    {
                        Success = true,
                        Reply = replyProp.GetString() ?? string.Empty
                    };
                }

                return new ChatbotReplyResult
                {
                    Success = false,
                    ErrorMessage = "Không đọc được phản hồi từ trợ lý AI."
                };
            }
            catch (TaskCanceledException)
            {
                return new ChatbotReplyResult
                {
                    Success = false,
                    ErrorMessage = "Trợ lý AI phản hồi quá lâu. Vui lòng thử lại sau."
                };
            }
            catch (HttpRequestException)
            {
                return new ChatbotReplyResult
                {
                    Success = false,
                    ErrorMessage = "Không kết nối được tới máy chủ AI (http://localhost:3001). Hãy kiểm tra dịch vụ Chat_bot đã khởi động chưa."
                };
            }
            catch (Exception ex)
            {
                return new ChatbotReplyResult
                {
                    Success = false,
                    ErrorMessage = $"Lỗi kết nối trợ lý AI: {ex.Message}"
                };
            }
        }
    }
}
