using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json.Serialization;

namespace AlbumSelector.Services;

public sealed record ReleasePackage(string Platform, string Architecture, string PackageType, string Filename,
    long Size, string Sha256, string MinimumOS, string Signing, string Compatibility);
public sealed record ReleaseManifest(string Version, string Channel, IReadOnlyList<ReleasePackage> Packages);
public sealed record AvailableUpdate(string Version, Uri Notes, Uri Manifest, Uri Package, ReleasePackage Metadata);

/// <summary>Opt-in metadata requests only. Never installs or launches downloads.</summary>
public sealed class ReleaseUpdateService(HttpClient client, string repository)
{
    private sealed record Asset([property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("browser_download_url")] string Url);
    private sealed record Release([property: JsonPropertyName("tag_name")] string Tag,
        [property: JsonPropertyName("html_url")] string Url,
        [property: JsonPropertyName("draft")] bool Draft,
        [property: JsonPropertyName("prerelease")] bool Prerelease,
        [property: JsonPropertyName("assets")] Asset[] Assets);
    public async Task<AvailableUpdate?> CheckAsync(string currentVersion, string platform, string architecture,
        string packageType, bool allowBeta = false, CancellationToken ct = default)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(repository, @"^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$"))
            throw new ArgumentException("Configure a GitHub owner/repository first.");
        if (platform == "iOS") return null;
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/repos/" + repository + "/releases?per_page=30");
        request.Headers.UserAgent.ParseAdd("AlbumSelector-UpdateCheck/1.0");
        using var response = await client.SendAsync(request, ct); response.EnsureSuccessStatusCode();
        var releases = await response.Content.ReadFromJsonAsync<Release[]>(ct) ?? [];
        foreach (var release in releases.Where(r => !r.Draft && (allowBeta || !r.Prerelease)))
        {
            string version = release.Tag.TrimStart('v');
            if (!System.Text.RegularExpressions.Regex.IsMatch(version, @"^\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?$")) continue;
            if (CompareVersions(version, currentVersion) <= 0) continue;
            var asset = release.Assets.FirstOrDefault(a => a.Name == "release-manifest.json");
            if (asset is null || !Trusted(asset.Url)) continue;
            var manifest = await client.GetFromJsonAsync<ReleaseManifest>(asset.Url, ct);
            if (manifest is null || manifest.Version != version || manifest.Packages is null) continue;
            var package = manifest.Packages.SingleOrDefault(p => p.Platform == platform && p.Architecture == architecture && p.PackageType == packageType);
            if (package is null || package.Compatibility == "blocked") continue;
            var download = release.Assets.SingleOrDefault(a => a.Name == package.Filename);
            if (download is null || !Trusted(download.Url) || !Trusted(release.Url)) continue;
            return new(version, new(release.Url), new(asset.Url), new(download.Url), package);
        }
        return null;
    }
    private bool Trusted(string value) => Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "https"
        && uri.Host == "github.com" && uri.AbsolutePath.StartsWith("/" + repository + "/releases/", StringComparison.Ordinal);
    public async Task DownloadVerifiedAsync(AvailableUpdate update, Stream output, CancellationToken ct = default)
    {
        if (!Trusted(update.Package.ToString()) || update.Metadata.Size <= 0
            || !System.Text.RegularExpressions.Regex.IsMatch(update.Metadata.Sha256, "^[a-fA-F0-9]{64}$")) throw new InvalidDataException("Invalid release metadata.");
        using var response = await client.GetAsync(update.Package, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode(); await using var input = await response.Content.ReadAsStreamAsync(ct);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256); byte[] buffer = new byte[65536]; long length = 0; int read;
        while ((read = await input.ReadAsync(buffer, ct)) > 0)
        {
            length += read; if (length > update.Metadata.Size) throw new InvalidDataException("Update exceeds declared size.");
            hash.AppendData(buffer, 0, read); await output.WriteAsync(buffer.AsMemory(0, read), ct);
        }
        if (length != update.Metadata.Size || !Convert.ToHexString(hash.GetHashAndReset()).Equals(update.Metadata.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Update checksum or size does not match. Discard the download.");
    }
    public static int CompareVersions(string left, string right)
    {
        static (Version Core, string? Pre) Parse(string value)
        {
            var parts = value.Split('+')[0].Split('-', 2);
            return (Version.Parse(parts[0]), parts.Length == 2 ? parts[1] : null);
        }
        var a = Parse(left); var b = Parse(right); int result = a.Core.CompareTo(b.Core); if (result != 0) return result;
        if (a.Pre is null) return b.Pre is null ? 0 : 1; if (b.Pre is null) return -1;
        string[] ap = a.Pre.Split('.'), bp = b.Pre.Split('.');
        for (int i = 0; i < Math.Min(ap.Length, bp.Length); i++)
        {
            bool an = ulong.TryParse(ap[i], out var av), bn = ulong.TryParse(bp[i], out var bv);
            result = an && bn ? av.CompareTo(bv) : an != bn ? (an ? -1 : 1) : string.CompareOrdinal(ap[i], bp[i]);
            if (result != 0) return result;
        }
        return ap.Length.CompareTo(bp.Length);
    }
}
