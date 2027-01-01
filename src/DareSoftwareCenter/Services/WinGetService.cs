using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using DareSoftwareCenter.Models;

namespace DareSoftwareCenter.Services;

public sealed class WinGetStatus
{
    public bool IsAvailable { get; init; }
    public string Version { get; init; } = string.Empty;
    public string ExecutablePath { get; init; } = string.Empty;
    public string DiagnosticMessage { get; init; } = string.Empty;
}

public sealed class WinGetService
{
    private readonly LoggerService _logger;
    private readonly AppPaths _paths;

    public WinGetStatus CurrentStatus { get; private set; } = new();

    public WinGetService(AppPaths paths, LoggerService logger)
    {
        _paths = paths;
        _logger = logger;
    }

    public async Task<WinGetStatus> CheckAvailabilityAsync(CancellationToken ct = default)
    {
        var exe = ResolveWinGetExecutable();
        if (string.IsNullOrEmpty(exe))
        {
            CurrentStatus = new WinGetStatus
            {
                IsAvailable = false,
                DiagnosticMessage = Localization.LocalizationService.Instance["WinGetDiag.NotFound"]
            };
            return CurrentStatus;
        }

        try
        {
            var (code, output) = await RunCaptureAsync(exe, "--version", ct);
            var ver = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .LastOrDefault(l => l.Trim().StartsWith("v", StringComparison.OrdinalIgnoreCase))?.Trim() ?? string.Empty;

            if (code == 0 && !string.IsNullOrWhiteSpace(ver))
            {
                CurrentStatus = new WinGetStatus
                {
                    IsAvailable = true,
                    Version = ver,
                    ExecutablePath = exe,
                    DiagnosticMessage = Localization.LocalizationService.Instance.Format("WinGetDiag.Ready", ver)
                };
                _logger.Info($"WinGet detektovan: {ver} ({exe})");
                return CurrentStatus;
            }

            CurrentStatus = new WinGetStatus
            {
                IsAvailable = false,
                ExecutablePath = exe,
                DiagnosticMessage = Localization.LocalizationService.Instance.Format("WinGetDiag.BadResponse", code)
            };
        }
        catch (Exception ex)
        {
            CurrentStatus = new WinGetStatus
            {
                IsAvailable = false,
                ExecutablePath = exe,
                DiagnosticMessage = Localization.LocalizationService.Instance.Format("WinGetDiag.Unavailable", ex.Message)
            };
        }

        return CurrentStatus;
    }

    public async Task<List<InstalledApp>> ListInstalledAsync(CancellationToken ct = default)
    {
        if (!CurrentStatus.IsAvailable)
            await CheckAvailabilityAsync(ct);
        if (!CurrentStatus.IsAvailable)
            return new List<InstalledApp>();

        var (_, output) = await RunCaptureAsync(
            CurrentStatus.ExecutablePath,
            "list --accept-source-agreements --disable-interactivity",
            ct);

        return ParseWinGetListOutput(output);
    }

    public async Task<List<UpdatableApp>> ListUpgradesAsync(CancellationToken ct = default)
    {
        if (!CurrentStatus.IsAvailable)
            await CheckAvailabilityAsync(ct);
        if (!CurrentStatus.IsAvailable)
            return new List<UpdatableApp>();

        var (_, output) = await RunCaptureAsync(
            CurrentStatus.ExecutablePath,
            "upgrade --accept-source-agreements --disable-interactivity",
            ct);

        return ParseWinGetUpgradeOutput(output);
    }

    public async Task<List<AppPackage>> LiveSearchAsync(string query, CancellationToken ct = default)
    {
        if (!CurrentStatus.IsAvailable || string.IsNullOrWhiteSpace(query))
            return new List<AppPackage>();

        var safeQuery = EscapeArg(query.Trim());
        var (_, output) = await RunCaptureAsync(
            CurrentStatus.ExecutablePath,
            $"search {safeQuery} --source winget --accept-source-agreements --disable-interactivity",
            ct);

        return ParseWinGetSearchOutput(output);
    }

    public async Task<PackageDetails?> ShowPackageDetailsAsync(string packageId, CancellationToken ct = default)
    {
        if (!CurrentStatus.IsAvailable || string.IsNullOrWhiteSpace(packageId))
            return null;

        var (_, output) = await RunCaptureAsync(
            CurrentStatus.ExecutablePath,
            $"show --id {EscapeArg(packageId)} --exact --accept-source-agreements --disable-interactivity",
            ct);

        return ParseWinGetShowOutput(packageId, output);
    }

    public static IReadOnlyList<string> BuildLocaleCandidates(string? uiCultureName = null)
    {
        var name = string.IsNullOrWhiteSpace(uiCultureName)
            ? System.Globalization.CultureInfo.CurrentUICulture.Name
            : uiCultureName.Trim();

        var list = new List<string>();
        if (string.IsNullOrWhiteSpace(name))
            return list;

        void AddUnique(string val)
        {
            if (!string.IsNullOrWhiteSpace(val) && !list.Contains(val, StringComparer.OrdinalIgnoreCase))
                list.Add(val);
        }

        AddUnique(name);

        var parts = name.Split('-', StringSplitOptions.RemoveEmptyEntries);
        // e.g. sr-Latn-RS -> also try sr-RS and sr
        if (parts.Length == 3)
        {
            AddUnique($"{parts[0]}-{parts[2]}");
            AddUnique(parts[0]);
        }
        else if (parts.Length == 2)
        {
            AddUnique(parts[0]);
        }

        return list;
    }

    public static bool IsUpgradeNotTrackedByWinGet(int exitCode, string summary)
    {
        // -1978335189 (0x8A15002B) = UPDATE_NOT_APPLICABLE / no upgrade found
        // -1978335212 (0x8A150014) = NO_APPLICATIONS_FOUND
        if (exitCode == -1978335189 || exitCode == -1978335212)
            return true;

        var s = summary ?? string.Empty;
        return s.Contains("No installed package found", StringComparison.OrdinalIgnoreCase)
            || s.Contains("No applicable upgrade", StringComparison.OrdinalIgnoreCase)
            || s.Contains("No available upgrade", StringComparison.OrdinalIgnoreCase)
            || s.Contains("Nije pronađen instalirani paket", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsNoApplicableInstallerForLocale(int exitCode, string summary)
    {
        // 0x8A150010 (-1978335216) = APPINSTALLER_CLI_ERROR_NO_APPLICABLE_INSTALLER
        // 0x8A150014 (-1978335212) = APPINSTALLER_CLI_ERROR_NO_APPLICABLE_PACKAGE / locale mismatch
        if (exitCode == -1978335216 || exitCode == -1978335212)
            return true;

        var s = summary ?? string.Empty;
        return s.Contains("No applicable installer", StringComparison.OrdinalIgnoreCase)
            || s.Contains("no applicable", StringComparison.OrdinalIgnoreCase)
            || s.Contains("nije pronađen odgovarajući", StringComparison.OrdinalIgnoreCase)
            || s.Contains("locale", StringComparison.OrdinalIgnoreCase);
    }

    public async Task<(bool Success, int ExitCode, string Summary)> InstallPackageAsync(
        string packageId,
        bool silent,
        string scope,
        Action<string> onOutput,
        CancellationToken ct = default,
        bool useSystemLocale = true,
        string? version = null)
    {
        var baseArgs = new StringBuilder();
        baseArgs.Append($"install --id {EscapeArg(packageId)} --exact --accept-package-agreements --accept-source-agreements");
        if (!string.IsNullOrWhiteSpace(version))
            baseArgs.Append($" --version {EscapeArg(version.Trim())}");
        baseArgs.Append(silent ? " --silent --disable-interactivity" : " --interactive");
        if (scope is "user" or "machine")
            baseArgs.Append($" --scope {scope}");

        if (useSystemLocale)
        {
            var locales = BuildLocaleCandidates();
            if (locales.Count > 0)
            {
                onOutput($"Prepoznat jezik Windows sistema: {locales[0]} — pokušaj instalacije na jeziku sistema...");
                foreach (var loc in locales)
                {
                    var res = await RunStreamingOperationAsync($"{baseArgs} --locale {EscapeArg(loc)}", onOutput, ct);
                    if (res.Success)
                        return res;
                    if (!IsNoApplicableInstallerForLocale(res.ExitCode, res.Summary))
                        return res;
                }
                onOutput("Paket nema zaseban instaler za jezik sistema — prelazak na podrazumevani/višejezični instaler...");
            }
        }

        return await RunStreamingOperationAsync(baseArgs.ToString(), onOutput, ct);
    }

    public async Task<(bool Success, int ExitCode, string Summary)> UpgradePackageAsync(
        string packageId,
        bool silent,
        Action<string> onOutput,
        CancellationToken ct = default,
        bool useSystemLocale = true)
    {
        var baseArgs = new StringBuilder();
        baseArgs.Append($"upgrade --id {EscapeArg(packageId)} --exact --accept-package-agreements --accept-source-agreements");
        baseArgs.Append(silent ? " --silent --disable-interactivity" : " --interactive");

        if (useSystemLocale)
        {
            var locales = BuildLocaleCandidates();
            if (locales.Count > 0)
            {
                foreach (var loc in locales)
                {
                    var res = await RunStreamingOperationAsync($"{baseArgs} --locale {EscapeArg(loc)}", onOutput, ct);
                    if (res.Success)
                        return res;
                    if (!IsNoApplicableInstallerForLocale(res.ExitCode, res.Summary))
                        return res;
                }
                onOutput("Prelazak na podrazumevani instaler za ažuriranje...");
            }
        }

        return await RunStreamingOperationAsync(baseArgs.ToString(), onOutput, ct);
    }

    public async Task<(bool Success, int ExitCode, string Summary)> UninstallPackageAsync(
        string packageId,
        bool silent,
        Action<string> onOutput,
        CancellationToken ct = default)
    {
        var args = new StringBuilder();
        args.Append($"uninstall --id {EscapeArg(packageId)} --exact --accept-source-agreements");
        args.Append(silent ? " --silent --disable-interactivity" : " --interactive");

        return await RunStreamingOperationAsync(args.ToString(), onOutput, ct);
    }

    public async Task<(bool Success, string Message)> InstallOrRepairWinGetAsync(
        Action<string> onOutput,
        CancellationToken ct = default)
    {
        try
        {
            var msixPath = Path.Combine(_paths.DownloadsDirectory, "Microsoft.DesktopAppInstaller_8wekyb3d8bbwe.msixbundle");
            onOutput("Preuzimanje zvaničnog Microsoft App Installer (WinGet) paketa sa https://aka.ms/getwinget ...");

            using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) })
            {
                http.DefaultRequestHeaders.UserAgent.ParseAdd($"DareSoftwareCenter/{AppUpdateService.AppVersion}");
                using var resp = await http.GetAsync("https://aka.ms/getwinget", HttpCompletionOption.ResponseHeadersRead, ct);
                resp.EnsureSuccessStatusCode();
                await using var input = await resp.Content.ReadAsStreamAsync(ct);
                await using var output = File.Create(msixPath);
                await input.CopyToAsync(output, ct);
            }

            onOutput("Instalacija Microsoft App Installer (WinGet) putem PowerShell Add-AppxPackage...");
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -Command \"Add-AppxPackage -Path '{msixPath.Replace("'", "''")}'\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            using var proc = Process.Start(psi);
            if (proc == null)
                return (false, "Nije moguće pokrenuti PowerShell za instalaciju WinGet-a.");

            var stdout = await proc.StandardOutput.ReadToEndAsync(ct);
            var stderr = await proc.StandardError.ReadToEndAsync(ct);
            await proc.WaitForExitAsync(ct);

            if (!string.IsNullOrWhiteSpace(stdout)) onOutput(stdout.Trim());
            if (!string.IsNullOrWhiteSpace(stderr)) onOutput(stderr.Trim());

            await CheckAvailabilityAsync(ct);
            if (CurrentStatus.IsAvailable)
            {
                return (true, $"Microsoft WinGet ({CurrentStatus.Version}) je uspešno instaliran i spreman za rad!");
            }

            return (proc.ExitCode == 0,
                proc.ExitCode == 0
                    ? "Paket je instaliran. Ako WinGet još nije registrovan, ponovo pokrenite aplikaciju."
                    : $"Instalacija WinGet-a nije uspela (kod {proc.ExitCode}). Pokušajte putem Microsoft Store dugmeta.");
        }
        catch (Exception ex)
        {
            return (false, $"Greška pri instalaciji WinGet-a: {ex.Message}");
        }
    }

    private async Task<(bool Success, int ExitCode, string Summary)> RunStreamingOperationAsync(
        string arguments,
        Action<string> onOutput,
        CancellationToken ct)
    {
        if (!CurrentStatus.IsAvailable)
            await CheckAvailabilityAsync(ct);
        if (!CurrentStatus.IsAvailable)
            return (false, -1, Localization.LocalizationService.Instance["Queue.WinGetUnavailable"]);

        onOutput($"> winget {arguments}");
        var psi = new ProcessStartInfo
        {
            FileName = CurrentStatus.ExecutablePath,
            Arguments = arguments,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        using var proc = new Process { StartInfo = psi };
        proc.Start();

        using var reg = ct.Register(() =>
        {
            try
            {
                if (!proc.HasExited)
                    proc.Kill(entireProcessTree: true);
            }
            catch { }
        });

        var lastMeaningfulLine = string.Empty;
        var outTask = ReadLinesAsync(proc.StandardOutput, line =>
        {
            var cleaned = CleanConsoleLine(line);
            if (string.IsNullOrWhiteSpace(cleaned)) return;
            lastMeaningfulLine = cleaned;
            onOutput(cleaned);
        }, ct);

        var errTask = ReadLinesAsync(proc.StandardError, line =>
        {
            var cleaned = CleanConsoleLine(line);
            if (!string.IsNullOrWhiteSpace(cleaned))
                onOutput(cleaned);
        }, ct);

        await Task.WhenAll(outTask, errTask, proc.WaitForExitAsync(ct));

        // WinGet success codes: 0 = OK, -1978335189 = already installed / no applicable upgrade
        var code = proc.ExitCode;
        var ok = code == 0 || code == 3010;
        var loc = Localization.LocalizationService.Instance;
        var summary = ok
            ? (string.IsNullOrWhiteSpace(lastMeaningfulLine) ? loc["Queue.OpSucceeded"] : lastMeaningfulLine)
            : (string.IsNullOrWhiteSpace(lastMeaningfulLine) ? loc.Format("Queue.OpExitedWithCode", code) : $"{lastMeaningfulLine} ({code})");

        return (ok, code, summary);
    }

    private static async Task ReadLinesAsync(StreamReader reader, Action<string> onLine, CancellationToken ct)
    {
        var buffer = new char[512];
        var sb = new StringBuilder();
        while (!ct.IsCancellationRequested)
        {
            int read;
            try
            {
                read = await reader.ReadAsync(buffer, 0, buffer.Length);
            }
            catch
            {
                break;
            }
            if (read == 0) break;

            for (int i = 0; i < read; i++)
            {
                var ch = buffer[i];
                if (ch == '\n' || ch == '\r')
                {
                    if (sb.Length > 0)
                    {
                        onLine(sb.ToString());
                        sb.Clear();
                    }
                }
                else
                {
                    sb.Append(ch);
                }
            }
        }
        if (sb.Length > 0)
            onLine(sb.ToString());
    }

    private static async Task<(int ExitCode, string Output)> RunCaptureAsync(string fileName, string arguments, CancellationToken ct)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        using var proc = new Process { StartInfo = psi };
        proc.Start();

        using var reg = ct.Register(() =>
        {
            try { if (!proc.HasExited) proc.Kill(entireProcessTree: true); } catch { }
        });

        var stdoutTask = proc.StandardOutput.ReadToEndAsync(ct);
        var stderrTask = proc.StandardError.ReadToEndAsync(ct);
        await Task.WhenAll(stdoutTask, stderrTask, proc.WaitForExitAsync(ct));

        return (proc.ExitCode, stdoutTask.Result);
    }

    private static string ResolveWinGetExecutable()
    {
        var localAlias = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft", "WindowsApps", "winget.exe");
        if (File.Exists(localAlias))
            return localAlias;

        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var candidate = Path.Combine(dir.Trim(), "winget.exe");
                if (File.Exists(candidate))
                    return candidate;
            }
            catch { }
        }

        return string.Empty;
    }

    // ==================== ROBUST WINGET TABLE PARSERS ====================

    public static List<InstalledApp> ParseWinGetListOutput(string output)
    {
        var rows = ParseFixedWidthTable(output);
        var list = new List<InstalledApp>(rows.Count);

        foreach (var cols in rows)
        {
            if (cols.Count < 3) continue;
            var name = cols[0].Trim();
            var id = cols[1].Trim();
            var version = cols[2].Trim();
            var available = cols.Count >= 4 ? cols[3].Trim() : string.Empty;
            var source = cols.Count >= 5 ? cols[4].Trim() : string.Empty;

            // Handle 4-column variant where Available column is absent (Name, Id, Version, Source)
            if (cols.Count == 4 && (available.Equals("winget", StringComparison.OrdinalIgnoreCase)
                                    || available.Equals("msstore", StringComparison.OrdinalIgnoreCase)))
            {
                source = available;
                available = string.Empty;
            }

            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(id))
                continue;
            if (id.StartsWith("---") || name.StartsWith("---"))
                continue;

            list.Add(new InstalledApp
            {
                Name = name,
                WingetId = id,
                Version = version,
                AvailableVersion = available,
                Source = string.IsNullOrWhiteSpace(source) ? "winget" : source,
                FromWinGet = true
            });
        }

        return list;
    }

    public static List<UpdatableApp> ParseWinGetUpgradeOutput(string output)
    {
        var rows = ParseFixedWidthTable(output);
        var list = new List<UpdatableApp>(rows.Count);

        foreach (var cols in rows)
        {
            if (cols.Count < 4) continue;
            var name = cols[0].Trim();
            var id = cols[1].Trim();
            var currentVer = cols[2].Trim();
            var availableVer = cols[3].Trim();
            var source = cols.Count >= 5 ? cols[4].Trim() : "winget";

            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(availableVer))
                continue;
            if (id.Contains(' ') && !id.StartsWith("ARP\\", StringComparison.OrdinalIgnoreCase))
                continue;
            if (currentVer.Equals("Unknown", StringComparison.OrdinalIgnoreCase))
                continue;

            list.Add(new UpdatableApp
            {
                Name = name,
                Id = id,
                CurrentVersion = currentVer,
                AvailableVersion = availableVer,
                Source = string.IsNullOrWhiteSpace(source) ? "winget" : source
            });
        }

        return list;
    }

    public static List<AppPackage> ParseWinGetSearchOutput(string output)
    {
        var rows = ParseFixedWidthTable(output);
        var list = new List<AppPackage>(rows.Count);

        foreach (var cols in rows)
        {
            if (cols.Count < 3) continue;
            var name = cols[0].Trim();
            var id = cols[1].Trim();
            var version = cols[2].Trim();

            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(id))
                continue;

            var publisher = CategoryClassifier.DeriveCleanPublisher(id, string.Empty);
            var (catId, rank, summary) = CategoryClassifier.Classify(id, name, publisher, string.Empty, string.Empty, string.Empty);

            list.Add(new AppPackage
            {
                Id = id,
                Name = name,
                Publisher = publisher,
                LatestVersion = version,
                CategoryId = catId,
                CategoryName = Localization.LocalizationService.Instance[$"Cat.{catId}"],
                Summary = summary,
                FeaturedRank = rank
            });
        }

        return list;
    }

    public static PackageDetails? ParseWinGetShowOutput(string packageId, string output)
    {
        if (string.IsNullOrWhiteSpace(output)) return null;

        var details = new PackageDetails
        {
            Id = packageId,
            SourceNote = Localization.LocalizationService.Instance["Details.WinGetLiveSource"]
        };

        var lines = output.Replace("\r\n", "\n").Split('\n');
        bool inDescription = false;
        bool inTags = false;
        var descLines = new List<string>();
        var tags = new List<string>();

        foreach (var raw in lines)
        {
            var line = raw.TrimEnd();
            if (string.IsNullOrWhiteSpace(line))
            {
                if (inDescription) descLines.Add(string.Empty);
                continue;
            }

            if (line.StartsWith("Found ", StringComparison.OrdinalIgnoreCase) && line.Contains('['))
            {
                var bracketIdx = line.LastIndexOf('[');
                details.Name = line.Substring(6, bracketIdx - 6).Trim();
                continue;
            }

            if (char.IsWhiteSpace(line[0]))
            {
                if (inDescription)
                {
                    descLines.Add(line.Trim());
                    continue;
                }
                if (inTags)
                {
                    tags.Add(line.Trim());
                    continue;
                }
            }
            else
            {
                inDescription = false;
                inTags = false;
            }

            var colon = line.IndexOf(':');
            if (colon <= 0) continue;

            var key = line.Substring(0, colon).Trim();
            var val = line.Substring(colon + 1).Trim();

            switch (key.ToLowerInvariant())
            {
                case "version":
                case "verzija":
                    details.Version = val; break;
                case "publisher":
                case "izdavač":
                    details.Publisher = val; break;
                case "publisher url":
                    details.PublisherUrl = val; break;
                case "homepage":
                case "matična stranica":
                    details.Homepage = val; break;
                case "license":
                case "licenca":
                    details.License = val; break;
                case "license url":
                    details.LicenseUrl = val; break;
                case "description":
                case "opis":
                    if (!string.IsNullOrWhiteSpace(val))
                        descLines.Add(val);
                    inDescription = true;
                    break;
                case "tags":
                case "oznake":
                    inTags = true;
                    if (!string.IsNullOrWhiteSpace(val))
                        tags.Add(val);
                    break;
                case "installer type":
                case "tip instalera":
                    details.InstallerType = val; break;
                case "installer url":
                    details.InstallerUrl = val; break;
                case "installer sha256":
                    details.InstallerSha256 = val; break;
            }
        }

        if (descLines.Count > 0)
            details.Description = string.Join(Environment.NewLine, descLines).Trim();
        if (tags.Count > 0)
            details.Tags = string.Join(", ", tags);
        if (string.IsNullOrWhiteSpace(details.Homepage))
            details.Homepage = details.PublisherUrl;

        return string.IsNullOrWhiteSpace(details.Name) && string.IsNullOrWhiteSpace(details.Publisher) && string.IsNullOrWhiteSpace(details.Description)
            ? null
            : details;
    }

    public static List<List<string>> ParseFixedWidthTable(string rawOutput)
    {
        var result = new List<List<string>>();
        if (string.IsNullOrWhiteSpace(rawOutput))
            return result;

        // Normalize carriage returns: keep only the final overwritten content on each line
        var rawLines = rawOutput.Split('\n');
        var lines = new List<string>(rawLines.Length);
        foreach (var rl in rawLines)
        {
            var segments = rl.Split('\r');
            var finalSeg = segments.LastOrDefault(s => !string.IsNullOrWhiteSpace(s)) ?? string.Empty;
            lines.Add(finalSeg);
        }

        // Find separator line (e.g. "------------------------------------------------")
        int sepIndex = -1;
        for (int i = 1; i < lines.Count; i++)
        {
            var trimmed = lines[i].Trim();
            if (trimmed.Length >= 20 && trimmed.All(c => c == '-'))
            {
                sepIndex = i;
                break;
            }
        }

        if (sepIndex < 1)
            return result;

        var headerLine = lines[sepIndex - 1];
        var columnStarts = FindColumnStartIndices(headerLine);
        if (columnStarts.Count < 2)
            return result;

        for (int i = sepIndex + 1; i < lines.Count; i++)
        {
            var line = lines[i];
            if (string.IsNullOrWhiteSpace(line))
                continue;

            // Stop at summary footer lines like "3 upgrades available." or "The following packages..."
            var trimmed = line.Trim();
            if (Regex.IsMatch(trimmed, @"^\d+\s+(upgrade|upgrades|package|packages|ažuriranja|paketa)", RegexOptions.IgnoreCase))
                break;
            if (trimmed.StartsWith("The following packages", StringComparison.OrdinalIgnoreCase)
                || trimmed.StartsWith("Sledeći paketi", StringComparison.OrdinalIgnoreCase))
                break;

            var cols = SliceColumns(line, columnStarts);
            if (cols.Count >= 2 && !string.IsNullOrWhiteSpace(cols[0]) && !string.IsNullOrWhiteSpace(cols[1]))
                result.Add(cols);
        }

        return result;
    }

    private static List<int> FindColumnStartIndices(string headerLine)
    {
        var starts = new List<int>();
        bool inWord = false;
        int spaceRun = 0;

        for (int i = 0; i < headerLine.Length; i++)
        {
            if (headerLine[i] == ' ')
            {
                if (inWord)
                {
                    spaceRun++;
                    if (spaceRun >= 2)
                        inWord = false;
                }
            }
            else
            {
                if (!inWord)
                {
                    starts.Add(i);
                    inWord = true;
                }
                spaceRun = 0;
            }
        }

        return starts;
    }

    private static List<string> SliceColumns(string line, List<int> starts)
    {
        var cols = new List<string>(starts.Count);
        for (int c = 0; c < starts.Count; c++)
        {
            int start = starts[c];
            if (start >= line.Length)
            {
                cols.Add(string.Empty);
                continue;
            }

            // Adjust slightly if previous column pushed wide UTF-8 chars or slightly shifted
            int end = c + 1 < starts.Count ? Math.Min(starts[c + 1], line.Length) : line.Length;
            if (end <= start)
            {
                cols.Add(string.Empty);
                continue;
            }

            cols.Add(line.Substring(start, end - start).Trim());
        }

        // Fallback for lines where wide characters shifted column boundaries slightly:
        // If column 1 (ID) looks clipped or empty, re-split by 2+ consecutive spaces
        if (cols.Count >= 3 && (string.IsNullOrWhiteSpace(cols[1]) || cols[0].EndsWith('.') == false && cols[1].StartsWith('.')))
        {
            var split = Regex.Split(line.Trim(), @"\s{2,}").Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
            if (split.Count >= 3)
                return split;
        }

        return cols;
    }

    private static string CleanConsoleLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return string.Empty;
        var clean = Regex.Replace(line, @"\x1B\[[0-9;]*[A-Za-z]", "").Trim();
        // Filter pure spinner frames
        if (clean.Length <= 2 && clean.All(c => c is '-' or '\\' or '|' or '/'))
            return string.Empty;
        return clean;
    }

    private static string EscapeArg(string value)
        => $"\"{value.Replace("\"", "\\\"")}\"";
}
