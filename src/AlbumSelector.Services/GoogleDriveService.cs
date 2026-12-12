using AlbumSelector.Core;
using System.Net;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Diagnostics;

namespace AlbumSelector.Services;

public sealed record DriveLink(string Id, bool IsFolder, string? ResourceKey);
public sealed record OAuthConfig(string ClientId, string? ClientSecret = null);
public sealed record OAuthTokens(string AccessToken, string? RefreshToken, DateTime ExpiresUtc);

public interface ICredentialStore
{
    Task SaveAsync(string value);
    Task<string?> ReadAsync();
    Task DeleteAsync();
}

// Windows persists only DPAPI ciphertext. Other platforms use session-only authentication until a native vault adapter is validated.
public sealed class SecureCredentialStore : ICredentialStore
{
    private readonly string path = Path.Combine(AppPaths.Data, "google-credentials.bin");
    private string? session;
    public async Task SaveAsync(string value)
    {
        session = value;
        if (!OperatingSystem.IsWindows()) return;
        var encrypted = ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser);
        var temp = path + ".tmp"; await File.WriteAllBytesAsync(temp, encrypted); File.Move(temp, path, true);
    }
    public async Task<string?> ReadAsync()
    {
        if (!OperatingSystem.IsWindows()) return session;
        if (!File.Exists(path)) return null;
        return Encoding.UTF8.GetString(ProtectedData.Unprotect(await File.ReadAllBytesAsync(path), null, DataProtectionScope.CurrentUser));
    }
    public Task DeleteAsync() { session = null; if (File.Exists(path)) File.Delete(path); return Task.CompletedTask; }
}

public sealed class GoogleDriveService(HttpClient http, ICredentialStore credentials) : IPhotoSource
{
    private OAuthTokens? tokens;
    private OAuthConfig? config;
    private readonly SemaphoreSlim refreshGate = new(1, 1);
    public bool IsConnected => tokens is not null;
    public static DriveLink ParseLink(string input)
    {
        if (!Uri.TryCreate(input, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.Host is not ("drive.google.com" or "docs.google.com"))
            throw new FormatException("Paste an HTTPS Google Drive file or folder link.");
        var query = ParseQuery(uri.Query);
        var parts = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        string? id = null; bool folder = false;
        for (int i = 0; i + 1 < parts.Length; i++)
            if (parts[i] is "folders" or "d") { id = parts[i + 1]; folder = parts[i] == "folders"; break; }
        if (id is null) query.TryGetValue("id", out id);
        if (string.IsNullOrEmpty(id) || id.Length > 200 || id.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('_' or '-')))
            throw new FormatException("The Drive link has no valid file identifier.");
        query.TryGetValue("resourcekey", out var key);
        if (key is not null && (key.Length > 300 || key.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('_' or '-')))) throw new FormatException("Invalid resource key.");
        return new(id, folder, key);
    }

    private static Dictionary<string, string> ParseQuery(string query) => query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
        .Select(x => x.Split('=', 2)).GroupBy(p => Uri.UnescapeDataString(p[0]), StringComparer.OrdinalIgnoreCase)
        .ToDictionary(g => g.Key, g => g.First().Length > 1 ? Uri.UnescapeDataString(g.First()[1].Replace('+', ' ')) : "", StringComparer.OrdinalIgnoreCase);
    private static string B64(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static async Task<OAuthConfig> ReadConfigurationAsync(string configurationFile, CancellationToken ct = default)
    {
        const string message = "Google Drive is not configured in this copy of Album Selector. Ask your app provider for a Google Drive-enabled build. You can continue using local folders.";
        if (!File.Exists(configurationFile)) throw new InvalidOperationException(message);
        try
        {
            var settings = JsonSerializer.Deserialize<OAuthConfig>(await File.ReadAllTextAsync(configurationFile, ct), new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (string.IsNullOrWhiteSpace(settings?.ClientId)) throw new InvalidOperationException(message);
            return settings;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        { throw new InvalidOperationException(message, e); }
    }

    public async Task ConnectAsync(string configurationFile, CancellationToken ct)
    {
        config = await ReadConfigurationAsync(configurationFile, ct);
        var stored = await credentials.ReadAsync();
        if (stored is not null)
        {
            tokens = JsonSerializer.Deserialize<OAuthTokens>(stored);
            if (tokens is not null) { await EnsureTokenAsync(ct); return; }
        }
        string verifier = B64(RandomNumberGenerator.GetBytes(48)), state = B64(RandomNumberGenerator.GetBytes(32));
        // Reserve a loopback port, release it, then bind HttpListener; state and exact-path checks protect the callback.
        var portListener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0); portListener.Start();
        int port = ((IPEndPoint)portListener.LocalEndpoint).Port; portListener.Stop();
        string redirect = $"http://127.0.0.1:{port}/";
        using var listener = new HttpListener(); listener.Prefixes.Add(redirect); listener.Start();
        string auth = "https://accounts.google.com/o/oauth2/v2/auth?" + string.Join('&', new Dictionary<string, string>
        {
            ["client_id"] = config.ClientId,
            ["redirect_uri"] = redirect,
            ["response_type"] = "code",
            ["scope"] = "https://www.googleapis.com/auth/drive.readonly",
            ["state"] = state,
            ["code_challenge"] = B64(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))),
            ["code_challenge_method"] = "S256",
            ["access_type"] = "offline",
            ["prompt"] = "select_account consent"
        }.Select(p => Uri.EscapeDataString(p.Key) + "=" + Uri.EscapeDataString(p.Value)));
        Process.Start(new ProcessStartInfo(auth) { UseShellExecute = true });
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromMinutes(3));
        HttpListenerContext context;
        try { context = await listener.GetContextAsync().WaitAsync(timeout.Token); } finally { }
        var q = ParseQuery(context.Request.Url?.Query ?? "");
        bool valid = context.Request.IsLocal && context.Request.Url?.AbsolutePath == "/" && q.GetValueOrDefault("state") == state && q.ContainsKey("code");
        var message = Encoding.UTF8.GetBytes(valid ? "Sign-in received. Return to Album Selector." : "Sign-in could not be validated. Return to Album Selector and try again.");
        context.Response.ContentType = "text/plain; charset=utf-8"; context.Response.StatusCode = valid ? 200 : 400;
        await context.Response.OutputStream.WriteAsync(message, ct); context.Response.Close();
        if (!valid) throw new InvalidOperationException("Google sign-in was cancelled or the response failed security validation.");
        var form = new Dictionary<string, string> { ["client_id"] = config.ClientId, ["code"] = q["code"], ["code_verifier"] = verifier, ["redirect_uri"] = redirect, ["grant_type"] = "authorization_code" };
        if (config.ClientSecret is not null) form["client_secret"] = config.ClientSecret;
        await ExchangeAsync(form, ct);
    }

    private async Task ExchangeAsync(Dictionary<string, string> form, CancellationToken ct)
    {
        using var response = await http.PostAsync("https://oauth2.googleapis.com/token", new FormUrlEncodedContent(form), ct);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException("Google authentication expired or was refused. Disconnect and sign in again.");
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct)); var r = doc.RootElement;
        tokens = new(r.GetProperty("access_token").GetString()!, r.TryGetProperty("refresh_token", out var refresh) ? refresh.GetString() : tokens?.RefreshToken,
            DateTime.UtcNow.AddSeconds(r.GetProperty("expires_in").GetInt32() - 60));
        await credentials.SaveAsync(JsonSerializer.Serialize(tokens));
    }

    private async Task EnsureTokenAsync(CancellationToken ct)
    {
        await refreshGate.WaitAsync(ct);
        try
        {
            if (tokens is null) throw new InvalidOperationException("Connect Google Drive first.");
            if (tokens.ExpiresUtc > DateTime.UtcNow) return;
            if (tokens.RefreshToken is null || config is null) throw new InvalidOperationException("Please reconnect Google Drive.");
            var form = new Dictionary<string, string> { ["client_id"] = config.ClientId, ["refresh_token"] = tokens.RefreshToken, ["grant_type"] = "refresh_token" };
            if (config.ClientSecret is not null) form["client_secret"] = config.ClientSecret;
            await ExchangeAsync(form, ct);
        }
        finally { refreshGate.Release(); }
    }

    private async Task<HttpResponseMessage> GetAsync(string url, CancellationToken ct, string? resource = null)
    {
        await EnsureTokenAsync(ct);
        for (int attempt = 0; ; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens!.AccessToken);
            if (resource is not null) request.Headers.TryAddWithoutValidation("X-Goog-Drive-Resource-Keys", resource);
            var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (attempt < 4 && ((int)response.StatusCode == 429 || (int)response.StatusCode >= 500))
            { response.Dispose(); await Task.Delay(TimeSpan.FromMilliseconds(Math.Pow(2, attempt) * 500 + Random.Shared.Next(250)), ct); continue; }
            if (!response.IsSuccessStatusCode) { var status = response.StatusCode; response.Dispose(); throw new HttpRequestException($"Google Drive returned {(int)status}. Check account permissions, download restrictions, and network connectivity.", null, status); }
            return response;
        }
    }

    public async IAsyncEnumerable<Photo> ScanAsync(PhotoSource source, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var queue = new Queue<(string Id, string Path)>(); queue.Enqueue((source.Location, "")); var visited = new HashSet<string>();
        while (queue.TryDequeue(out var folder))
        {
            if (!visited.Add(folder.Id)) continue;
            string query = folder.Id == "sharedWithMe" ? "sharedWithMe=true and trashed=false" : $"'{folder.Id.Replace("'", "\\'")}' in parents and trashed=false";
            string? token = null;
            do
            {
                var url = "https://www.googleapis.com/drive/v3/files?supportsAllDrives=true&includeItemsFromAllDrives=true&pageSize=1000&fields=nextPageToken,files(id,name,mimeType,size,modifiedTime,resourceKey,thumbnailLink,imageMediaMetadata)&q=" + Uri.EscapeDataString(query);
                if (token is not null) url += "&pageToken=" + Uri.EscapeDataString(token);
                using var response = await GetAsync(url, cancellationToken);
                using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
                foreach (var file in doc.RootElement.GetProperty("files").EnumerateArray())
                {
                    string name = file.GetProperty("name").GetString()!, id = file.GetProperty("id").GetString()!, mime = file.GetProperty("mimeType").GetString()!;
                    string path = folder.Path.Length == 0 ? name : folder.Path + "/" + name;
                    if (mime == "application/vnd.google-apps.folder") { queue.Enqueue((id, path)); continue; }
                    if (!mime.StartsWith("image/")) continue;
                    string? S(string key) => file.TryGetProperty(key, out var v) ? v.GetString() : null;
                    yield return new Photo
                    {
                        Id = source.Id + ":" + id,
                        SourceId = source.Id,
                        SourceName = source.Name,
                        DriveId = id,
                        Path = "https://drive.google.com/file/d/" + id + "/view",
                        RelativePath = path,
                        ResourceKey = S("resourceKey"),
                        ThumbnailUrl = S("thumbnailLink"),
                        Size = long.TryParse(S("size"), out var size) ? size : 0,
                        ModifiedUtc = DateTime.TryParse(S("modifiedTime"), out var date) ? date.ToUniversalTime() : DateTime.UtcNow
                    };
                }
                token = doc.RootElement.TryGetProperty("nextPageToken", out var next) ? next.GetString() : null;
            } while (token is not null);
        }
    }

    public async Task<Stream> OpenOriginalAsync(Photo photo, CancellationToken cancellationToken = default)
    {
        var response = await GetAsync($"https://www.googleapis.com/drive/v3/files/{Uri.EscapeDataString(photo.DriveId!)}?alt=media&supportsAllDrives=true", cancellationToken,
            photo.ResourceKey is null ? null : photo.DriveId + "/" + photo.ResourceKey);
        // Response ownership follows the stream; disposing the wrapper releases the HTTP connection.
        return new ResponseStream(await response.Content.ReadAsStreamAsync(cancellationToken), response);
    }

    public async Task<byte[]> ThumbnailAsync(Photo photo, CancellationToken ct)
    {
        if (photo.ThumbnailUrl is null) throw new IOException("Google Drive has no preview for this photograph.");
        var uri = new Uri(photo.ThumbnailUrl);
        if (uri.Scheme != "https" || !(uri.Host.EndsWith(".googleusercontent.com", StringComparison.OrdinalIgnoreCase) || uri.Host.EndsWith(".google.com", StringComparison.OrdinalIgnoreCase))) throw new IOException("Drive returned an unexpected thumbnail host.");
        using var response = await GetAsync(photo.ThumbnailUrl, ct);
        return await response.Content.ReadAsByteArrayAsync(ct);
    }
    public async Task DisconnectAsync() { tokens = null; await credentials.DeleteAsync(); }

    private sealed class ResponseStream(Stream inner, HttpResponseMessage response) : Stream
    {
        public override bool CanRead => inner.CanRead; public override bool CanSeek => false; public override bool CanWrite => false;
        public override long Length => inner.Length; public override long Position { get => inner.Position; set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default) => inner.ReadAsync(buffer, ct);
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException(); public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing) { if (disposing) { inner.Dispose(); response.Dispose(); } base.Dispose(disposing); }
    }
}
