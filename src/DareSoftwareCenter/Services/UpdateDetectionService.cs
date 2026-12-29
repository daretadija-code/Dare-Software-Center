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
/// Unified, multi-source update detection engine for Dare Software Center 2.2.
/// Combines:
///   1. Live WinGet upgrade checks (official WinGet source),
///   2. Expanded curated database of 200+ well-known Windows programs
///      (catching localized / Registry installs such as Mozilla Thunderbird (x86 sr)),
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
        var addedNormNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // 1. Add all live WinGet upgrades first (highest authority)
        foreach (var wg in wingetUpgrades)
        {
            if (string.IsNullOrWhiteSpace(wg.Id) || string.IsNullOrWhiteSpace(wg.AvailableVersion))
                continue;
            if (!addedIds.Add(wg.Id))
                continue;

            var known = SoftwareUpdateDatabase.TryGetByWingetId(wg.Id);
            var cleanName = !string.IsNullOrWhiteSpace(wg.Name)
                ? wg.Name.Trim()
                : (known?.DisplayName ?? wg.Id);

            // Replace truncated WinGet names ending with '…' using curated or catalog name
            if (cleanName.EndsWith('…'))
            {
                if (known != null)
                    cleanName = known.DisplayName;
                else if (catalogById.TryGetValue(wg.Id, out var catRec) && !string.IsNullOrWhiteSpace(catRec.Name))
                    cleanName = catRec.Name;
            }

            results.Add(new UpdatableApp
            {
                Name = cleanName,
                Id = wg.Id.Trim(),
                Publisher = !string.IsNullOrWhiteSpace(wg.Publisher)
                    ? wg.Publisher.Trim()
                    : (catalogById.TryGetValue(wg.Id, out var cRec) ? cRec.Publisher : string.Empty),
                CurrentVersion = wg.CurrentVersion.Trim(),
                AvailableVersion = wg.AvailableVersion.Trim(),
                Source = string.IsNullOrWhiteSpace(wg.Source) ? "WinGet" : wg.Source.Trim(),
                OfficialSourceUrl = known?.OfficialUrl ?? string.Empty,
                IsTrackedByWinGet = true
            });

            var norm = SoftwareUpdateDatabase.NormalizeForMatch(cleanName);
            if (!string.IsNullOrWhiteSpace(norm))
                addedNormNames.Add(norm);
        }

        // 2. Scan ALL installed apps (Registry + WinGet) against Expanded Database + Full 17,700+ Official Catalog
        foreach (var app in installedApps)
        {
            if (string.IsNullOrWhiteSpace(app.Name) || string.IsNullOrWhiteSpace(app.Version))
                continue;

            // Skip Windows Store MSIX packages (managed by Microsoft Store, not WinGet/classic installers)
            if (app.WingetId.StartsWith("MSIX\\", StringComparison.OrdinalIgnoreCase) && !app.FromRegistry)
                continue;

            // Skip Dare Software Center itself (handled by dedicated self-updater)
            if (app.Name.Contains("Dare Software Center", StringComparison.OrdinalIgnoreCase))
                continue;

            CatalogVersionRecord? catalogMatch = null;
            KnownSoftwareEntry? knownEntry = null;
            bool trackedByWinGet = app.FromWinGet && !IsSyntheticId(app.WingetId);

            // Step 2A: Already has canonical WingetId (from WinGet list or ProductCode map)
            if (!IsSyntheticId(app.WingetId) && catalogById.TryGetValue(app.WingetId.Trim(), out var byIdRec))
            {
                catalogMatch = byIdRec;
                knownEntry = SoftwareUpdateDatabase.TryGetByWingetId(byIdRec.Id);
            }

            // Step 2B: Match against our expanded 200+ Known Windows Software Database
            if (catalogMatch == null)
            {
                knownEntry = SoftwareUpdateDatabase.MatchInstalledApp(app);
                if (knownEntry != null && catalogById.TryGetValue(knownEntry.WingetId, out var knownCatRec))
                {
                    catalogMatch = knownCatRec;
                    // Enrich the InstalledApp with its official WingetId so Catalog & Installed tabs recognize it!
                    if (IsSyntheticId(app.WingetId))
                        app.WingetId = knownEntry.WingetId;
                }
            }

            // Step 2C: Strict safe match against ALL 17,700+ packages in official catalog.db
            if (catalogMatch == null && !ShouldSkipGenericCatalogMatch(app.Name))
            {
                catalogMatch = TryStrictCatalogNameMatch(app, catalogByNormName);
                if (catalogMatch != null && IsSyntheticId(app.WingetId))
                {
                    app.WingetId = catalogMatch.Id;
                }
            }

            if (catalogMatch == null || string.IsNullOrWhiteSpace(catalogMatch.LatestVersion))
                continue;

            if (addedIds.Contains(catalogMatch.Id))
                continue;

            // Compare versions strictly to prevent false positives
            if (!VersionComparer.IsNewer(app.Version, catalogMatch.LatestVersion))
                continue;

            var displayName = knownEntry?.DisplayName
                              ?? (!string.IsNullOrWhiteSpace(catalogMatch.Name) ? catalogMatch.Name : SoftwareUpdateDatabase.CleanDisplayName(app.Name));

            var normDisplay = SoftwareUpdateDatabase.NormalizeForMatch(displayName);
            if (!string.IsNullOrWhiteSpace(normDisplay) && addedNormNames.Contains(normDisplay))
                continue;

            addedIds.Add(catalogMatch.Id);
            if (!string.IsNullOrWhiteSpace(normDisplay))
                addedNormNames.Add(normDisplay);

            // Enrich InstalledApp so badges across all pages reflect the available update
            app.AvailableVersion = catalogMatch.LatestVersion;

            results.Add(new UpdatableApp
            {
                Name = displayName,
                Id = catalogMatch.Id,
                Publisher = !string.IsNullOrWhiteSpace(app.Publisher) ? app.Publisher : catalogMatch.Publisher,
                CurrentVersion = app.Version.Trim(),
                AvailableVersion = catalogMatch.LatestVersion.Trim(),
                Source = trackedByWinGet ? "WinGet" : "WinGet Katalog",
                OfficialSourceUrl = knownEntry?.OfficialUrl ?? string.Empty,
                IsTrackedByWinGet = trackedByWinGet
            });
        }

        return results
            .OrderBy(u => u.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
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

            // Skip prerelease / nightly / beta / canary / alpha catalog variants unless installed app explicitly has it
            if (IsPrereleasePackageIdOrName(cand.Id, cand.Name) && !IsPrereleasePackageIdOrName(app.WingetId, app.Name))
                continue;

            var candPubTokens = ExtractSignificantTokens(cand.Publisher);
            bool pubMatch = appPubTokens.Count > 0
                            && candPubTokens.Count > 0
                            && appPubTokens.Any(t => candPubTokens.Contains(t));

            // Require publisher confirmation when multiple candidates share the same name
            // or when the name is short (< 7 chars)
            if (candidates.Count > 1 || normName.Length < 7)
            {
                if (!pubMatch)
                    continue;
            }
            else if (appPubTokens.Count > 0 && candPubTokens.Count > 0 && !pubMatch)
            {
                // Publisher is known on both sides and disagrees completely -> reject to avoid false positive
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
