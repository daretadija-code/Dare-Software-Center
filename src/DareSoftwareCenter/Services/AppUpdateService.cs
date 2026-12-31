using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DareSoftwareCenter.Services;

public sealed class AppUpdateReleaseInfo
{
    public string TagName { get; init; } = string.Empty;
    public string Version { get; init; } = string.Empty;
    public string ReleaseName { get; init; } = string.Empty;
    public string ReleaseNotes { get; init; } = string.Empty;
    public string HtmlUrl { get; init; } = string.Empty;
    public DateTime? PublishedAtUtc { get; init; }
    public string PackageFileName { get; init; } = string.Empty;
    public string PackageDownloadUrl { get; init; } = string.Empty;
    public long PackageSizeBytes { get; init; }
    public string ExpectedSha256 { get; init; } = string.Empty;
    public bool IsPortablePackage { get; init; }
}

public sealed class AppUpdateCheckResult
{
    public bool Success { get; init; }
    public bool IsUpdateAvailable { get; init; }
    public string CurrentVersion { get; init; } = AppUpdateService.AppVersion;
    public AppUpdateReleaseInfo? LatestRelease { get; init; }
    public string? ErrorMessage { get; init; }
}

public sealed class AppUpdateDownloadResult
{
    public bool Success { get; init; }
    public string DownloadedFilePath { get; init; } = string.Empty;
    public string ComputedSha256 { get; init; } = string.Empty;
    public bool ChecksumVerified { get; init; }
    public string? ErrorMessage { get; init; }
}

public sealed class AppUpdateInstallResult
{
    public bool Success { get; init; }
    public bool ShouldExitApplication { get; init; }
    public string? ErrorMessage { get; init; }
}

/// <summary>
/// Checks official GitHub Releases for Dare Software Center, downloads matching
/// Setup EXE (installed mode) or Portable ZIP (portable mode), verifies SHA-256,
/// and applies the update cleanly while preserving user data.
/// </summary>
public sealed class AppUpdateService : IDisposable
{
    public const string AppVersion = "3.2";
    public const string RepoOwner = "daretadija-code";
    public const string RepoName = "Dare-Software-Center";
    public const string OfficialRepoUrl = "https://github.com/daretadija-code/Dare-Software-Center";
    public const string OfficialReleasesPageUrl = "https://github.com/daretadija-code/Dare-Software-Center/releases";
    public const string OfficialLatestReleasePageUrl = "https://github.com/daretadija-code/Dare-Software-Center/releases/latest";
    public const string OfficialLatestReleaseApiUrl = "https://api.github.com/repos/daretadija-code/Dare-Software-Center/releases/latest";
    public const string OfficialDirectManifestUrl = "https://github.com/daretadija-code/Dare-Software-Center/releases/latest/download/update-manifest.json";

    private static readonly Regex Sha256Regex = new(@"\b[0-9a-fA-F]{64}\b", RegexOptions.Compiled);

    private readonly AppPaths _paths;
    private readonly LoggerService _logger;
    private readonly HttpClient _http;
    private readonly bool _ownsHttp;
    private bool _disposed;

    public string CurrentVersion => AppVersion;
    public bool IsPortableMode => _paths.IsPortable;

    public AppUpdateService(AppPaths paths, LoggerService logger, HttpClient? httpClient = null)
    {
        _paths = paths;
        _logger = logger;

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
                MaxAutomaticRedirections = 10,
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli,
                ConnectTimeout = TimeSpan.FromSeconds(10)
            };
            _http = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromMinutes(10)
            };
            _http.DefaultRequestHeaders.UserAgent.Clear();
            _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("DareSoftwareCenter", AppVersion));
            _ownsHttp = true;
        }
    }

    public static bool IsTrustedOfficialDownloadUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
        if (!uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) return false;
        if (!uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase)) return false;

        var prefix = $"/{RepoOwner}/{RepoName}/releases/download/";
        return uri.AbsolutePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    public static bool TryParseVersion(string? raw, out Version version)
    {
        version = new Version(0, 0, 0);
        if (string.IsNullOrWhiteSpace(raw)) return false;

        var cleaned = raw.Trim();
        if (cleaned.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            cleaned = cleaned[1..];

        var dash = cleaned.IndexOfAny(['-', '+']);
        if (dash > 0) cleaned = cleaned[..dash];

        var parts = cleaned.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 2) cleaned += ".0";

        if (Version.TryParse(cleaned, out var parsed) && parsed is not null)
        {
            version = new Version(Math.Max(0, parsed.Major), Math.Max(0, parsed.Minor), Math.Max(0, parsed.Build));
            return true;
        }

        return false;
    }

    public static bool IsNewerVersion(string currentVersion, string latestVersion)
    {
        if (!TryParseVersion(currentVersion, out var cur)) return false;
        if (!TryParseVersion(latestVersion, out var lat)) return false;
        return lat > cur;
    }

    public async Task<AppUpdateCheckResult> CheckForUpdateAsync(CancellationToken ct = default)
    {
        try
        {
            AppUpdateReleaseInfo? release = null;
            string? apiError = null;

            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, OfficialLatestReleaseApiUrl);
                req.Headers.TryAddWithoutValidation("Accept", "application/vnd.github+json");
                using var resp = await _http.SendAsync(req, ct);
                if (resp.IsSuccessStatusCode)
                {
                    var json = await resp.Content.ReadAsStringAsync(ct);
                    release = ParseGitHubReleaseJson(json, _paths.IsPortable);

                    if (release is not null && string.IsNullOrWhiteSpace(release.ExpectedSha256))
                    {
                        var sha = await TryFetchExpectedSha256FromReleaseAsync(json, release.PackageFileName, ct);
                        if (!string.IsNullOrWhiteSpace(sha))
                        {
                            release = new AppUpdateReleaseInfo
                            {
                                TagName = release.TagName,
                                Version = release.Version,
                                ReleaseName = release.ReleaseName,
                                ReleaseNotes = release.ReleaseNotes,
                                HtmlUrl = release.HtmlUrl,
                                PublishedAtUtc = release.PublishedAtUtc,
                                PackageFileName = release.PackageFileName,
                                PackageDownloadUrl = release.PackageDownloadUrl,
                                PackageSizeBytes = release.PackageSizeBytes,
                                ExpectedSha256 = sha,
                                IsPortablePackage = release.IsPortablePackage
                            };
                        }
                    }
                }
                else
                {
                    apiError = $"GitHub API HTTP {(int)resp.StatusCode}";
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                apiError = ex.Message;
            }

            // Fallback to direct update-manifest.json (no GitHub API rate limit)
            if (release is null)
            {
                try
                {
                    using var mResp = await _http.GetAsync(OfficialDirectManifestUrl, ct);
                    if (mResp.IsSuccessStatusCode)
                    {
                        var manifestJson = await mResp.Content.ReadAsStringAsync(ct);
                        release = ParseDirectManifestJson(manifestJson, _paths.IsPortable);
                    }
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    apiError ??= ex.Message;
                }
            }

            if (release is null)
            {
                return new AppUpdateCheckResult
                {
                    Success = false,
                    CurrentVersion = CurrentVersion,
                    ErrorMessage = apiError ?? Localization.LocalizationService.Instance["AppUpdate.FetchFailed"]
                };
            }

            var isNewer = IsNewerVersion(CurrentVersion, release.Version);
            _logger.Info($"Provera ažuriranja programa: trenutna={CurrentVersion}, najnovija={release.Version}, dostupno={isNewer}");

            return new AppUpdateCheckResult
            {
                Success = true,
                IsUpdateAvailable = isNewer,
                CurrentVersion = CurrentVersion,
                LatestRelease = release
            };
        }
        catch (Exception ex)
        {
            _logger.Warn($"Provera ažuriranja programa nije uspela: {ex.Message}");
            return new AppUpdateCheckResult
            {
                Success = false,
                CurrentVersion = CurrentVersion,
                ErrorMessage = ex.Message
            };
        }
    }

    public static AppUpdateReleaseInfo? ParseGitHubReleaseJson(string json, bool preferPortable)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object) return null;

        var tag = root.TryGetProperty("tag_name", out var tp) ? (tp.GetString() ?? string.Empty).Trim() : string.Empty;
        var version = tag.TrimStart('v', 'V').Trim();
        if (string.IsNullOrWhiteSpace(version)) return null;

        var name = root.TryGetProperty("name", out var np) ? (np.GetString() ?? string.Empty).Trim() : $"Dare Software Center {version}";
        var body = root.TryGetProperty("body", out var bp) ? (bp.GetString() ?? string.Empty) : string.Empty;
        var htmlUrl = root.TryGetProperty("html_url", out var hp) ? (hp.GetString() ?? OfficialLatestReleasePageUrl) : OfficialLatestReleasePageUrl;

        DateTime? publishedAt = null;
        if (root.TryGetProperty("published_at", out var pubProp) &&
            DateTime.TryParse(pubProp.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var parsedPub))
        {
            publishedAt = parsedPub;
        }

        string pkgName = string.Empty;
        string pkgUrl = string.Empty;
        long pkgSize = 0;
        bool pickedPortable = preferPortable;

        if (root.TryGetProperty("assets", out var assetsProp) && assetsProp.ValueKind == JsonValueKind.Array)
        {
            string? exeName = null, exeUrl = null; long exeSize = 0;
            string? zipName = null, zipUrl = null; long zipSize = 0;

            foreach (var asset in assetsProp.EnumerateArray())
            {
                var aName = asset.TryGetProperty("name", out var an) ? (an.GetString() ?? string.Empty) : string.Empty;
                var aUrl = asset.TryGetProperty("browser_download_url", out var au) ? (au.GetString() ?? string.Empty) : string.Empty;
                var aSize = asset.TryGetProperty("size", out var asz) && asz.TryGetInt64(out var s) ? s : 0;

                if (aName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && exeUrl is null)
                {
                    exeName = aName; exeUrl = aUrl; exeSize = aSize;
                }
                else if (aName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && zipUrl is null)
                {
                    zipName = aName; zipUrl = aUrl; zipSize = aSize;
                }
            }

            if (preferPortable && zipUrl is not null)
            {
                pkgName = zipName!; pkgUrl = zipUrl; pkgSize = zipSize; pickedPortable = true;
            }
            else if (!preferPortable && exeUrl is not null)
            {
                pkgName = exeName!; pkgUrl = exeUrl; pkgSize = exeSize; pickedPortable = false;
            }
            else if (exeUrl is not null)
            {
                pkgName = exeName!; pkgUrl = exeUrl; pkgSize = exeSize; pickedPortable = false;
            }
            else if (zipUrl is not null)
            {
                pkgName = zipName!; pkgUrl = zipUrl; pkgSize = zipSize; pickedPortable = true;
            }
        }

        var expectedSha = ExtractSha256ForFile(body, pkgName);

        return new AppUpdateReleaseInfo
        {
            TagName = tag,
            Version = version,
            ReleaseName = name,
            ReleaseNotes = body,
            HtmlUrl = htmlUrl,
            PublishedAtUtc = publishedAt,
            PackageFileName = pkgName,
            PackageDownloadUrl = pkgUrl,
            PackageSizeBytes = pkgSize,
            ExpectedSha256 = expectedSha,
            IsPortablePackage = pickedPortable
        };
    }

    public static AppUpdateReleaseInfo? ParseDirectManifestJson(string json, bool preferPortable)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object) return null;

        var version = root.TryGetProperty("version", out var vp) ? (vp.GetString() ?? string.Empty).Trim() : string.Empty;
        if (string.IsNullOrWhiteSpace(version)) return null;

        var tag = root.TryGetProperty("tag", out var tp) ? (tp.GetString() ?? $"v{version}") : $"v{version}";
        var notes = root.TryGetProperty("notes", out var np) ? (np.GetString() ?? string.Empty) : string.Empty;
        var htmlUrl = root.TryGetProperty("releaseUrl", out var hp) ? (hp.GetString() ?? OfficialLatestReleasePageUrl) : OfficialLatestReleasePageUrl;

        var keyPrefix = preferPortable ? "portable" : "setup";
        if (!root.TryGetProperty(keyPrefix, out var pkgObj) || pkgObj.ValueKind != JsonValueKind.Object)
        {
            keyPrefix = preferPortable ? "setup" : "portable";
            if (!root.TryGetProperty(keyPrefix, out pkgObj) || pkgObj.ValueKind != JsonValueKind.Object)
                return null;
        }

        var fileName = pkgObj.TryGetProperty("fileName", out var fn) ? (fn.GetString() ?? string.Empty) : string.Empty;
        var url = pkgObj.TryGetProperty("downloadUrl", out var du) ? (du.GetString() ?? string.Empty) : string.Empty;
        var sha = pkgObj.TryGetProperty("sha256", out var sh) ? (sh.GetString() ?? string.Empty) : string.Empty;
        var size = pkgObj.TryGetProperty("sizeBytes", out var sz) && sz.TryGetInt64(out var s) ? s : 0;

        return new AppUpdateReleaseInfo
        {
            TagName = tag,
            Version = version,
            ReleaseName = $"Dare Software Center {version}",
            ReleaseNotes = notes,
            HtmlUrl = htmlUrl,
            PackageFileName = fileName,
            PackageDownloadUrl = url,
            PackageSizeBytes = size,
            ExpectedSha256 = sha,
            IsPortablePackage = keyPrefix == "portable"
        };
    }

    private async Task<string> TryFetchExpectedSha256FromReleaseAsync(string releaseJson, string targetFileName, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(targetFileName)) return string.Empty;
        try
        {
            using var doc = JsonDocument.Parse(releaseJson);
            if (!doc.RootElement.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
                return string.Empty;

            foreach (var asset in assets.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var n) ? (n.GetString() ?? string.Empty) : string.Empty;
                var url = asset.TryGetProperty("browser_download_url", out var u) ? (u.GetString() ?? string.Empty) : string.Empty;
                if (!IsTrustedOfficialDownloadUrl(url)) continue;

                if (name.Equals("SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase))
                {
                    var text = await _http.GetStringAsync(url, ct);
                    var found = ExtractSha256ForFile(text, targetFileName);
                    if (!string.IsNullOrWhiteSpace(found)) return found;
                }
                else if (name.Equals("update-manifest.json", StringComparison.OrdinalIgnoreCase))
                {
                    var text = await _http.GetStringAsync(url, ct);
                    var parsed = ParseDirectManifestJson(text, _paths.IsPortable);
                    if (parsed is not null && !string.IsNullOrWhiteSpace(parsed.ExpectedSha256))
                        return parsed.ExpectedSha256;
                }
            }
        }
        catch
        {
            // Optional integrity helper file
        }
        return string.Empty;
    }

    public static string ExtractSha256ForFile(string text, string fileName)
    {
        if (string.IsNullOrWhiteSpace(text) || string.IsNullOrWhiteSpace(fileName))
            return string.Empty;

        var normalizedTarget = fileName.Replace('.', ' ').Replace('_', ' ').Trim();
        foreach (var line in text.Split('\n'))
        {
            var trimmed = line.Trim();
            if (trimmed.Length < 64) continue;

            var normalizedLine = trimmed.Replace('.', ' ').Replace('_', ' ');
            if (trimmed.Contains(fileName, StringComparison.OrdinalIgnoreCase) ||
                normalizedLine.Contains(normalizedTarget, StringComparison.OrdinalIgnoreCase))
            {
                var m = Sha256Regex.Match(trimmed);
                if (m.Success) return m.Value.ToUpperInvariant();
            }
        }
        return string.Empty;
    }

    public async Task<AppUpdateDownloadResult> DownloadUpdateAsync(
        AppUpdateReleaseInfo release,
        IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        if (!IsTrustedOfficialDownloadUrl(release.PackageDownloadUrl))
        {
            return new AppUpdateDownloadResult
            {
                Success = false,
                ErrorMessage = Localization.LocalizationService.Instance["AppUpdate.UntrustedUrl"]
            };
        }

        var safeName = string.IsNullOrWhiteSpace(release.PackageFileName)
            ? (release.IsPortablePackage ? $"DareSoftwareCenter-{release.Version}-Portable.zip" : $"DareSoftwareCenter-{release.Version}-Setup.exe")
            : Path.GetFileName(release.PackageFileName);

        var destPath = Path.Combine(_paths.DownloadsDirectory, safeName);
        var tempPath = destPath + ".part";

        try
        {
            Directory.CreateDirectory(_paths.DownloadsDirectory);
            if (File.Exists(tempPath)) File.Delete(tempPath);

            using var resp = await _http.GetAsync(release.PackageDownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct);
            resp.EnsureSuccessStatusCode();

            var totalBytes = resp.Content.Headers.ContentLength ?? release.PackageSizeBytes;
            await using (var input = await resp.Content.ReadAsStreamAsync(ct))
            await using (var output = File.Create(tempPath))
            {
                var buffer = new byte[81920];
                long readTotal = 0;
                int read;
                while ((read = await input.ReadAsync(buffer, ct)) > 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, read), ct);
                    readTotal += read;
                    if (totalBytes > 0)
                    {
                        var pct = Math.Clamp(readTotal * 100.0 / totalBytes, 0.0, 100.0);
                        progress?.Report(pct);
                    }
                }
            }

            string computedSha;
            await using (var fs = File.OpenRead(tempPath))
            {
                var hashBytes = await SHA256.HashDataAsync(fs, ct);
                computedSha = Convert.ToHexString(hashBytes);
            }

            var verified = false;
            if (!string.IsNullOrWhiteSpace(release.ExpectedSha256))
            {
                if (!computedSha.Equals(release.ExpectedSha256.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    try { File.Delete(tempPath); } catch { }
                    return new AppUpdateDownloadResult
                    {
                        Success = false,
                        ComputedSha256 = computedSha,
                        ErrorMessage = Localization.LocalizationService.Instance["AppUpdate.Sha256Mismatch"]
                    };
                }
                verified = true;
            }

            if (File.Exists(destPath)) File.Delete(destPath);
            File.Move(tempPath, destPath);
            progress?.Report(100.0);

            _logger.Info($"Preuzeto ažuriranje {release.Version}: {destPath} (SHA256={computedSha}, verifikovano={verified})");

            return new AppUpdateDownloadResult
            {
                Success = true,
                DownloadedFilePath = destPath,
                ComputedSha256 = computedSha,
                ChecksumVerified = verified
            };
        }
        catch (Exception ex)
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
            _logger.Error("Greška pri preuzimanju ažuriranja programa.", ex);
            return new AppUpdateDownloadResult
            {
                Success = false,
                ErrorMessage = ex.Message
            };
        }
    }

    public bool OpenManualDownloadPage(string? specificReleaseUrl = null)
    {
        var url = !string.IsNullOrWhiteSpace(specificReleaseUrl)
                  && specificReleaseUrl.StartsWith(OfficialRepoUrl, StringComparison.OrdinalIgnoreCase)
            ? specificReleaseUrl
            : OfficialLatestReleasePageUrl;

        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            _logger.Info($"Otvorena stranica za ručno preuzimanje: {url}");
            return true;
        }
        catch (Exception ex)
        {
            _logger.Error("Nije moguće otvoriti stranicu za ručno preuzimanje.", ex);
            return false;
        }
    }

    public AppUpdateInstallResult LaunchUpdateInstall(
        AppUpdateReleaseInfo release,
        string downloadedFilePath,
        string languageCode)
    {
        try
        {
            if (!File.Exists(downloadedFilePath))
                return new AppUpdateInstallResult { Success = false, ErrorMessage = Localization.LocalizationService.Instance["AppUpdate.FileMissing"] };

            if (release.IsPortablePackage || downloadedFilePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                return LaunchPortableZipUpdate(downloadedFilePath);
            }

            return LaunchSilentSetupUpdate(downloadedFilePath, languageCode);
        }
        catch (Exception ex)
        {
            _logger.Error("Greška pri pokretanju instalacije ažuriranja.", ex);
            return new AppUpdateInstallResult { Success = false, ErrorMessage = ex.Message };
        }
    }

    private AppUpdateInstallResult LaunchSilentSetupUpdate(string setupExePath, string languageCode)
    {
        var installDir = _paths.BaseDirectory.TrimEnd('\\');
        var innoLang = languageCode.StartsWith("sr", StringComparison.OrdinalIgnoreCase)
                       || languageCode.Equals("hr", StringComparison.OrdinalIgnoreCase)
                       || languageCode.Equals("bs", StringComparison.OrdinalIgnoreCase)
            ? "serbian"
            : "english";
        var exeToRestart = Path.Combine(installDir, "DareSoftwareCenter.exe");
        var currentPid = Environment.ProcessId;
        var helperScript = Path.Combine(Path.GetTempPath(), $"dsc_update_setup_{Guid.NewGuid():N}.ps1");

        var script = $$""""
$ErrorActionPreference = 'SilentlyContinue'
$pidToWait = {{currentPid}}
for ($i = 0; $i -lt 40; $i++) {
    if (-not (Get-Process -Id $pidToWait -ErrorAction SilentlyContinue)) { break }
    Start-Sleep -Milliseconds 250
}
$setupPath = '{{EscapePsSingleQuoted(setupExePath)}}'
$installDir = '{{EscapePsSingleQuoted(installDir)}}'
$argsList = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /CLOSEAPPLICATIONS /FORCECLOSEAPPLICATIONS /LANG={{innoLang}} /DIR=`"$installDir`""
$p = Start-Process -FilePath $setupPath -ArgumentList $argsList -Wait -PassThru
$exe = '{{EscapePsSingleQuoted(exeToRestart)}}'
if (Test-Path $exe) {
    Start-Process -FilePath $exe -WorkingDirectory $installDir
}
Remove-Item -LiteralPath $MyInvocation.MyCommand.Path -Force -ErrorAction SilentlyContinue
"""";
        File.WriteAllText(helperScript, script, new UTF8Encoding(false));

        Process.Start(new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{helperScript}\"",
            UseShellExecute = false,
            CreateNoWindow = true
        });

        _logger.Info($"Pokrenuto automatsko ažuriranje instalirane verzije ({setupExePath}).");
        return new AppUpdateInstallResult { Success = true, ShouldExitApplication = true };
    }

    private AppUpdateInstallResult LaunchPortableZipUpdate(string zipPath)
    {
        var stagingDir = Path.Combine(Path.GetTempPath(), $"dsc_portable_stage_{Guid.NewGuid():N}");
        Directory.CreateDirectory(stagingDir);
        ZipFile.ExtractToDirectory(zipPath, stagingDir, overwriteFiles: true);

        var stagedExe = Path.Combine(stagingDir, "DareSoftwareCenter.exe");
        if (!File.Exists(stagedExe))
        {
            try { Directory.Delete(stagingDir, true); } catch { }
            return new AppUpdateInstallResult
            {
                Success = false,
                ErrorMessage = Localization.LocalizationService.Instance["AppUpdate.PortableMissingExe"]
            };
        }

        var targetDir = _paths.BaseDirectory.TrimEnd('\\');
        var currentPid = Environment.ProcessId;
        var helperScript = Path.Combine(Path.GetTempPath(), $"dsc_update_portable_{Guid.NewGuid():N}.ps1");

        var script = $$"""
$ErrorActionPreference = 'SilentlyContinue'
$pidToWait = {{currentPid}}
for ($i = 0; $i -lt 50; $i++) {
    if (-not (Get-Process -Id $pidToWait -ErrorAction SilentlyContinue)) { break }
    Start-Sleep -Milliseconds 250
}
Start-Sleep -Milliseconds 500
$staging = '{{EscapePsSingleQuoted(stagingDir)}}'
$target  = '{{EscapePsSingleQuoted(targetDir)}}'
Get-ChildItem -LiteralPath $staging -Force | ForEach-Object {
    if ($_.Name -ieq 'UserData' -or $_.Name -ieq 'portable.flag') { return }
    $dest = Join-Path $target $_.Name
    Copy-Item -LiteralPath $_.FullName -Destination $dest -Recurse -Force
}
$exe = Join-Path $target 'DareSoftwareCenter.exe'
if (Test-Path $exe) {
    Start-Process -FilePath $exe -WorkingDirectory $target
}
Remove-Item -LiteralPath $staging -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item -LiteralPath $MyInvocation.MyCommand.Path -Force -ErrorAction SilentlyContinue
""";
        File.WriteAllText(helperScript, script, new UTF8Encoding(false));

        Process.Start(new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{helperScript}\"",
            UseShellExecute = false,
            CreateNoWindow = true
        });

        _logger.Info($"Pokrenuto automatsko ažuriranje Portable verzije ({zipPath}).");
        return new AppUpdateInstallResult { Success = true, ShouldExitApplication = true };
    }

    private static string EscapePsSingleQuoted(string input) => input.Replace("'", "''");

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
