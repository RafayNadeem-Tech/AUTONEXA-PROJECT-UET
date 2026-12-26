using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using AutoNexaAndroid.Models;

namespace AutoNexaAndroid.Services;

// ApiClient: ONLY file that talks to the backend.
// - Short buyer error text (no IP, file path or firewall instructions).
// - CancellationToken support: old search/load can be cancelled.
// - 401 = session expired event: app clears session and goes to Login.
// - Multipart upload for pictures/proofs/documents (no base64 memory blow-up).
public static class ApiClient
{
    // Rebuilt when the Wi-Fi demo server IP changes on the Login
    // screen (Debug only; Release BaseUrl is a fixed HTTPS domain).
    private static HttpClient http;
    private static string httpBaseUrl;
    private static HttpClient Http
    {
        get
        {
            string baseUrl = ApiSettings.BaseUrl.TrimEnd('/') + "/";
            if (http == null || httpBaseUrl != baseUrl)
            {
                http?.Dispose();
                httpBaseUrl = baseUrl;
                http = new HttpClient
                {
                    BaseAddress = new Uri(baseUrl),
                    Timeout = TimeSpan.FromSeconds(20)
                };
            }
            return http;
        }
    }

    // Login screen "Test" button: GET /api/health on the saved server.
    public static async Task<(bool Ok, string Message)> TestHealth()
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            using var response = await Http.GetAsync("api/health", cts.Token);
            return response.IsSuccessStatusCode
                ? (true, "Connected to " + ApiSettings.BaseUrl + " - backend is running.")
                : (false, "Server answered " + (int)response.StatusCode +
                          ". Check the backend window on the laptop.");
        }
        catch
        {
            return (false, "Cannot reach " + ApiSettings.BaseUrl +
                ". Same Wi-Fi? Backend running? Firewall allowed port 5080?");
        }
    }

    private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true
    };

    public static string Token { get; set; }
    public static UserDto CurrentUser { get; set; }
    public static event Action SessionExpired;

    private static string NetworkError =>
        "Cannot reach AutoNexa right now. Check internet and tap Retry.";

    public static async Task<(bool Ok, string Message, T Data)> Get<T>(
        string path, CancellationToken ct = default)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            AddToken(request);
            using var response = await Http.SendAsync(request, ct);
            return await Read<T>(response, ct);
        }
        catch (OperationCanceledException) { return (false, "", default(T)); }
        catch { return (false, NetworkError, default(T)); }
    }

    public static async Task<(bool Ok, string Message, T Data)> Post<T>(
        string path, object body, CancellationToken ct = default)
        => await SendJson<T>(HttpMethod.Post, path, body, ct);

    public static async Task<(bool Ok, string Message, T Data)> Put<T>(
        string path, object body, CancellationToken ct = default)
        => await SendJson<T>(HttpMethod.Put, path, body, ct);

    public static async Task<(bool Ok, string Message, T Data)> Delete<T>(
        string path, CancellationToken ct = default)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Delete, path);
            AddToken(request);
            using var response = await Http.SendAsync(request, ct);
            return await Read<T>(response, ct);
        }
        catch (OperationCanceledException) { return (false, "", default(T)); }
        catch { return (false, NetworkError, default(T)); }
    }

    private static async Task<(bool, string, T)> SendJson<T>(
        HttpMethod method, string path, object body, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(method, path);
            AddToken(request);
            string json = JsonSerializer.Serialize(body ?? new { });
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
            using var response = await Http.SendAsync(request, ct);
            return await Read<T>(response, ct);
        }
        catch (OperationCanceledException) { return (false, "", default(T)); }
        catch { return (false, NetworkError, default(T)); }
    }

    // Multipart upload: fields + files. Used for car pictures, payment
    // proof and dealer documents. Server checks real file bytes.
    public static async Task<(bool Ok, string Message, MessageDto Data)> Upload(
        string path, Dictionary<string, string> fields,
        List<(string Field, string FileName, string ContentType, Stream Stream)> files,
        CancellationToken ct = default)
    {
        try
        {
            using var content = new MultipartFormDataContent();
            foreach (var field in fields ?? new Dictionary<string, string>())
                content.Add(new StringContent(field.Value ?? ""), field.Key);
            foreach (var file in files)
            {
                var streamContent = new StreamContent(file.Stream);
                streamContent.Headers.ContentType =
                    new MediaTypeHeaderValue(file.ContentType ?? "application/octet-stream");
                content.Add(streamContent, file.Field, file.FileName);
            }
            using var request = new HttpRequestMessage(HttpMethod.Post, path);
            AddToken(request);
            request.Content = content;
            using var response = await Http.SendAsync(request, ct);
            return await Read<MessageDto>(response, ct);
        }
        catch (OperationCanceledException) { return (false, "", null); }
        catch { return (false, NetworkError, null); }
    }

    // Download a private file (proof/document) with the login token.
    public static async Task<(bool Ok, string Message, byte[] Bytes, string ContentType)>
        Download(string path, CancellationToken ct = default)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            AddToken(request);
            using var response = await Http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                var (_, message, _) = await Read<MessageDto>(response, ct);
                return (false, message, null, null);
            }
            byte[] bytes = await response.Content.ReadAsByteArrayAsync(ct);
            string type = response.Content.Headers.ContentType?.MediaType ?? "";
            return (true, "", bytes, type);
        }
        catch (OperationCanceledException) { return (false, "", null, null); }
        catch { return (false, NetworkError, null, null); }
    }

    private static void AddToken(HttpRequestMessage request)
    {
        if (!string.IsNullOrWhiteSpace(Token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
    }

    private static async Task<(bool, string, T)> Read<T>(
        HttpResponseMessage response, CancellationToken ct)
    {
        string text = await response.Content.ReadAsStringAsync(ct);
        if (response.IsSuccessStatusCode)
        {
            T data = string.IsNullOrWhiteSpace(text)
                ? default(T) : JsonSerializer.Deserialize<T>(text, JsonOptions);
            string message = data is MessageDto m ? m.Message ?? "" : "";
            return (true, message, data);
        }
        string error = (int)response.StatusCode == 429
            ? "Too many tries. Please wait a few minutes."
            : "Something went wrong. Please try again.";
        MessageDto errorDto = null;
        try
        {
            errorDto = JsonSerializer.Deserialize<MessageDto>(text, JsonOptions);
            if (errorDto != null && !string.IsNullOrWhiteSpace(errorDto.Error)) error = errorDto.Error;
        }
        catch { }
        if ((int)response.StatusCode == 401 && CurrentUser != null)
        {
            error = "Session expired. Please login again.";
            SessionExpired?.Invoke();
        }
        // Keep attemptId from OTP email-fail replies so Resend works.
        return (false, error, errorDto is T typed ? typed : default(T));
    }
}
