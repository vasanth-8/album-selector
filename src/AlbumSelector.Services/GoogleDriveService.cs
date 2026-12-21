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
public sealed record DriveImport(PhotoSource Source, IReadOnlyList<Photo> Photos);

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
    private sealed record CachedPreview(Task<(byte[] Bytes, int Width, int Height)> Task, CancellationTokenSource Cancellation, long Used);
    private readonly Dictionary<string, CachedPreview> previews = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim previewWorkers = new(2, 2);
    private long previewSequence;
    private static string PreviewKey(Photo photo, int edge = 2048) => $"{photo.SourceId}:{photo.DriveId}:{photo.Size}:{photo.ModifiedUtc.Ticks}:{edge}";
    public bool HasCachedPreview(Photo photo, int edge = 0)
    {
        lock (previews)
        {
            if (edge > 0) return previews.TryGetValue(PreviewKey(photo, edge), out var entry) && entry.Task.IsCompletedSuccessfully;
            string prefix = PreviewKey(photo, 0)[..^1];
            return previews.Any(pair => pair.Key.StartsWith(prefix, StringComparison.Ordinal) && pair.Value.Task.IsCompletedSuccessfully);
        }
    }
    public void ClearPreviewCache()
    {
        lock (previews) { foreach (var entry in previews.Values) { entry.Cancellation.Cancel(); entry.Cancellation.Dispose(); } previews.Clear(); }
    }
    public void RetainCurrentPreview(Photo photo, int edge = 2048)
    {
        lock (previews) foreach (var key in previews.Keys.Where(key => key != PreviewKey(photo, edge)).ToArray())
        { var entry = previews[key]; previews.Remove(key); entry.Cancellation.Cancel(); entry.Cancellation.Dispose(); }
    }
    private OAuthTokens? tokens;
    private OAuthConfig? config;
    private readonly SemaphoreSlim refreshGate = new(1, 1);
    public bool IsConnected => tokens is not null;
    public Func<CancellationToken, Task<string>>? NativeAuthorization { get; set; }
    public bool IsAuthorizing { get; private set; }
    private DateTime nativeRetryAfter;
    public async Task ConnectNativeAsync(CancellationToken ct)
    {
        if (NativeAuthorization is null) throw new InvalidOperationException("Google Drive sign-in is not configured for this platform.");
        IsAuthorizing = true;
        try
        {
            string accessToken = await NativeAuthorization(ct);
            if (string.IsNullOrWhiteSpace(accessToken)) throw new InvalidOperationException("Google did not grant Drive access.");
            tokens = new(accessToken, null, DateTime.UtcNow.AddMinutes(50)); nativeRetryAfter = default;
        }
        catch { nativeRetryAfter = DateTime.UtcNow.AddSeconds(30); throw; }
        finally { IsAuthorizing = false; }
    }
    private string? publicApiKey;
    public string? PublicApiKey { private get => publicApiKey; set => publicApiKey = ValidatePublicApiKey(value); }
    public static string? ValidatePublicApiKey(string? value)
    {
        value = value?.Trim();
        if (string.IsNullOrEmpty(value)) return null;
        if (value.Length > 300 || value.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('_' or '-')))
            throw new FormatException("The API key contains invalid characters. Paste only the key, without quotes or extra text.");
        return value;
    }
    public const string PublicSourcePrefix = "public-drive:";
    public static bool IsPublic(Photo photo) => photo.SourceId.StartsWith(PublicSourcePrefix, StringComparison.Ordinal);
    public async Task LoadPublicConfigurationAsync(CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(PublicApiKey)) return;
        foreach (var path in new[] { Path.Combine(AppPaths.Data, "drive-public.json"), Path.Combine(AppContext.BaseDirectory, "drive-public.json") })
        {
            if (!File.Exists(path)) continue;
            try
            {
                using var document = JsonDocument.Parse(await File.ReadAllTextAsync(path, ct));
                PublicApiKey = document.RootElement.GetProperty("ApiKey").GetString();
                if (!string.IsNullOrWhiteSpace(PublicApiKey)) return;
            }
            catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
            { PublicApiKey = null; } // Leave the paste dialog available so the user can replace invalid configuration.
        }
    }
    public bool HasPublicApiKey => !string.IsNullOrWhiteSpace(PublicApiKey);
    public static string OAuthConfigurationFile => OperatingSystem.IsWindows() && File.Exists(Path.Combine(AppPaths.Data, "google-oauth-client.bin"))
        ? Path.Combine(AppPaths.Data, "google-oauth-client.bin") : File.Exists(Path.Combine(AppPaths.Data, "oauth.json"))
            ? Path.Combine(AppPaths.Data, "oauth.json") : Path.Combine(AppContext.BaseDirectory, "oauth.json");

    public async Task<DriveImport> ImportLinkAsync(string input, Func<CancellationToken, Task> authenticate, CancellationToken ct = default, IProgress<string>? progress = null)
    {
        var link = ParseLink(input);
        async Task<DriveImport> ReadAsync(bool publicAccess)
        {
            progress?.Report("Opening Drive link…");
            // Listing an inaccessible parent can return an empty list. Check the linked item first.
            using var response = await GetAsync("https://www.googleapis.com/drive/v3/files/" + link.Id + "?supportsAllDrives=true&fields=name,mimeType", ct,
                link.ResourceKey is null ? null : link.Id + "/" + link.ResourceKey, publicAccess);
            using var metadata = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            string mime = metadata.RootElement.GetProperty("mimeType").GetString()!;
            if (link.IsFolder != (mime == "application/vnd.google-apps.folder")) throw new InvalidOperationException("The Drive link does not match the linked item type. Copy its sharing link again.");
            var source = new PhotoSource((publicAccess ? PublicSourcePrefix : "") + Guid.NewGuid().ToString("N"),
                metadata.RootElement.GetProperty("name").GetString() ?? "Google Drive", input, publicAccess ? "drive-public" : "drive");
            progress?.Report("Loading Drive photographs…");
            var photos = new List<Photo>(); await foreach (var photo in ScanAsync(source, ct))
            {
                photos.Add(photo);
                if (photos.Count == 1 || photos.Count % 25 == 0) progress?.Report($"Loading Drive photographs… {photos.Count:N0} found");
            }
            progress?.Report($"Preparing {photos.Count:N0} Drive photographs…");
            return new(source, photos);
        }
        await LoadPublicConfigurationAsync(ct);
        if (HasPublicApiKey)
        {
            try { return await ReadAsync(true); }
            catch (HttpRequestException e) when (e.Data["DriveAuthenticationRequired"] is true) { }
        }
        ct.ThrowIfCancellationRequested();
        if (!IsConnected) await authenticate(ct);
        ct.ThrowIfCancellationRequested();
        return await ReadAsync(false);
    }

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
            string json;
            if (Path.GetExtension(configurationFile).Equals(".bin", StringComparison.OrdinalIgnoreCase))
            {
                if (!OperatingSystem.IsWindows()) throw new InvalidOperationException("This protected Google configuration belongs to a Windows account. Ask your app provider to configure this device.");
                byte[] plain = ProtectedData.Unprotect(await File.ReadAllBytesAsync(configurationFile, ct), null, DataProtectionScope.CurrentUser);
                try { json = Encoding.UTF8.GetString(plain); }
                finally { CryptographicOperations.ZeroMemory(plain); }
            }
            else json = await File.ReadAllTextAsync(configurationFile, ct);
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object) throw new InvalidOperationException(message);
            OAuthConfig? settings;
            if (document.RootElement.TryGetProperty("installed", out var installed))
            {
                if (installed.ValueKind != JsonValueKind.Object || !installed.TryGetProperty("client_id", out var id) || id.ValueKind != JsonValueKind.String)
                    throw new InvalidOperationException(message);
                settings = new(id.GetString()!, installed.TryGetProperty("client_secret", out var secret) && secret.ValueKind == JsonValueKind.String ? secret.GetString() : null);
            }
            else if (document.RootElement.TryGetProperty("web", out _))
                throw new InvalidOperationException("This is a Web OAuth client. Album Selector requires a Desktop app OAuth client downloaded from Google Cloud.");
            else settings = JsonSerializer.Deserialize<OAuthConfig>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (string.IsNullOrWhiteSpace(settings?.ClientId)) throw new InvalidOperationException(message);
            return settings;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or KeyNotFoundException or CryptographicException)
        { throw new InvalidOperationException(message, e); }
    }

    public async Task ConnectAsync(string configurationFile, CancellationToken ct)
    {
        config = await ReadConfigurationAsync(configurationFile, ct);
        var stored = await credentials.ReadAsync();
        if (stored is not null)
        {
            tokens = JsonSerializer.Deserialize<OAuthTokens>(stored);
            if (tokens is not null)
            {
                try { await EnsureTokenAsync(ct); return; }
                catch (InvalidOperationException) { tokens = null; await credentials.DeleteAsync(); }
            }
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
            if (NativeAuthorization is not null && (tokens is null || tokens.ExpiresUtc <= DateTime.UtcNow))
            {
                if (nativeRetryAfter > DateTime.UtcNow) throw new InvalidOperationException("Drive sign-in is unavailable or was cancelled. Use Open Drive link to retry.");
                await ConnectNativeAsync(ct); return;
            }
            if (tokens is null) throw new InvalidOperationException("Connect Google Drive first.");
            if (tokens.ExpiresUtc > DateTime.UtcNow) return;
            if (tokens.RefreshToken is null || config is null) throw new InvalidOperationException("Please reconnect Google Drive.");
            var form = new Dictionary<string, string> { ["client_id"] = config.ClientId, ["refresh_token"] = tokens.RefreshToken, ["grant_type"] = "refresh_token" };
            if (config.ClientSecret is not null) form["client_secret"] = config.ClientSecret;
            await ExchangeAsync(form, ct);
        }
        finally { refreshGate.Release(); }
    }

    private async Task<HttpResponseMessage> GetAsync(string url, CancellationToken ct, string? resource = null, bool publicAccess = false)
    {
        if (publicAccess)
        {
            await LoadPublicConfigurationAsync(ct);
            if (!HasPublicApiKey) throw new InvalidOperationException("Public Drive browsing needs an app API key. Enter a Google Drive API key in Open Drive link, or ask your app provider to configure one. Google sign-in is not required.");
        }
        else await EnsureTokenAsync(ct);
        for (int attempt = 0; ; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            if (publicAccess)
            {
                // Keys belong only on the Drive API origin, never thumbnail URLs or project data.
                if (request.RequestUri!.Host == "www.googleapis.com") request.Headers.Add("X-Goog-Api-Key", PublicApiKey);
            }
            else request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens!.AccessToken);
            if (resource is not null) request.Headers.TryAddWithoutValidation("X-Goog-Drive-Resource-Keys", resource);
            var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (attempt < 4 && ((int)response.StatusCode == 429 || (int)response.StatusCode >= 500))
            { response.Dispose(); await Task.Delay(TimeSpan.FromMilliseconds(Math.Pow(2, attempt) * 500 + Random.Shared.Next(250)), ct); continue; }
            if (!response.IsSuccessStatusCode)
            {
                var status = response.StatusCode;
                bool authenticationRequired = publicAccess && status is HttpStatusCode.Forbidden or HttpStatusCode.NotFound or HttpStatusCode.Unauthorized;
                if (authenticationRequired && status != HttpStatusCode.NotFound)
                {
                    try
                    {
                        using var error = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
                        var reasons = new List<string>();
                        if (error.RootElement.TryGetProperty("error", out var detail))
                            foreach (string collection in new[] { "errors", "details" })
                                if (detail.TryGetProperty(collection, out var entries) && entries.ValueKind == JsonValueKind.Array)
                                    foreach (var entry in entries.EnumerateArray())
                                        if (entry.TryGetProperty("reason", out var reason)) reasons.Add(reason.GetString() ?? "");
                        authenticationRequired = reasons.All(reason => reason is "forbidden" or "insufficientFilePermissions" or "authError" or "required");
                    }
                    catch (JsonException) { }
                }
                response.Dispose(); var failure = new HttpRequestException(publicAccess
                ? $"Public Google Drive returned {(int)status}. Check that the link allows Anyone with the link, downloads are permitted, and the app API key has Drive API access and quota."
                : $"Google Drive returned {(int)status}. Check account permissions, download restrictions, and network connectivity.", null, status);
                failure.Data["DriveAuthenticationRequired"] = authenticationRequired;
                throw failure;
            }
            return response;
        }
    }

    public async IAsyncEnumerable<Photo> ScanAsync(PhotoSource source, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        bool publicAccess = source.Kind == "drive-public";
        DriveLink? link = publicAccess || Uri.IsWellFormedUriString(source.Location, UriKind.Absolute) ? ParseLink(source.Location) : null;
        if (publicAccess && !source.Id.StartsWith(PublicSourcePrefix, StringComparison.Ordinal)) throw new ArgumentException("Public Drive sources must retain their public access identifier.");
        if (link is { IsFolder: false })
        {
            using var single = await GetAsync("https://www.googleapis.com/drive/v3/files/" + link.Id + "?supportsAllDrives=true&fields=id,name,mimeType,size,modifiedTime,resourceKey,thumbnailLink", cancellationToken,
                link.ResourceKey is null ? null : link.Id + "/" + link.ResourceKey, publicAccess);
            using var document = JsonDocument.Parse(await single.Content.ReadAsStringAsync(cancellationToken));
            var file = document.RootElement;
            if (!file.GetProperty("mimeType").GetString()!.StartsWith("image/", StringComparison.Ordinal)) throw new InvalidOperationException("This link is not a photograph. Paste an image or folder link.");
            yield return ReadPhoto(file, source, file.GetProperty("name").GetString()!, link.ResourceKey);
            yield break;
        }
        var queue = new Queue<(string Id, string Path, string? Key)>(); queue.Enqueue((link?.Id ?? source.Location, "", link?.ResourceKey)); var visited = new HashSet<string>();
        while (queue.TryDequeue(out var folder))
        {
            if (!visited.Add(folder.Id)) continue;
            string query = folder.Id == "sharedWithMe" ? "sharedWithMe=true and trashed=false" : $"'{folder.Id.Replace("'", "\\'")}' in parents and trashed=false";
            string? token = null;
            do
            {
                var url = "https://www.googleapis.com/drive/v3/files?supportsAllDrives=true&includeItemsFromAllDrives=true&pageSize=1000&fields=nextPageToken,files(id,name,mimeType,size,modifiedTime,resourceKey,thumbnailLink,imageMediaMetadata)&q=" + Uri.EscapeDataString(query);
                if (token is not null) url += "&pageToken=" + Uri.EscapeDataString(token);
                using var response = await GetAsync(url, cancellationToken, folder.Key is null ? null : folder.Id + "/" + folder.Key, publicAccess);
                using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
                foreach (var file in doc.RootElement.GetProperty("files").EnumerateArray())
                {
                    string name = file.GetProperty("name").GetString()!, id = file.GetProperty("id").GetString()!, mime = file.GetProperty("mimeType").GetString()!;
                    string path = folder.Path.Length == 0 ? name : folder.Path + "/" + name;
                    if (mime == "application/vnd.google-apps.folder") { queue.Enqueue((id, path, file.TryGetProperty("resourceKey", out var key) ? key.GetString() : null)); continue; }
                    if (!mime.StartsWith("image/")) continue;
                    yield return ReadPhoto(file, source, path);
                }
                token = doc.RootElement.TryGetProperty("nextPageToken", out var next) ? next.GetString() : null;
            } while (token is not null);
        }
    }

    private static Photo ReadPhoto(JsonElement file, PhotoSource source, string path, string? resourceKey = null)
    {
        string? S(string key) => file.TryGetProperty(key, out var value) ? value.GetString() : null;
        string id = file.GetProperty("id").GetString()!;
        int Dimension(string name) => file.TryGetProperty("imageMediaMetadata", out var metadata) && metadata.TryGetProperty(name, out var dimension) && dimension.TryGetInt32(out int value) ? value : 0;
        return new Photo
        {
            Id = source.Id + ":" + id,
            SourceId = source.Id,
            SourceName = source.Name,
            DriveId = id,
            Path = "https://drive.google.com/file/d/" + id + "/view",
            RelativePath = path,
            ResourceKey = S("resourceKey") ?? resourceKey,
            ThumbnailUrl = S("thumbnailLink"),
            Width = Dimension("width"),
            Height = Dimension("height"),
            Size = long.TryParse(S("size"), out var size) ? size : 0,
            ModifiedUtc = DateTime.TryParse(S("modifiedTime"), out var date) ? date.ToUniversalTime() : DateTime.UtcNow
        };
    }

    public async Task<Stream> OpenOriginalAsync(Photo photo, CancellationToken cancellationToken = default)
    {
        var response = await GetPhotoAsync(photo, $"https://www.googleapis.com/drive/v3/files/{Uri.EscapeDataString(photo.DriveId!)}?alt=media&supportsAllDrives=true", cancellationToken,
            photo.ResourceKey is null ? null : photo.DriveId + "/" + photo.ResourceKey);
        // Response ownership follows the stream; disposing the wrapper releases the HTTP connection.
        return new ResponseStream(await response.Content.ReadAsStreamAsync(cancellationToken), response);
    }

    private async Task<HttpResponseMessage> GetPhotoAsync(Photo photo, string url, CancellationToken ct, string? resource = null)
    {
        if (IsPublic(photo)) await LoadPublicConfigurationAsync(ct);
        bool publicAccess = IsPublic(photo) && (HasPublicApiKey || (NativeAuthorization is null && !IsConnected));
        try { return await GetAsync(url, ct, resource, publicAccess); }
        catch (HttpRequestException e) when (publicAccess && e.Data["DriveAuthenticationRequired"] is true && (NativeAuthorization is not null || IsConnected))
        { return await GetAsync(url, ct, resource, false); }
    }

    public async Task<byte[]> PreviewAsync(Photo photo, ImageService images, CancellationToken ct, int edge = 2048)
    {
        edge = Math.Clamp(edge, 80, PreviewQuality.HdEdge);
        string key = PreviewKey(photo, edge); CachedPreview entry;
        lock (previews)
        {
            if (previews.TryGetValue(key, out var found)) entry = found with { Used = ++previewSequence };
            else
            {
                var cancellation = new CancellationTokenSource();
                var downloadToken = cancellation.Token;
                async Task<(byte[], int, int)> DownloadAsync()
                {
                    await previewWorkers.WaitAsync(downloadToken);
                    try { var bytes = await DownloadPreviewAsync(photo, images, edge, downloadToken); return (bytes, photo.Width, photo.Height); }
                    finally { previewWorkers.Release(); }
                }
                entry = new(DownloadAsync(), cancellation, ++previewSequence);
            }
            previews[key] = entry;
            while (previews.Count > 3)
            {
                var oldest = previews.MinBy(pair => pair.Value.Used); previews.Remove(oldest.Key);
                oldest.Value.Cancellation.Cancel(); oldest.Value.Cancellation.Dispose();
            }
        }
        try
        {
            var result = await entry.Task.WaitAsync(ct); photo.Width = result.Width; photo.Height = result.Height; return result.Bytes;
        }
        catch
        {
            if (entry.Task.IsFaulted || entry.Task.IsCanceled)
                lock (previews) if (previews.TryGetValue(key, out var current) && current.Task == entry.Task) { previews.Remove(key); entry.Cancellation.Dispose(); }
            throw;
        }
    }

    private async Task<byte[]> DownloadPreviewAsync(Photo photo, ImageService images, int edge, CancellationToken ct)
    {
        // Large previews must be decoded from the original, not Drive's small thumbnail.
        string temporary = Path.Combine(AppPaths.Cache, "drive-preview-" + Guid.NewGuid().ToString("N") + ".download");
        const long maximumBytes = 256L * 1024 * 1024;
        try
        {
            await using (var original = await OpenOriginalAsync(photo, ct))
            await using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
            {
                byte[] buffer = new byte[81920]; long total = 0; int read;
                while ((read = await original.ReadAsync(buffer, ct)) != 0)
                {
                    total += read;
                    if (total > maximumBytes) throw new IOException("This photograph exceeds the 256 MB preview download limit.");
                    await file.WriteAsync(buffer.AsMemory(0, read), ct);
                }
            }
            using (var stream = File.OpenRead(temporary))
            using (var codec = SkiaSharp.SKCodec.Create(stream))
            {
                if (codec is not null)
                {
                    bool swap = codec.EncodedOrigin is SkiaSharp.SKEncodedOrigin.LeftTop or SkiaSharp.SKEncodedOrigin.RightTop or SkiaSharp.SKEncodedOrigin.RightBottom or SkiaSharp.SKEncodedOrigin.LeftBottom;
                    photo.Width = swap ? codec.Info.Height : codec.Info.Width; photo.Height = swap ? codec.Info.Width : codec.Info.Height;
                }
            }
            return await images.PreviewAsync(new Photo
            {
                Id = photo.Id,
                SourceId = photo.SourceId,
                Path = temporary,
                Size = photo.Size,
                ModifiedUtc = photo.ModifiedUtc
            }, edge, ct);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    public async Task<byte[]> ThumbnailAsync(Photo photo, CancellationToken ct)
    {
        async Task<byte[]> FetchAsync()
        {
            if (photo.ThumbnailUrl is null) throw new IOException("Google Drive has no preview for this photograph.");
            var uri = new Uri(photo.ThumbnailUrl);
            if (uri.Scheme != "https" || !(uri.Host.EndsWith(".googleusercontent.com", StringComparison.OrdinalIgnoreCase) || uri.Host.EndsWith(".google.com", StringComparison.OrdinalIgnoreCase))) throw new IOException("Drive returned an unexpected thumbnail host.");
            using var response = await GetPhotoAsync(photo, photo.ThumbnailUrl, ct);
            return await response.Content.ReadAsByteArrayAsync(ct);
        }
        try { if (photo.ThumbnailUrl is not null) return await FetchAsync(); }
        catch (HttpRequestException e) when (e.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound) { }
        // Drive thumbnail URLs expire. Reopening a project must not depend on yesterday's URL.
        using var metadata = await GetPhotoAsync(photo, "https://www.googleapis.com/drive/v3/files/" + Uri.EscapeDataString(photo.DriveId!) + "?supportsAllDrives=true&fields=thumbnailLink", ct,
            photo.ResourceKey is null ? null : photo.DriveId + "/" + photo.ResourceKey);
        using var document = JsonDocument.Parse(await metadata.Content.ReadAsStringAsync(ct));
        photo.ThumbnailUrl = document.RootElement.TryGetProperty("thumbnailLink", out var thumbnail) ? thumbnail.GetString() : null;
        return await FetchAsync();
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
