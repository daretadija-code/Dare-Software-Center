using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using DareSoftwareCenter.Models;

namespace DareSoftwareCenter.Services;

/// <summary>
/// Provides full official manifest lookup, SHA256-verified installer download,
/// and Registry-based uninstallation when Microsoft WinGet is not installed.
/// </summary>
public sealed class DirectManifestFallbackService
{
    private readonly AppPaths _paths;
    private readonly LoggerService _logger;
    private readonly HttpClient _http;

    public DirectManifestFallbackService(AppPaths paths, LoggerService logger)
    {
        _paths = paths;
        _logger = logger;
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(45) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd($"DareSoftwareCenter/{AppUpdateService.AppVersion}");
    }

    public async Task<PackageDetails?> FetchOfficialManifestDetailsAsync(
        string packageId,
        string version,
        CancellationToken ct = default,
        bool preferSystemLocale = true)
    {
        if (string.IsNullOrWhiteSpace(packageId)) return null;
        var preferredLocales = preferSystemLocale ? WinGetService.BuildLocaleCandidates() : null;

        try
        {
            var segments = packageId.Split('.', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length < 2) return null;

            var firstLetter = char.ToLowerInvariant(segments[0][0]);
            var relPath = $"{firstLetter}/{string.Join('/', segments)}";

            // Try direct raw YAML for known version first (no GitHub API rate limit!)
            if (!string.IsNullOrWhiteSpace(version))
            {
                var baseUrl = $"https://raw.githubusercontent.com/microsoft/winget-pkgs/master/manifests/{relPath}/{Uri.EscapeDataString(version)}";
                var localeYaml = await TryGetStringAsync($"{baseUrl}/{packageId}.locale.en-US.yaml", ct);
                var installerYaml = await TryGetStringAsync($"{baseUrl}/{packageId}.installer.yaml", ct);
                var singleYaml = (localeYaml == null && installerYaml == null)
                    ? await TryGetStringAsync($"{baseUrl}/{packageId}.yaml", ct)
                    : null;

                if (localeYaml != null || installerYaml != null || singleYaml != null)
                {
                    return ParseManifestYaml(packageId, version, localeYaml ?? singleYaml ?? string.Empty, installerYaml ?? singleYaml ?? string.Empty, preferredLocales);
                }
            }

            // Fallback: list directory via GitHub Contents API to find latest folder
            var apiUrl = $"https://api.github.com/repos/microsoft/winget-pkgs/contents/manifests/{relPath}";
            var dirJson = await TryGetStringAsync(apiUrl, ct);
            if (!string.IsNullOrWhiteSpace(dirJson))
            {
                using var doc = JsonDocument.Parse(dirJson);
                var dirs = doc.RootElement.EnumerateArray()
                    .Where(e => e.TryGetProperty("type", out var t) && t.GetString() == "dir")
                    .Select(e => e.GetProperty("name").GetString() ?? "")
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .OrderByDescending(n => n, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                var latestDir = dirs.FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(latestDir))
                {
                    var baseUrl = $"https://raw.githubusercontent.com/microsoft/winget-pkgs/master/manifests/{relPath}/{Uri.EscapeDataString(latestDir)}";
                    var localeYaml = await TryGetStringAsync($"{baseUrl}/{packageId}.locale.en-US.yaml", ct);
                    var installerYaml = await TryGetStringAsync($"{baseUrl}/{packageId}.installer.yaml", ct);
                    var singleYaml = (localeYaml == null && installerYaml == null)
                        ? await TryGetStringAsync($"{baseUrl}/{packageId}.yaml", ct)
                        : null;
                    if (localeYaml != null || installerYaml != null || singleYaml != null)
                        return ParseManifestYaml(packageId, latestDir, localeYaml ?? singleYaml ?? string.Empty, installerYaml ?? singleYaml ?? string.Empty, preferredLocales);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nije moguće preuzeti zvanični manifest za {packageId}: {ex.Message}");
        }

        return null;
    }

    public async Task<(bool Success, string Message)> DownloadAndInstallDirectAsync(
        AppPackage package,
        bool silent,
        Action<string> onOutput,
        CancellationToken ct = default,
        bool useSystemLocale = true)
    {
        onOutput($"Rezervni režim bez WinGet-a: preuzimanje zvaničnog manifesta za {package.Id}...");
        var details = await FetchOfficialManifestDetailsAsync(package.Id, package.LatestVersion, ct, useSystemLocale);
        if (details == null || string.IsNullOrWhiteSpace(details.InstallerUrl))
        {
            return (false, "Nije pronađena direktna zvanična adresa instalera u Microsoft WinGet repozitorijumu. Preporučujemo da instalirate WinGet iz dijaloga Podešavanja.");
        }

        if (!Uri.TryCreate(details.InstallerUrl, UriKind.Absolute, out var uri)
            || !uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return (false, "Bezbednosna provera nije uspela: adresa instalera nije bezbedan HTTPS zvanični izvor.");
        }

        onOutput($"Pronađen zvanični HTTPS instaler: {details.InstallerUrl}");
        var fileName = Path.GetFileName(uri.LocalPath);
        if (string.IsNullOrWhiteSpace(fileName) || fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            fileName = $"{package.Id.Replace('.', '_')}_setup.exe";

        var localFile = Path.Combine(_paths.DownloadsDirectory, fileName);
        onOutput($"Preuzimanje datoteke: {fileName}...");

        using (var downloadHttp = new HttpClient { Timeout = TimeSpan.FromMinutes(10) })
        {
            downloadHttp.DefaultRequestHeaders.UserAgent.ParseAdd($"DareSoftwareCenter/{AppUpdateService.AppVersion}");
            using var resp = await downloadHttp.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct);
            resp.EnsureSuccessStatusCode();
            await using var input = await resp.Content.ReadAsStreamAsync(ct);
            await using var output = File.Create(localFile);
            await input.CopyToAsync(output, ct);
        }

        // Verify SHA256 if manifest provided one
        if (!string.IsNullOrWhiteSpace(details.InstallerSha256))
        {
            onOutput("Provera SHA-256 bezbednosnog potpisa preuzete datoteke...");
            await using var fs = File.OpenRead(localFile);
            var hashBytes = await SHA256.HashDataAsync(fs, ct);
            var actualHash = Convert.ToHexString(hashBytes);
            if (!string.Equals(actualHash, details.InstallerSha256.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                try { File.Delete(localFile); } catch { }
                return (false, $"Bezbednosna provera nije uspela! SHA-256 potpis ne odgovara zvaničnom manifestu (očekivano {details.InstallerSha256}, dobijeno {actualHash}).");
            }
            onOutput("SHA-256 provera uspešna.");
        }

        var ext = Path.GetExtension(localFile).ToLowerInvariant();
        if (ext == ".zip")
        {
            onOutput($"Preuzeta je ZIP arhiva: {localFile}. Otvaranje fascikle sa preuzetim fajlom...");
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{localFile}\"") { UseShellExecute = true });
            return (true, $"Zvanična ZIP arhiva je preuzeta i verifikovana u: {localFile}");
        }

        var psi = new ProcessStartInfo { UseShellExecute = true };
        if (ext == ".msi")
        {
            psi.FileName = "msiexec.exe";
            psi.Arguments = silent ? $"/i \"{localFile}\" /qn /norestart" : $"/i \"{localFile}\"";
        }
        else
        {
            psi.FileName = localFile;
            psi.Arguments = silent && !string.IsNullOrWhiteSpace(details.SilentSwitches)
                ? details.SilentSwitches
                : string.Empty;
        }

        onOutput($"Pokretanje zvaničnog instalera: {psi.FileName} {psi.Arguments}");
        using var proc = Process.Start(psi);
        if (proc == null)
            return (false, "Nije bilo moguće pokrenuti preuzeti instaler.");

        await proc.WaitForExitAsync(ct);
        var ok = proc.ExitCode == 0 || proc.ExitCode == 3010;
        onOutput($"Instaler završen sa izlaznim kodom: {proc.ExitCode}");
        return ok
            ? (true, $"Program {package.Name} je uspešno instaliran.")
            : (false, $"Instaler je završio sa izlaznim kodom {proc.ExitCode}.");
    }

    public async Task<(bool Success, string Message)> RunRegistryUninstallAsync(
        string uninstallCommand,
        Action<string> onOutput,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(uninstallCommand))
            return (false, "Komanda za deinstalaciju nije dostupna.");

        onOutput($"Pokretanje Windows deinstalacije: {uninstallCommand}");
        var (fileName, arguments) = SplitCommandLine(uninstallCommand);

        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            UseShellExecute = true
        };

        try
        {
            using var proc = Process.Start(psi);
            if (proc == null)
                return (false, "Nije bilo moguće pokrenuti program za deinstalaciju.");

            await proc.WaitForExitAsync(ct);
            onOutput($"Deinstalacija završena (kod: {proc.ExitCode}).");
            return proc.ExitCode == 0 || proc.ExitCode == 3010
                ? (true, "Program je uspešno deinstaliran.")
                : (false, $"Deinstalacija je završena sa kodom {proc.ExitCode}.");
        }
        catch (Exception ex)
        {
            return (false, $"Greška pri pokretanju deinstalacije: {ex.Message}");
        }
    }

    public static (string FileName, string Arguments) SplitCommandLine(string commandLine)
    {
        var trimmed = commandLine.Trim();
        if (trimmed.StartsWith('"'))
        {
            var endQuote = trimmed.IndexOf('"', 1);
            if (endQuote > 1)
            {
                var exe = trimmed.Substring(1, endQuote - 1);
                var args = trimmed.Substring(endQuote + 1).Trim();
                return (exe, args);
            }
        }

        // Check for MsiExec.exe or unquoted path containing .exe
        var exeIdx = trimmed.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (exeIdx > 0)
        {
            var splitAt = exeIdx + 4;
            var exe = trimmed.Substring(0, splitAt).Trim();
            var args = splitAt < trimmed.Length ? trimmed.Substring(splitAt).Trim() : string.Empty;
            return (exe, args);
        }

        var firstSpace = trimmed.IndexOf(' ');
        if (firstSpace > 0)
            return (trimmed.Substring(0, firstSpace), trimmed.Substring(firstSpace + 1).Trim());

        return (trimmed, string.Empty);
    }

    private async Task<string?> TryGetStringAsync(string url, CancellationToken ct)
    {
        try
        {
            using var resp = await _http.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode) return null;
            return await resp.Content.ReadAsStringAsync(ct);
        }
        catch
        {
            return null;
        }
    }

    private static PackageDetails ParseManifestYaml(
        string id,
        string version,
        string localeYaml,
        string installerYaml,
        IReadOnlyList<string>? preferredLocales = null)
    {
        var details = new PackageDetails
        {
            Id = id,
            Version = version,
            Name = ReadYamlScalar(localeYaml, "PackageName"),
            Publisher = ReadYamlScalar(localeYaml, "Publisher"),
            PublisherUrl = ReadYamlScalar(localeYaml, "PublisherUrl"),
            Homepage = ReadYamlScalar(localeYaml, "PackageUrl"),
            License = ReadYamlScalar(localeYaml, "License"),
            LicenseUrl = ReadYamlScalar(localeYaml, "LicenseUrl"),
            ShortDescription = ReadYamlScalar(localeYaml, "ShortDescription"),
            Description = ReadYamlScalar(localeYaml, "Description"),
            InstallerType = ReadYamlScalar(installerYaml, "InstallerType"),
            SilentSwitches = ReadYamlScalar(installerYaml, "Silent"),
            SourceNote = Localization.LocalizationService.Instance["Details.WinGetPkgsSource"]
        };

        if (string.IsNullOrWhiteSpace(details.Homepage))
            details.Homepage = details.PublisherUrl;
        if (string.IsNullOrWhiteSpace(details.Description))
            details.Description = details.ShortDescription;

        // Pick best x64 + system-locale installer entry from YAML
        var (url, sha, type) = PickBestInstaller(installerYaml, preferredLocales);
        details.InstallerUrl = url;
        details.InstallerSha256 = sha;
        if (!string.IsNullOrWhiteSpace(type))
            details.InstallerType = type;

        return details;
    }

    private static string ReadYamlScalar(string yaml, string key)
    {
        if (string.IsNullOrWhiteSpace(yaml)) return string.Empty;
        var match = Regex.Match(yaml, $@"(?m)^\s*{Regex.Escape(key)}:\s*(.+?)\s*$");
        if (!match.Success) return string.Empty;
        var val = match.Groups[1].Value.Trim();
        if (val == "|" || val == ">-" || val == "|-" || val == ">")
        {
            // Multi-line YAML block
            var startIdx = match.Index + match.Length;
            var lines = yaml.Substring(startIdx).Split('\n');
            var sb = new List<string>();
            foreach (var raw in lines.Skip(1))
            {
                var line = raw.TrimEnd('\r');
                if (string.IsNullOrWhiteSpace(line)) { sb.Add(string.Empty); continue; }
                if (!char.IsWhiteSpace(line[0])) break;
                sb.Add(line.Trim());
            }
            return string.Join(Environment.NewLine, sb).Trim();
        }
        return val.Trim('"', '\'');
    }

    public static (string Url, string Sha256, string Type) PickBestInstaller(
        string yaml,
        IReadOnlyList<string>? preferredLocales = null)
    {
        if (string.IsNullOrWhiteSpace(yaml)) return (string.Empty, string.Empty, string.Empty);

        var defaultLocale = ReadYamlScalar(yaml, "InstallerLocale");
        var blocks = Regex.Split(yaml, @"(?m)^\s*-\s+").Skip(1).ToList();
        string bestUrl = string.Empty, bestSha = string.Empty, bestType = string.Empty;
        int bestScore = int.MinValue;

        foreach (var b in blocks)
        {
            var urlMatch = Regex.Match(b, @"(?m)InstallerUrl:\s*(https?://\S+)");
            if (!urlMatch.Success) continue;

            var url = urlMatch.Groups[1].Value.Trim().Trim('"', '\'');
            var sha = Regex.Match(b, @"(?m)InstallerSha256:\s*([A-Fa-f0-9]{64})").Groups[1].Value.Trim();
            var arch = Regex.Match(b, @"(?m)Architecture:\s*(\S+)").Groups[1].Value.Trim().ToLowerInvariant();
            var type = Regex.Match(b, @"(?m)InstallerType:\s*(\S+)").Groups[1].Value.Trim().ToLowerInvariant();
            var locale = Regex.Match(b, @"(?m)InstallerLocale:\s*(\S+)").Groups[1].Value.Trim().Trim('"', '\'');
            if (string.IsNullOrWhiteSpace(locale)) locale = defaultLocale;

            int score = 0;
            if (arch == "x64") score += 100;
            else if (arch == "neutral") score += 60;
            else if (arch == "x86") score += 40;
            else if (arch == "arm64") score -= 50;

            if (type is "inno" or "nsis" or "nullsoft" or "msi" or "exe" or "burn" or "wix") score += 30;
            if (url.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || url.EndsWith(".msi", StringComparison.OrdinalIgnoreCase)) score += 20;

            // System language matching bonus
            if (preferredLocales is { Count: > 0 })
            {
                if (!string.IsNullOrWhiteSpace(locale))
                {
                    if (preferredLocales.Any(pl => pl.Equals(locale, StringComparison.OrdinalIgnoreCase)))
                        score += 55;
                    else
                    {
                        var langPrefix = locale.Split('-')[0];
                        if (preferredLocales.Any(pl => pl.Split('-')[0].Equals(langPrefix, StringComparison.OrdinalIgnoreCase)))
                            score += 40;
                        else if (locale.StartsWith("en", StringComparison.OrdinalIgnoreCase))
                            score += 10;
                    }
                }
                else
                {
                    // Locale-neutral/multilingual installer automatically adapts to Windows language
                    score += 25;
                }
            }

            if (score > bestScore)
            {
                bestScore = score;
                bestUrl = url;
                bestSha = sha;
                bestType = type;
            }
        }

        if (string.IsNullOrWhiteSpace(bestUrl))
        {
            bestUrl = ReadYamlScalar(yaml, "InstallerUrl");
            bestSha = ReadYamlScalar(yaml, "InstallerSha256");
            bestType = ReadYamlScalar(yaml, "InstallerType");
        }

        return (bestUrl, bestSha, bestType);
    }
}
