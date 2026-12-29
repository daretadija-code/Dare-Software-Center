using System.Text.RegularExpressions;
using DareSoftwareCenter.Models;

namespace DareSoftwareCenter.Services;

public sealed class InstalledAppsAggregator
{
    private static readonly Regex NoiseWordsRegex = new(
        @"\b(x64|x86|arm64|64-bit|32-bit|64bit|32bit|win64|win32|for windows|edition|version|v?\d+(\.\d+){1,3})\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex LocaleParensRegex = new(
        @"\([^)]*\b(?:x64|x86|arm64|sr|sr-latn|sr-rs|en-us|en-gb|de|fr|es|it|ru|hr|bs|sl|mk|pl|cs|hu|nl|pt|tr)\b[^)]*\)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex NonAlnumRegex = new(@"[^a-z0-9]+", RegexOptions.Compiled);

    public List<InstalledApp> MergeAndDeduplicate(
        IEnumerable<InstalledApp> wingetApps,
        IEnumerable<InstalledApp> registryApps,
        IReadOnlyDictionary<string, string>? productCodeToWingetId = null)
    {
        var merged = new List<InstalledApp>();
        var byWingetId = new Dictionary<string, InstalledApp>(StringComparer.OrdinalIgnoreCase);
        var byProductCode = new Dictionary<string, InstalledApp>(StringComparer.OrdinalIgnoreCase);
        var byNormalizedName = new Dictionary<string, InstalledApp>(StringComparer.OrdinalIgnoreCase);

        // 1. Add all WinGet apps first (they carry canonical WingetId and update metadata)
        foreach (var w in wingetApps)
        {
            if (string.IsNullOrWhiteSpace(w.Name)) continue;

            var clone = new InstalledApp
            {
                Name = w.Name.Trim(),
                Version = w.Version.Trim(),
                Publisher = w.Publisher.Trim(),
                WingetId = w.WingetId.Trim(),
                AvailableVersion = w.AvailableVersion.Trim(),
                Source = string.IsNullOrWhiteSpace(w.Source) ? "winget" : w.Source.Trim(),
                ProductCode = ExtractProductCodeFromWingetId(w.WingetId),
                FromWinGet = true,
                FromRegistry = w.FromRegistry
            };

            if (!string.IsNullOrWhiteSpace(clone.WingetId) && byWingetId.ContainsKey(clone.WingetId))
                continue;

            var normName = NormalizeName(clone.Name);
            if (!string.IsNullOrWhiteSpace(normName) && byNormalizedName.TryGetValue(normName, out var dup))
            {
                // Prefer the one with an official winget source ID (not ARP\...)
                if (IsArpId(dup.WingetId) && !IsArpId(clone.WingetId))
                {
                    dup.WingetId = clone.WingetId;
                    dup.Source = clone.Source;
                    if (!string.IsNullOrWhiteSpace(clone.AvailableVersion))
                        dup.AvailableVersion = clone.AvailableVersion;
                    byWingetId[dup.WingetId] = dup;
                }
                continue;
            }

            merged.Add(clone);
            if (!string.IsNullOrWhiteSpace(clone.WingetId))
                byWingetId[clone.WingetId] = clone;
            if (!string.IsNullOrWhiteSpace(clone.ProductCode))
                byProductCode[clone.ProductCode] = clone;
            if (!string.IsNullOrWhiteSpace(normName))
                byNormalizedName[normName] = clone;
        }

        // 2. Merge Windows Registry apps without duplicating
        foreach (var r in registryApps)
        {
            if (string.IsNullOrWhiteSpace(r.Name)) continue;

            InstalledApp? existing = null;

            // Match A: direct ProductCode match
            if (!string.IsNullOrWhiteSpace(r.ProductCode))
            {
                var pcKey = r.ProductCode.Trim();
                if (byProductCode.TryGetValue(pcKey, out existing))
                {
                    // Matched via ProductCode
                }
                else if (productCodeToWingetId != null &&
                         productCodeToWingetId.TryGetValue(pcKey.ToLowerInvariant(), out var mappedWingetId) &&
                         byWingetId.TryGetValue(mappedWingetId, out existing))
                {
                    // Matched via catalog ProductCode -> WingetId mapping
                }
            }

            // Match B: normalized name match
            var normName = NormalizeName(r.Name);
            if (existing == null && !string.IsNullOrWhiteSpace(normName))
            {
                byNormalizedName.TryGetValue(normName, out existing);
            }

            // Match C: WinGet truncated name prefix match (WinGet sometimes truncates long names with '…')
            if (existing == null && !string.IsNullOrWhiteSpace(normName) && normName.Length >= 8)
            {
                foreach (var item in merged)
                {
                    if (!item.FromWinGet) continue;
                    var itemNorm = NormalizeName(item.Name);
                    if (itemNorm.Length >= 8 &&
                        (normName.StartsWith(itemNorm, StringComparison.Ordinal) || itemNorm.StartsWith(normName, StringComparison.Ordinal)) &&
                        VersionsCompatible(item.Version, r.Version))
                    {
                        existing = item;
                        break;
                    }
                }
            }

            if (existing != null)
            {
                // Enrich existing entry with Registry metadata (full untruncated name, publisher, uninstall commands)
                existing.FromRegistry = true;
                if (existing.Name.EndsWith('…') && r.Name.Length >= existing.Name.Length)
                    existing.Name = r.Name.Trim();
                if (string.IsNullOrWhiteSpace(existing.Publisher) && !string.IsNullOrWhiteSpace(r.Publisher))
                    existing.Publisher = r.Publisher.Trim();
                if (string.IsNullOrWhiteSpace(existing.Version) && !string.IsNullOrWhiteSpace(r.Version))
                    existing.Version = r.Version.Trim();
                if (string.IsNullOrWhiteSpace(existing.UninstallString))
                    existing.UninstallString = r.UninstallString;
                if (string.IsNullOrWhiteSpace(existing.QuietUninstallString))
                    existing.QuietUninstallString = r.QuietUninstallString;
                if (string.IsNullOrWhiteSpace(existing.ProductCode))
                    existing.ProductCode = r.ProductCode;
                if (string.IsNullOrWhiteSpace(existing.InstallLocation))
                    existing.InstallLocation = r.InstallLocation;

                if (IsArpId(existing.WingetId) &&
                    productCodeToWingetId != null &&
                    !string.IsNullOrWhiteSpace(r.ProductCode) &&
                    productCodeToWingetId.TryGetValue(r.ProductCode.Trim().ToLowerInvariant(), out var resolvedId))
                {
                    existing.WingetId = resolvedId;
                }
            }
            else
            {
                // New Registry-only installed application
                string mappedId = string.Empty;
                if (productCodeToWingetId != null &&
                    !string.IsNullOrWhiteSpace(r.ProductCode) &&
                    productCodeToWingetId.TryGetValue(r.ProductCode.Trim().ToLowerInvariant(), out var foundId))
                {
                    mappedId = foundId;
                }

                var added = new InstalledApp
                {
                    Name = r.Name.Trim(),
                    Version = r.Version.Trim(),
                    Publisher = r.Publisher.Trim(),
                    WingetId = mappedId,
                    UninstallString = r.UninstallString,
                    QuietUninstallString = r.QuietUninstallString,
                    ProductCode = r.ProductCode,
                    InstallLocation = r.InstallLocation,
                    FromRegistry = true,
                    FromWinGet = false,
                    Source = "Registry"
                };

                merged.Add(added);
                if (!string.IsNullOrWhiteSpace(added.ProductCode))
                    byProductCode[added.ProductCode] = added;
                if (!string.IsNullOrWhiteSpace(normName))
                    byNormalizedName[normName] = added;
                if (!string.IsNullOrWhiteSpace(mappedId))
                    byWingetId[mappedId] = added;
            }
        }

        return merged
            .OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public static string NormalizeName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        var clean = name.Replace("…", "").Trim().ToLowerInvariant();
        clean = LocaleParensRegex.Replace(clean, " ");
        clean = NoiseWordsRegex.Replace(clean, " ");
        clean = NonAlnumRegex.Replace(clean, "");
        return clean;
    }

    private static string ExtractProductCodeFromWingetId(string wingetId)
    {
        if (string.IsNullOrWhiteSpace(wingetId)) return string.Empty;
        // e.g. ARP\Machine\X64\{GUID} or ARP\User\X64\SomeKey
        if (wingetId.StartsWith("ARP\\", StringComparison.OrdinalIgnoreCase))
        {
            var lastSlash = wingetId.LastIndexOf('\\');
            if (lastSlash >= 0 && lastSlash < wingetId.Length - 1)
                return wingetId.Substring(lastSlash + 1);
        }
        return string.Empty;
    }

    private static bool IsArpId(string wingetId)
        => string.IsNullOrWhiteSpace(wingetId)
           || wingetId.StartsWith("ARP\\", StringComparison.OrdinalIgnoreCase)
           || wingetId.StartsWith("MSIX\\", StringComparison.OrdinalIgnoreCase);

    private static bool VersionsCompatible(string v1, string v2)
    {
        if (string.IsNullOrWhiteSpace(v1) || string.IsNullOrWhiteSpace(v2))
            return true;
        var a = v1.Trim().TrimStart('v', 'V').Replace("…", "");
        var b = v2.Trim().TrimStart('v', 'V').Replace("…", "");
        return a.StartsWith(b, StringComparison.OrdinalIgnoreCase)
               || b.StartsWith(a, StringComparison.OrdinalIgnoreCase);
    }
}
