using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DareSoftwareCenter.Services;

public enum ReleaseAssetKind
{
    SetupExe,
    PortableZip,
    Auxiliary
}

public sealed class ReleaseAssetDownloadInfo
{
    public string FileName { get; set; } = string.Empty;
    public ReleaseAssetKind Kind { get; set; }
    public long DownloadCount { get; set; }
    public long SizeBytes { get; set; }

    [JsonIgnore]
    public string FileTypeLabel => Kind switch
    {
        ReleaseAssetKind.SetupExe => "Setup EXE",
        ReleaseAssetKind.PortableZip => "Portable ZIP",
        _ => Localization.LocalizationService.Instance["Stats.FileTypeOther"]
    };
}

public sealed class ReleaseDownloadInfo
{
    public string Version { get; set; } = string.Empty;
    public string TagName { get; set; } = string.Empty;
    public DateTime PublishedAtUtc { get; set; }
    public bool IsPrerelease { get; set; }
    public long SetupDownloads { get; set; }
    public long PortableDownloads { get; set; }
    public long TotalPackageDownloads { get; set; }
    public List<ReleaseAssetDownloadInfo> Assets { get; set; } = new();

    [JsonIgnore]
    public string PublishedDateDisplay =>
        PublishedAtUtc == DateTime.MinValue
            ? "—"
            : PublishedAtUtc.ToLocalTime().ToString("dd.MM.yyyy.", CultureInfo.InvariantCulture);

    [JsonIgnore]
    public string AccessibleSummary =>
        Localization.LocalizationService.Instance.Format(
            "Stats.ReleaseAccessibleSummary",
            Version,
            PublishedDateDisplay,
            SetupDownloads,
            PortableDownloads,
            TotalPackageDownloads);
}

public sealed class DownloadStatisticsSnapshot
{
    public int SchemaVersion { get; set; } = 1;
    public DateTime FetchedAtUtc { get; set; }
    public long TotalDownloads { get; set; }
    public long SetupExeDownloads { get; set; }
    public long PortableZipDownloads { get; set; }
    public string LatestVersion { get; set; } = AppUpdateService.AppVersion;
    public long LatestVersionDownloads { get; set; }
    public List<ReleaseDownloadInfo> Releases { get; set; } = new();
}

public sealed class DownloadStatsLoadResult
{
    public DownloadStatisticsSnapshot? Snapshot { get; init; }
    public bool FromCache { get; init; }
    public bool GitHubUnavailableFallback { get; init; }
    public string? WarningMessage { get; init; }
}

/// <summary>
/// Fetches, aggregates, and caches complete GitHub release download statistics for
/// Dare Software Center (daretadija-code/Dare-Software-Center).
/// Counts ONLY real application package downloads (Setup .exe and Portable .zip),
/// excluding auxiliary files (update-manifest.json, SHA256SUMS.txt) so automatic
/// update checks never inflate download totals.
/// </summary>
public sealed class GitHubDownloadStatsService : IDisposable
{
    public const string ReleasesApiTemplate =
        "https://api.github.com/repos/daretadija-code/Dare-Software-Center/releases?per_page=100&page={0}";

    public static readonly TimeSpan DefaultCacheTtl = TimeSpan.FromHours(6);

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _cacheFilePath;
    private readonly LoggerService _logger;
    private readonly HttpClient _http;
    private readonly bool _ownsHttp;
    private bool _disposed;

    public GitHubDownloadStatsService(AppPaths paths, LoggerService logger, HttpClient? httpClient = null)
    {
        _logger = logger;
        _cacheFilePath = Path.Combine(paths.DataDirectory, "download_stats_cache.json");

        if (httpClient is not null)
        {
            _http = httpClient;
            _ownsHttp = false;
        }
        else
        {
            var handler = new SocketsHttpHandler
            {
                AllowAutoRedirect = true,
                ConnectTimeout = TimeSpan.FromSeconds(10)
            };
            _http = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(18)
            };
            _http.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/vnd.github+json");
            _http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", $"DareSoftwareCenter/{AppUpdateService.AppVersion}");
            _ownsHttp = true;
        }
    }

    public DownloadStatisticsSnapshot? TryLoadCachedSnapshot()
    {
        try
        {
            if (!File.Exists(_cacheFilePath)) return null;
            var json = File.ReadAllText(_cacheFilePath, Encoding.UTF8);
            var snap = JsonSerializer.Deserialize<DownloadStatisticsSnapshot>(json, JsonOpts);
            return snap is not null && snap.FetchedAtUtc != DateTime.MinValue ? snap : null;
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nije moguće učitati keš statistike preuzimanja: {ex.Message}");
            return null;
        }
    }

    public async Task<DownloadStatsLoadResult> LoadStatisticsAsync(bool forceRefresh = false, CancellationToken ct = default)
    {
        var cached = TryLoadCachedSnapshot();
        if (!forceRefresh && cached is not null && (DateTime.UtcNow - cached.FetchedAtUtc) < DefaultCacheTtl)
        {
            return new DownloadStatsLoadResult
            {
                Snapshot = cached,
                FromCache = true,
                GitHubUnavailableFallback = false
            };
        }

        try
        {
            var releases = await FetchAllReleasesAsync(ct);
            var snapshot = BuildSnapshot(releases, DateTime.UtcNow);
            SaveCacheSafe(snapshot);
            return new DownloadStatsLoadResult
            {
                Snapshot = snapshot,
                FromCache = false,
                GitHubUnavailableFallback = false
            };
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _logger.Warn($"Osvežavanje statistike preuzimanja sa GitHub-a nije uspelo: {ex.Message}");
            if (cached is not null)
            {
                return new DownloadStatsLoadResult
                {
                    Snapshot = cached,
                    FromCache = true,
                    GitHubUnavailableFallback = true,
                    WarningMessage = ex.Message
                };
            }

            return new DownloadStatsLoadResult
            {
                Snapshot = null,
                FromCache = false,
                GitHubUnavailableFallback = true,
                WarningMessage = ex.Message
            };
        }
    }

    private async Task<List<ReleaseDownloadInfo>> FetchAllReleasesAsync(CancellationToken ct)
    {
        var releases = new List<ReleaseDownloadInfo>();
        for (var page = 1; page <= 15; page++)
        {
            var url = string.Format(CultureInfo.InvariantCulture, ReleasesApiTemplate, page);
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.TryAddWithoutValidation("Accept", "application/vnd.github+json");
            req.Headers.TryAddWithoutValidation("User-Agent", $"DareSoftwareCenter/{AppUpdateService.AppVersion}");

            using var resp = await _http.SendAsync(req, ct);
            if (!resp.IsSuccessStatusCode)
            {
                throw new HttpRequestException($"GitHub API vratio status HTTP {(int)resp.StatusCode}.");
            }

            var json = await resp.Content.ReadAsStringAsync(ct);
            var pageItems = ParseReleasesPageJson(json);
            releases.AddRange(pageItems);

            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array || doc.RootElement.GetArrayLength() < 100)
                break;
        }
        return releases;
    }

    public static List<ReleaseDownloadInfo> ParseReleasesPageJson(string json)
    {
        var list = new List<ReleaseDownloadInfo>();
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return list;

        foreach (var rel in doc.RootElement.EnumerateArray())
        {
            if (rel.TryGetProperty("draft", out var draftProp) && draftProp.ValueKind == JsonValueKind.True)
                continue;

            var tag = rel.TryGetProperty("tag_name", out var tp) ? (tp.GetString() ?? string.Empty).Trim() : string.Empty;
            var version = NormalizeVersionTag(tag);
            if (string.IsNullOrWhiteSpace(version)) continue;

            var isPrerelease = rel.TryGetProperty("prerelease", out var pp) && pp.ValueKind == JsonValueKind.True;
            var pubStr = rel.TryGetProperty("published_at", out var pubP) ? pubP.GetString() : null;
            DateTime.TryParse(pubStr, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var publishedAt);

            var info = new ReleaseDownloadInfo
            {
                Version = version,
                TagName = tag,
                PublishedAtUtc = publishedAt,
                IsPrerelease = isPrerelease
            };

            if (rel.TryGetProperty("assets", out var assetsProp) && assetsProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var a in assetsProp.EnumerateArray())
                {
                    var name = a.TryGetProperty("name", out var np) ? (np.GetString() ?? string.Empty).Trim() : string.Empty;
                    var count = a.TryGetProperty("download_count", out var dp) && dp.TryGetInt64(out var c) ? c : 0;
                    var size = a.TryGetProperty("size", out var sp) && sp.TryGetInt64(out var s) ? s : 0;
                    var kind = ClassifyAsset(name);

                    info.Assets.Add(new ReleaseAssetDownloadInfo
                    {
                        FileName = name,
                        Kind = kind,
                        DownloadCount = count,
                        SizeBytes = size
                    });

                    switch (kind)
                    {
                        case ReleaseAssetKind.SetupExe:
                            info.SetupDownloads += count;
                            info.TotalPackageDownloads += count;
                            break;
                        case ReleaseAssetKind.PortableZip:
                            info.PortableDownloads += count;
                            info.TotalPackageDownloads += count;
                            break;
                    }
                }
            }

            list.Add(info);
        }

        return list;
    }

    public static ReleaseAssetKind ClassifyAsset(string fileName)
    {
        var lower = (fileName ?? string.Empty).Trim().ToLowerInvariant();
        if (lower.EndsWith(".exe", StringComparison.Ordinal))
            return ReleaseAssetKind.SetupExe;
        if (lower.EndsWith(".zip", StringComparison.Ordinal))
            return ReleaseAssetKind.PortableZip;
        return ReleaseAssetKind.Auxiliary;
    }

    public static DownloadStatisticsSnapshot BuildSnapshot(
        IReadOnlyList<ReleaseDownloadInfo> releases,
        DateTime fetchedAtUtc)
    {
        var sorted = releases
            .OrderByDescending(r => ParseVersionTuple(r.Version))
            .ThenByDescending(r => r.PublishedAtUtc)
            .ToList();

        var latest = sorted.FirstOrDefault();

        return new DownloadStatisticsSnapshot
        {
            SchemaVersion = 1,
            FetchedAtUtc = fetchedAtUtc,
            TotalDownloads = sorted.Sum(r => r.TotalPackageDownloads),
            SetupExeDownloads = sorted.Sum(r => r.SetupDownloads),
            PortableZipDownloads = sorted.Sum(r => r.PortableDownloads),
            LatestVersion = latest?.Version ?? AppUpdateService.AppVersion,
            LatestVersionDownloads = latest?.TotalPackageDownloads ?? 0,
            Releases = sorted
        };
    }

    public static string NormalizeVersionTag(string tag)
    {
        var s = (tag ?? string.Empty).Trim();
        if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            s = s[1..];
        return s.Trim();
    }

    public static (int Major, int Minor, int Patch) ParseVersionTuple(string version)
    {
        var clean = NormalizeVersionTag(version).Split('-')[0];
        var parts = clean.Split('.');
        int p0 = parts.Length > 0 && int.TryParse(parts[0], out var v0) ? v0 : 0;
        int p1 = parts.Length > 1 && int.TryParse(parts[1], out var v1) ? v1 : 0;
        int p2 = parts.Length > 2 && int.TryParse(parts[2], out var v2) ? v2 : 0;
        return (p0, p1, p2);
    }

    private void SaveCacheSafe(DownloadStatisticsSnapshot snapshot)
    {
        try
        {
            var json = JsonSerializer.Serialize(snapshot, JsonOpts);
            File.WriteAllText(_cacheFilePath, json, new UTF8Encoding(false));
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nije moguće sačuvati keš statistike preuzimanja: {ex.Message}");
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_ownsHttp)
        {
            try { _http.Dispose(); } catch { }
        }
    }
}
