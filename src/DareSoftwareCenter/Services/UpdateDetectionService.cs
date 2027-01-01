using DareSoftwareCenter.Models;

namespace DareSoftwareCenter.Services;

public sealed class CatalogVersionRecord
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Publisher { get; init; } = string.Empty;
    public string LatestVersion { get; init; } = string.Empty;
}

/// <summary>
/// Unified, multi-source update detection engine for Dare Software Center 4.3.
/// Combines:
///   1. Live WinGet upgrade checks (cross-verified against real Windows Registry versions & VersionComparer
///      so stale WinGet ARP cache, "&lt; version" estimates, x86/x64 collisions, and already-updated packages
///      like Microsoft Visual C++ Redistributable or WinRAR NEVER repeat as phantom updates),
///   2. Expanded curated database of 250+ well-known Windows programs,
///   3. Full 17,700+ official Microsoft WinGet catalog cross-matching by Package ID,
///      ProductCode, and strict normalized Name + Publisher verification.
/// </summary>
public sealed class UpdateDetectionService
{
    private static readonly string[] SkipCatalogMatchKeywords =
    {
        "microsoft visual c++",
        "update for",
        "security update",
        "hotfix",
        "kb2", "kb3", "kb4", "kb5",
        "language pack",
        "local experience pack",
        "maintenance service",
        "redistributable",
        "sdk targeting pack",
        "windows app runtime",
        "directx",
        "driver"
    };

    public List<UpdatableApp> DetectAllUpdates(
        IReadOnlyList<InstalledApp> installedApps,
        IReadOnlyList<UpdatableApp> wingetUpgrades,
        IReadOnlyDictionary<string, CatalogVersionRecord> catalogById,
        IReadOnlyDictionary<string, List<CatalogVersionRecord>> catalogByNormName)
    {
        var results = new List<UpdatableApp>();
        var addedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var addedNormKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Pre-pass: Resolve canonical IDs and determine the HIGHEST REAL installed version
        // per canonical package ID and per normalized name + architecture.
        var resolvedPerApp = new Dictionary<InstalledApp, (CatalogVersionRecord? Catalog, KnownSoftwareEntry? Known, bool OriginallyTrackedByWinGet)>();
        var highestInstalledById = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var highestInstalledByNormKey = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        void RecordHighestVersion(IDictionary<string, string> dict, string key, string version)
        {
            if (string.IsNullOrWhiteSpace(key) || !VersionComparer.TryParse(version, out _))
                return;

            if (!dict.TryGetValue(key, out var existing) || VersionComparer.IsNewer(existing, version))
                dict[key] = version.Trim();
        }

        foreach (var app in installedApps)
        {
            if (string.IsNullOrWhiteSpace(app.Name))
                continue;

            var appArch = !string.IsNullOrWhiteSpace(app.Architecture)
                ? app.Architecture
                : InstalledAppsAggregator.DetectArchitecture(app.Name, app.WingetId);

            bool originallyTrackedByWinGet = app.FromWinGet && !IsSyntheticId(app.WingetId);

            CatalogVersionRecord? catalogMatch = null;
            KnownSoftwareEntry? knownEntry = null;

            if (!IsSyntheticId(app.WingetId) && catalogById.TryGetValue(app.WingetId.Trim(), out var byIdRec))
            {
                catalogMatch = byIdRec;
                knownEntry = SoftwareUpdateDatabase.TryGetByWingetId(byIdRec.Id);
            }

            if (catalogMatch == null)
            {
                knownEntry = SoftwareUpdateDatabase.MatchInstalledApp(app);
                if (knownEntry != null)
                {
                    if (catalogById.TryGetValue(knownEntry.WingetId, out var knownCatRec))
                        catalogMatch = knownCatRec;
                    if (IsSyntheticId(app.WingetId))
                        app.WingetId = knownEntry.WingetId;
                }
            }

            if (catalogMatch == null && !ShouldSkipGenericCatalogMatch(app.Name))
            {
                catalogMatch = TryStrictCatalogNameMatch(app, catalogByNormName);
                if (catalogMatch != null && IsSyntheticId(app.WingetId))
                    app.WingetId = catalogMatch.Id;
            }

            resolvedPerApp[app] = (catalogMatch, knownEntry, originallyTrackedByWinGet);

            var canonicalId = catalogMatch?.Id ?? (!IsSyntheticId(app.WingetId) ? app.WingetId.Trim() : string.Empty);
            if (!string.IsNullOrWhiteSpace(canonicalId))
                RecordHighestVersion(highestInstalledById, canonicalId, app.Version);

            var norm = SoftwareUpdateDatabase.NormalizeForMatch(app.Name);
            if (!string.IsNullOrWhiteSpace(norm))
            {
                RecordHighestVersion(highestInstalledByNormKey, BuildArchNormKey(norm, appArch), app.Version);
                if (!IsMultiArchSideBySideId(canonicalId, app.Name))
                    RecordHighestVersion(highestInstalledByNormKey, norm, app.Version);
            }
        }

        // 1. Validate and add live WinGet upgrades (cross-verified against real Registry/installed versions!)
        foreach (var wg in wingetUpgrades)
        {
            if (string.IsNullOrWhiteSpace(wg.Id) || string.IsNullOrWhiteSpace(wg.AvailableVersion))
                continue;

            var wgId = wg.Id.Trim();
            var availVer = wg.AvailableVersion.Trim();

            if (addedIds.Contains(wgId))
                continue;

            // Skip Dare Software Center itself (handled by dedicated self-updater)
            if (wg.Name.Contains("Dare Software Center", StringComparison.OrdinalIgnoreCase) ||
                wgId.Equals("DareSoftwareCenter", StringComparison.OrdinalIgnoreCase))
                continue;

            var known = SoftwareUpdateDatabase.TryGetByWingetId(wgId);
            var cleanName = !string.IsNullOrWhiteSpace(wg.Name)
                ? wg.Name.Trim()
                : (known?.DisplayName ?? wgId);

            if (cleanName.EndsWith('…'))
            {
                if (known != null)
                    cleanName = known.DisplayName;
                else if (catalogById.TryGetValue(wgId, out var catRec) && !string.IsNullOrWhiteSpace(catRec.Name))
                    cleanName = catRec.Name;
            }

            var wgArch = InstalledAppsAggregator.DetectArchitecture(cleanName, wgId);
            var effectiveCurrent = ResolveEffectiveInstalledVersion(
                wg.CurrentVersion,
                wgId,
                cleanName,
                wgArch,
                highestInstalledById,
                highestInstalledByNormKey);

            // CRITICAL ROOT-CAUSE FIX:
            // Never accept unparseable ("< 7.30.0", "Unknown") or already-updated versions where
            // real installed version >= AvailableVersion (fixes repeated VC++, WinRAR, etc.)!
            if (string.IsNullOrWhiteSpace(effectiveCurrent) || !VersionComparer.IsNewer(effectiveCurrent, availVer))
                continue;

            addedIds.Add(wgId);
            var normKey = BuildArchNormKey(SoftwareUpdateDatabase.NormalizeForMatch(cleanName), wgArch);
            if (!string.IsNullOrWhiteSpace(normKey))
                addedNormKeys.Add(normKey);

            var (hasA11yWarn, a11yWarnNote) = EvaluateUpdateAccessibilityWarning(wgId, effectiveCurrent, availVer);

            results.Add(new UpdatableApp
            {
                Name = cleanName,
                Id = wgId,
                Publisher = !string.IsNullOrWhiteSpace(wg.Publisher)
                    ? wg.Publisher.Trim()
                    : (catalogById.TryGetValue(wgId, out var cRec) ? cRec.Publisher : string.Empty),
                CurrentVersion = effectiveCurrent,
                AvailableVersion = availVer,
                Source = string.IsNullOrWhiteSpace(wg.Source) ? "WinGet" : wg.Source.Trim(),
                OfficialSourceUrl = known?.OfficialUrl ?? string.Empty,
                IsTrackedByWinGet = true,
                HasAccessibilityWarning = hasA11yWarn,
                AccessibilityWarningNote = a11yWarnNote
            });
        }

        // 2. Scan ALL installed apps (Registry + WinGet) against Expanded Database + Full 17,700+ Official Catalog
        foreach (var app in installedApps)
        {
            if (string.IsNullOrWhiteSpace(app.Name) || string.IsNullOrWhiteSpace(app.Version))
                continue;

            if (app.WingetId.StartsWith("MSIX\\", StringComparison.OrdinalIgnoreCase) && !app.FromRegistry)
                continue;

            if (app.Name.Contains("Dare Software Center", StringComparison.OrdinalIgnoreCase))
                continue;

            if (!resolvedPerApp.TryGetValue(app, out var resolved))
                continue;

            var catalogMatch = resolved.Catalog;
            var knownEntry = resolved.Known;
            if (catalogMatch == null || string.IsNullOrWhiteSpace(catalogMatch.LatestVersion))
                continue;

            if (addedIds.Contains(catalogMatch.Id))
                continue;

            // Always compare against the HIGHEST installed version of this exact canonical package ID
            // so a leftover/duplicate older Registry key never triggers a repeated update when the latest is already installed!
            var effectiveCurrent = highestInstalledById.TryGetValue(catalogMatch.Id, out var highestForId)
                ? highestForId
                : app.Version.Trim();

            if (!VersionComparer.IsNewer(effectiveCurrent, catalogMatch.LatestVersion))
            {
                // Clear any stale AvailableVersion on this InstalledApp
                app.AvailableVersion = string.Empty;
                continue;
            }

            var displayName = knownEntry?.DisplayName
                              ?? (!string.IsNullOrWhiteSpace(catalogMatch.Name) ? catalogMatch.Name : SoftwareUpdateDatabase.CleanDisplayName(app.Name));

            var arch = !string.IsNullOrWhiteSpace(app.Architecture)
                ? app.Architecture
                : InstalledAppsAggregator.DetectArchitecture(displayName, catalogMatch.Id);

            var normDisplay = SoftwareUpdateDatabase.NormalizeForMatch(displayName);
            var normKey = BuildArchNormKey(normDisplay, arch);
            if (!string.IsNullOrWhiteSpace(normKey) && addedNormKeys.Contains(normKey))
                continue;

            addedIds.Add(catalogMatch.Id);
            if (!string.IsNullOrWhiteSpace(normKey))
                addedNormKeys.Add(normKey);

            bool trackedByWinGet = resolved.OriginallyTrackedByWinGet;
            app.AvailableVersion = catalogMatch.LatestVersion;

            var (hasA11yWarn, a11yWarnNote) = EvaluateUpdateAccessibilityWarning(catalogMatch.Id, effectiveCurrent, catalogMatch.LatestVersion);

            results.Add(new UpdatableApp
            {
                Name = displayName,
                Id = catalogMatch.Id,
                Publisher = !string.IsNullOrWhiteSpace(app.Publisher) ? app.Publisher : catalogMatch.Publisher,
                CurrentVersion = effectiveCurrent,
                AvailableVersion = catalogMatch.LatestVersion.Trim(),
                Source = trackedByWinGet ? "WinGet" : "WinGet Catalog",
                OfficialSourceUrl = knownEntry?.OfficialUrl ?? string.Empty,
                IsTrackedByWinGet = trackedByWinGet,
                HasAccessibilityWarning = hasA11yWarn,
                AccessibilityWarningNote = a11yWarnNote
            });
        }

        return results
            .OrderBy(u => u.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private static string ResolveEffectiveInstalledVersion(
        string? wingetReportedCurrent,
        string packageId,
        string displayName,
        string arch,
        IReadOnlyDictionary<string, string> highestInstalledById,
        IReadOnlyDictionary<string, string> highestInstalledByNormKey)
    {
        var best = string.Empty;

        if (!string.IsNullOrWhiteSpace(wingetReportedCurrent) &&
            VersionComparer.TryParse(wingetReportedCurrent, out _))
        {
            best = wingetReportedCurrent.Trim();
        }

        void Consider(string? candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate) || !VersionComparer.TryParse(candidate, out _))
                return;
            if (string.IsNullOrEmpty(best) || VersionComparer.IsNewer(best, candidate))
                best = candidate.Trim();
        }

        if (highestInstalledById.TryGetValue(packageId, out var byIdVer))
            Consider(byIdVer);

        var norm = SoftwareUpdateDatabase.NormalizeForMatch(displayName);
        if (!string.IsNullOrWhiteSpace(norm))
        {
            var archKey = BuildArchNormKey(norm, arch);
            if (highestInstalledByNormKey.TryGetValue(archKey, out var byArchVer))
                Consider(byArchVer);

            if (!IsMultiArchSideBySideId(packageId, displayName) &&
                highestInstalledByNormKey.TryGetValue(norm, out var byNameVer))
            {
                Consider(byNameVer);
            }
        }

        return best;
    }

    public static (bool HasWarning, string Note) EvaluateUpdateAccessibilityWarning(
        string packageId,
        string currentVersion,
        string availableVersion)
    {
        if (packageId.Equals("Audacity.Audacity", StringComparison.OrdinalIgnoreCase) &&
            VersionComparer.TryParse(availableVersion, out var avail) &&
            avail.Segments.Length > 0 && avail.Segments[0] >= 4)
        {
            var loc = Localization.LocalizationService.Instance;
            return (true, loc["A11y.Audacity4WarningShort"]);
        }

        return (false, string.Empty);
    }

    private static string BuildArchNormKey(string normName, string? arch)
    {
        if (string.IsNullOrWhiteSpace(normName)) return string.Empty;
        return string.IsNullOrWhiteSpace(arch) ? normName : $"{normName}|{arch.Trim().ToLowerInvariant()}";
    }

    private static bool IsMultiArchSideBySideId(string? id, string? name)
    {
        var combined = $"{id} {name}";
        return combined.Contains("VCRedist", StringComparison.OrdinalIgnoreCase)
               || combined.Contains("Visual C++", StringComparison.OrdinalIgnoreCase)
               || combined.Contains("Redistributable", StringComparison.OrdinalIgnoreCase);
    }

    private static CatalogVersionRecord? TryStrictCatalogNameMatch(
        InstalledApp app,
        IReadOnlyDictionary<string, List<CatalogVersionRecord>> catalogByNormName)
    {
        var normName = SoftwareUpdateDatabase.NormalizeForMatch(app.Name);
        if (string.IsNullOrWhiteSpace(normName) || normName.Length < 4)
            return null;

        if (!catalogByNormName.TryGetValue(normName, out var candidates) || candidates.Count == 0)
            return null;

        var appPubTokens = ExtractSignificantTokens(app.Publisher);

        CatalogVersionRecord? best = null;
        int bestScore = 0;

        foreach (var cand in candidates)
        {
            if (string.IsNullOrWhiteSpace(cand.LatestVersion))
                continue;

            if (IsPrereleasePackageIdOrName(cand.Id, cand.Name) && !IsPrereleasePackageIdOrName(app.WingetId, app.Name))
                continue;

            var candPubTokens = ExtractSignificantTokens(cand.Publisher);
            bool pubMatch = appPubTokens.Count > 0
                            && candPubTokens.Count > 0
                            && appPubTokens.Any(t => candPubTokens.Contains(t));

            if (candidates.Count > 1 || normName.Length < 7)
            {
                if (!pubMatch)
                    continue;
            }
            else if (appPubTokens.Count > 0 && candPubTokens.Count > 0 && !pubMatch)
            {
                continue;
            }

            int score = 100 + (pubMatch ? 50 : 0);
            if (score > bestScore)
            {
                bestScore = score;
                best = cand;
            }
        }

        return best;
    }

    private static bool ShouldSkipGenericCatalogMatch(string name)
    {
        foreach (var kw in SkipCatalogMatchKeywords)
        {
            if (name.Contains(kw, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static bool IsSyntheticId(string? id)
        => string.IsNullOrWhiteSpace(id)
           || id.StartsWith("ARP\\", StringComparison.OrdinalIgnoreCase)
           || id.StartsWith("MSIX\\", StringComparison.OrdinalIgnoreCase);

    private static bool IsPrereleasePackageIdOrName(string id, string name)
    {
        var combined = $"{id} {name}";
        return combined.Contains(".Beta", StringComparison.OrdinalIgnoreCase)
               || combined.Contains(".Nightly", StringComparison.OrdinalIgnoreCase)
               || combined.Contains(".Canary", StringComparison.OrdinalIgnoreCase)
               || combined.Contains(".Dev", StringComparison.OrdinalIgnoreCase)
               || combined.Contains(".Alpha", StringComparison.OrdinalIgnoreCase)
               || combined.Contains(".Preview", StringComparison.OrdinalIgnoreCase)
               || combined.Contains(".Insiders", StringComparison.OrdinalIgnoreCase)
               || combined.Contains(" Nightly", StringComparison.OrdinalIgnoreCase)
               || combined.Contains(" Canary", StringComparison.OrdinalIgnoreCase)
               || combined.Contains(" Beta", StringComparison.OrdinalIgnoreCase);
    }

    private static HashSet<string> ExtractSignificantTokens(string? text)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(text)) return set;

        var stopWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "inc", "llc", "ltd", "corp", "corporation", "gmbh", "co", "the", "software", "technologies", "labs", "foundation", "project", "team", "group", "org", "com"
        };

        var tokens = text.Split(new[] { ' ', '.', ',', '-', '_', '(', ')', '/', '\\' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var t in tokens)
        {
            if (t.Length >= 3 && !stopWords.Contains(t))
                set.Add(t);
        }
        return set;
    }
}
