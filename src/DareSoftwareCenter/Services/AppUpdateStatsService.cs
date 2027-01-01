using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using DareSoftwareCenter.Localization;

namespace DareSoftwareCenter.Services;

public enum UpdateStatsEventKind
{
    CheckUpToDate,
    CheckUpdateAvailable,
    CheckFailed,
    PackageDownloaded,
    UpdateConfirmedSuccess,
    UpdateFailedOrRolledBack
}

public sealed class UpdateStatsEventRecord
{
    public DateTime TimestampUtc { get; set; }
    public UpdateStatsEventKind Kind { get; set; }
    public string FromVersion { get; set; } = string.Empty;
    public string ToVersion { get; set; } = string.Empty;
    public string PackageFileName { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;

    [JsonIgnore]
    public string TimestampDisplay =>
        TimestampUtc == DateTime.MinValue
            ? "—"
            : TimestampUtc.ToLocalTime().ToString("dd.MM.yyyy. HH:mm");

    [JsonIgnore]
    public string KindDisplay
    {
        get
        {
            var loc = LocalizationService.Instance;
            return Kind switch
            {
                UpdateStatsEventKind.CheckUpToDate => loc["UpdateStats.Event.CheckUpToDate"],
                UpdateStatsEventKind.CheckUpdateAvailable => loc["UpdateStats.Event.CheckAvailable"],
                UpdateStatsEventKind.CheckFailed => loc["UpdateStats.Event.CheckFailed"],
                UpdateStatsEventKind.PackageDownloaded => loc["UpdateStats.Event.PackageDownloaded"],
                UpdateStatsEventKind.UpdateConfirmedSuccess => loc["UpdateStats.Event.UpdateSuccess"],
                UpdateStatsEventKind.UpdateFailedOrRolledBack => loc["UpdateStats.Event.UpdateFailed"],
                _ => Kind.ToString()
            };
        }
    }

    [JsonIgnore]
    public string AccessibleSummary
    {
        get
        {
            var verPart = !string.IsNullOrWhiteSpace(FromVersion) && !string.IsNullOrWhiteSpace(ToVersion)
                ? $"{FromVersion} → {ToVersion}"
                : (!string.IsNullOrWhiteSpace(ToVersion) ? ToVersion : FromVersion);
            return string.IsNullOrWhiteSpace(Detail)
                ? $"{TimestampDisplay} · {KindDisplay} ({verPart})"
                : $"{TimestampDisplay} · {KindDisplay} ({verPart}) — {Detail}";
        }
    }
}

public sealed class AppUpdateStatisticsData
{
    public int SchemaVersion { get; set; } = 1;
    public int TotalChecksPerformed { get; set; }
    public int TotalUpdatePackagesDownloaded { get; set; }
    public int TotalSuccessfulUpdates { get; set; }
    public int TotalFailedOrRolledBackUpdates { get; set; }
    public DateTime? LastCheckUtc { get; set; }
    public string LastCheckOutcome { get; set; } = string.Empty;
    public DateTime? LastPackageDownloadUtc { get; set; }
    public string LastDownloadedVersion { get; set; } = string.Empty;
    public DateTime? LastSuccessfulUpdateUtc { get; set; }
    public string LastSuccessfulFromVersion { get; set; } = string.Empty;
    public string LastSuccessfulToVersion { get; set; } = string.Empty;
    public List<UpdateStatsEventRecord> Events { get; set; } = new();
}

/// <summary>
/// Persists real, verified self-update statistics for Dare Software Center in update_stats.json.
/// Strictly separated from GitHub Release download statistics:
///   - Download statistics count GitHub package downloads (NOT unique people),
///   - Update statistics record REAL local update checks, update package downloads,
///     strictly verified successful self-updates, and rollbacks on this installation.
/// Never fabricates numbers.
/// </summary>
public sealed class AppUpdateStatsService
{
    private const int MaxStoredEvents = 100;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _statsFilePath;
    private readonly LoggerService? _logger;
    private readonly object _sync = new();

    public string StatsFilePath => _statsFilePath;

    public AppUpdateStatsService(AppPaths paths, LoggerService? logger = null)
    {
        _logger = logger;
        _statsFilePath = Path.Combine(paths.DataDirectory, "update_stats.json");
    }

    public AppUpdateStatisticsData Load()
    {
        lock (_sync)
        {
            try
            {
                if (File.Exists(_statsFilePath))
                {
                    var json = File.ReadAllText(_statsFilePath, Encoding.UTF8);
                    var data = JsonSerializer.Deserialize<AppUpdateStatisticsData>(json, JsonOpts);
                    if (data is not null)
                    {
                        data.Events ??= new List<UpdateStatsEventRecord>();
                        return data;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger?.Warn($"Nije moguće učitati evidenciju statistike ažuriranja: {ex.Message}");
            }

            return new AppUpdateStatisticsData();
        }
    }

    public void RecordCheckResult(AppUpdateCheckResult result)
    {
        if (result is null) return;
        lock (_sync)
        {
            var data = Load();
            var now = DateTime.UtcNow;
            data.TotalChecksPerformed++;
            data.LastCheckUtc = now;

            if (!result.Success)
            {
                data.LastCheckOutcome = result.ErrorMessage ?? result.ErrorDetail ?? result.ErrorKind.ToString();
                AddEvent(data, new UpdateStatsEventRecord
                {
                    TimestampUtc = now,
                    Kind = UpdateStatsEventKind.CheckFailed,
                    FromVersion = result.CurrentVersion,
                    Detail = data.LastCheckOutcome
                });
            }
            else if (result.IsUpdateAvailable && result.LatestRelease is not null)
            {
                data.LastCheckOutcome = $"{result.CurrentVersion} → {result.LatestRelease.Version}";
                AddEvent(data, new UpdateStatsEventRecord
                {
                    TimestampUtc = now,
                    Kind = UpdateStatsEventKind.CheckUpdateAvailable,
                    FromVersion = result.CurrentVersion,
                    ToVersion = result.LatestRelease.Version,
                    PackageFileName = result.LatestRelease.PackageFileName
                });
            }
            else
            {
                data.LastCheckOutcome = result.CurrentVersion;
                AddEvent(data, new UpdateStatsEventRecord
                {
                    TimestampUtc = now,
                    Kind = UpdateStatsEventKind.CheckUpToDate,
                    FromVersion = result.CurrentVersion,
                    ToVersion = result.LatestRelease?.Version ?? result.CurrentVersion
                });
            }

            SaveLocked(data);
        }
    }

    public void RecordPackageDownloaded(string fromVersion, string toVersion, string packageFileName)
    {
        lock (_sync)
        {
            var data = Load();
            var now = DateTime.UtcNow;
            data.TotalUpdatePackagesDownloaded++;
            data.LastPackageDownloadUtc = now;
            data.LastDownloadedVersion = toVersion;
            AddEvent(data, new UpdateStatsEventRecord
            {
                TimestampUtc = now,
                Kind = UpdateStatsEventKind.PackageDownloaded,
                FromVersion = fromVersion,
                ToVersion = toVersion,
                PackageFileName = packageFileName,
                Detail = packageFileName
            });
            SaveLocked(data);
        }
    }

    public void RecordPostUpdateVerification(PostUpdateVerificationResult verification)
    {
        if (verification is null || !verification.HasPostUpdateEvent) return;
        lock (_sync)
        {
            var data = Load();
            var now = DateTime.UtcNow;

            if (verification.IsSuccess)
            {
                data.TotalSuccessfulUpdates++;
                data.LastSuccessfulUpdateUtc = now;
                data.LastSuccessfulFromVersion = verification.PreviousVersion;
                data.LastSuccessfulToVersion = verification.RunningVersion;
                AddEvent(data, new UpdateStatsEventRecord
                {
                    TimestampUtc = now,
                    Kind = UpdateStatsEventKind.UpdateConfirmedSuccess,
                    FromVersion = verification.PreviousVersion,
                    ToVersion = verification.RunningVersion,
                    Detail = $"Cleaned artifacts: {verification.CleanedArtifactCount}"
                });
            }
            else
            {
                data.TotalFailedOrRolledBackUpdates++;
                AddEvent(data, new UpdateStatsEventRecord
                {
                    TimestampUtc = now,
                    Kind = UpdateStatsEventKind.UpdateFailedOrRolledBack,
                    FromVersion = verification.PreviousVersion,
                    ToVersion = verification.TargetVersion,
                    Detail = verification.ErrorDetail
                });
            }

            SaveLocked(data);
        }
    }

    public string FormatAccessibleReport(AppUpdateStatisticsData data, string currentVersion)
    {
        var loc = LocalizationService.Instance;
        var sb = new StringBuilder();
        sb.AppendLine($"Dare Software Center {currentVersion} — {loc["UpdateStats.Title"]}");
        sb.AppendLine($"{loc["UpdateStats.SuccessfulUpdates"]}: {data.TotalSuccessfulUpdates:N0}");
        sb.AppendLine($"{loc["UpdateStats.PackagesDownloaded"]}: {data.TotalUpdatePackagesDownloaded:N0}");
        sb.AppendLine($"{loc["UpdateStats.FailedOrRolledBack"]}: {data.TotalFailedOrRolledBackUpdates:N0}");
        sb.AppendLine($"{loc["UpdateStats.ChecksPerformed"]}: {data.TotalChecksPerformed:N0}");
        sb.AppendLine($"{loc["UpdateStats.LastSuccessful"]}: {(data.LastSuccessfulUpdateUtc.HasValue ? $"{data.LastSuccessfulUpdateUtc.Value.ToLocalTime():dd.MM.yyyy. HH:mm} ({data.LastSuccessfulFromVersion} → {data.LastSuccessfulToVersion})" : "—")}");
        sb.AppendLine($"{loc["UpdateStats.LastCheck"]}: {(data.LastCheckUtc.HasValue ? data.LastCheckUtc.Value.ToLocalTime().ToString("dd.MM.yyyy. HH:mm") : "—")}");
        sb.AppendLine();
        sb.AppendLine(loc["UpdateStats.DistinctionNote"]);

        if (data.Events.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine(loc["UpdateStats.HistoryHeading"]);
            foreach (var ev in data.Events.Take(25))
            {
                sb.AppendLine($"  - {ev.AccessibleSummary}");
            }
        }

        return sb.ToString().Trim();
    }

    private static void AddEvent(AppUpdateStatisticsData data, UpdateStatsEventRecord record)
    {
        data.Events.Insert(0, record);
        if (data.Events.Count > MaxStoredEvents)
            data.Events.RemoveRange(MaxStoredEvents, data.Events.Count - MaxStoredEvents);
    }

    private void SaveLocked(AppUpdateStatisticsData data)
    {
        try
        {
            var dir = Path.GetDirectoryName(_statsFilePath);
            if (!string.IsNullOrWhiteSpace(dir))
                Directory.CreateDirectory(dir);
            var json = JsonSerializer.Serialize(data, JsonOpts);
            File.WriteAllText(_statsFilePath, json, new UTF8Encoding(false));
        }
        catch (Exception ex)
        {
            _logger?.Warn($"Nije moguće sačuvati evidenciju statistike ažuriranja: {ex.Message}");
        }
    }
}
