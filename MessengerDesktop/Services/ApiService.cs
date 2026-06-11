using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using MessengerDesktop.Models;

namespace MessengerDesktop.Services;

public class ApiService
{
    private readonly HttpClient _http;
    private const string BaseUrl = "https://localhost:7175";

    public int CurrentUserId { get; private set; }
    public string CurrentUsername { get; private set; } = string.Empty;
    public CookieContainer CookieContainer { get; } = new();

    public ApiService()
    {
        var handler = new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = (_, _, _, _) => true,
            UseCookies = true,
            CookieContainer = CookieContainer
        };
        _http = new HttpClient(handler) { BaseAddress = new Uri(BaseUrl) };
    }

    public async Task<bool> LoginAsync(string username, string password)
    {
        var res = await _http.PostAsync("/api/auth/login",
            new StringContent(JsonSerializer.Serialize(new { username, password }),
            Encoding.UTF8, "application/json"));

        if (!res.IsSuccessStatusCode) return false;

        if (res.Headers.TryGetValues("Set-Cookie", out var setCookieHeaders))
        {
            foreach (var cookie in setCookieHeaders)
            {
                var cookieName = cookie.Split('=')[0];
                var cookieValue = cookie.Split('=')[1].Split(';')[0];
                CookieContainer.Add(new Uri(BaseUrl), new System.Net.Cookie(cookieName, cookieValue));
            }
        }

        var data = await res.Content.ReadFromJsonAsync<JsonElement>();
        CurrentUserId = data.GetProperty("id").GetInt32();
        CurrentUsername = data.GetProperty("username").GetString()!;
        return true;
    }

    public async Task<bool> RegisterAsync(string username, string email, string password)
    {
        var res = await _http.PostAsync("/api/auth/register",
            new StringContent(JsonSerializer.Serialize(new { username, email, password }),
            Encoding.UTF8, "application/json"));
        return res.IsSuccessStatusCode;
    }

    public async Task<List<Chat>> GetChatsAsync()
    {
        var res = await _http.GetAsync("/api/chats");
        if (!res.IsSuccessStatusCode) return new();
        return await res.Content.ReadFromJsonAsync<List<Chat>>() ?? new();
    }

    public async Task<List<Message>> GetMessagesAsync(int chatId)
    {
        var res = await _http.GetAsync($"/api/chats/{chatId}/messages");
        if (!res.IsSuccessStatusCode) return new();
        return await res.Content.ReadFromJsonAsync<List<Message>>() ?? new();
    }

    public async Task<Message?> SendMessageAsync(int chatId, string content, string? attachmentUrl = null)
    {
        var res = await _http.PostAsync($"/api/chats/{chatId}/messages",
            new StringContent(JsonSerializer.Serialize(new { content, attachmentUrl }),
            Encoding.UTF8, "application/json"));

        if (!res.IsSuccessStatusCode) return null;

        var body = await res.Content.ReadAsStringAsync();
        var data = JsonSerializer.Deserialize<JsonElement>(body);
        return new Message
        {
            Id = data.GetProperty("id").GetInt32(),
            Content = content,
            SentAt = data.GetProperty("sentAt").GetDateTime(),
            Sender = new User()
        };
    }

    public async Task<List<User>> SearchUsersAsync(string query)
    {
        var res = await _http.GetAsync($"/api/auth/users/search?query={Uri.EscapeDataString(query)}");
        if (!res.IsSuccessStatusCode) return new();
        return await res.Content.ReadFromJsonAsync<List<User>>() ?? new();
    }

    public async Task<Chat?> GetOrCreateDirectChatAsync(int otherUserId)
    {
        var res = await _http.GetAsync($"/api/chats/direct/{otherUserId}");
        if (!res.IsSuccessStatusCode) return null;
        return await res.Content.ReadFromJsonAsync<Chat>();
    }

    public async Task<string?> UploadFileAsync(string filePath)
    {
        using var form = new MultipartFormDataContent();
        var bytes = await File.ReadAllBytesAsync(filePath);
        form.Add(new ByteArrayContent(bytes), "file", Path.GetFileName(filePath));
        var res = await _http.PostAsync("/api/files/upload", form);
        if (!res.IsSuccessStatusCode) return null;
        var data = await res.Content.ReadFromJsonAsync<JsonElement>();
        return data.GetProperty("url").GetString();
    }

    public HttpClient GetHttpClient() => _http;
}