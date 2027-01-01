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

    private static readonly Regex ArchX64Regex = new(
        @"(?:\bx64\b|\bamd64\b|\bwin64\b|\b64-?bit\b|\.x64\b)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex ArchX86Regex = new(
        @"(?:\bx86\b|\bwin32\b|\b32-?bit\b|\.x86\b)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex ArchArm64Regex = new(
        @"(?:\barm64\b|\.arm64\b)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public List<InstalledApp> MergeAndDeduplicate(
        IEnumerable<InstalledApp> wingetApps,
        IEnumerable<InstalledApp> registryApps,
        IReadOnlyDictionary<string, string>? productCodeToWingetId = null)
    {
        var merged = new List<InstalledApp>();
        var byWingetId = new Dictionary<string, InstalledApp>(StringComparer.OrdinalIgnoreCase);
        var byProductCode = new Dictionary<string, InstalledApp>(StringComparer.OrdinalIgnoreCase);
        var byNormName = new Dictionary<string, List<InstalledApp>>(StringComparer.OrdinalIgnoreCase);

        void IndexNormName(string normName, InstalledApp item)
        {
            if (string.IsNullOrWhiteSpace(normName)) return;
            if (!byNormName.TryGetValue(normName, out var list))
            {
                list = new List<InstalledApp>(2);
                byNormName[normName] = list;
            }
            if (!list.Contains(item))
                list.Add(item);
        }

        InstalledApp? FindByNormNameAndArch(string normName, string candidateArch)
        {
            if (string.IsNullOrWhiteSpace(normName)) return null;
            if (!byNormName.TryGetValue(normName, out var list) || list.Count == 0) return null;

            // 1. Exact architecture match first
            if (!string.IsNullOrEmpty(candidateArch))
            {
                var exact = list.FirstOrDefault(a =>
                    a.Architecture.Equals(candidateArch, StringComparison.OrdinalIgnoreCase));
                if (exact != null) return exact;
            }

            // 2. Compatible architecture (one side unspecified)
            return list.FirstOrDefault(a => AreArchitecturesCompatible(a.Architecture, candidateArch));
        }

        // 1. Add all WinGet apps first (they carry canonical WingetId and update metadata)
        foreach (var w in wingetApps)
        {
            if (string.IsNullOrWhiteSpace(w.Name)) continue;

            var arch = !string.IsNullOrWhiteSpace(w.Architecture)
                ? w.Architecture.Trim().ToLowerInvariant()
                : DetectArchitecture(w.Name, w.WingetId);

            var clone = new InstalledApp
            {
                Name = w.Name.Trim(),
                Version = w.Version.Trim(),
                Publisher = w.Publisher.Trim(),
                WingetId = w.WingetId.Trim(),
                AvailableVersion = w.AvailableVersion.Trim(),
                Source = string.IsNullOrWhiteSpace(w.Source) ? "winget" : w.Source.Trim(),
                ProductCode = ExtractProductCodeFromWingetId(w.WingetId),
                Architecture = arch,
                FromWinGet = true,
                FromRegistry = w.FromRegistry
            };

            if (!string.IsNullOrWhiteSpace(clone.WingetId) && byWingetId.TryGetValue(clone.WingetId, out var sameIdDup))
            {
                MergeVersionIntoExisting(sameIdDup, clone.Version, clone.AvailableVersion);
                continue;
            }

            var normName = NormalizeName(clone.Name);
            var dup = FindByNormNameAndArch(normName, clone.Architecture);
            if (dup != null)
            {
                // Prefer the one with an official winget source ID (not ARP\...)
                if (IsArpId(dup.WingetId) && !IsArpId(clone.WingetId))
                {
                    dup.WingetId = clone.WingetId;
                    dup.Source = clone.Source;
                    byWingetId[dup.WingetId] = dup;
                }
                if (string.IsNullOrEmpty(dup.Architecture) && !string.IsNullOrEmpty(clone.Architecture))
                    dup.Architecture = clone.Architecture;
                MergeVersionIntoExisting(dup, clone.Version, clone.AvailableVersion);
                continue;
            }

            merged.Add(clone);
            if (!string.IsNullOrWhiteSpace(clone.WingetId))
                byWingetId[clone.WingetId] = clone;
            if (!string.IsNullOrWhiteSpace(clone.ProductCode))
                byProductCode[clone.ProductCode] = clone;
            IndexNormName(normName, clone);
        }

        // 2. Merge Windows Registry apps without duplicating and without conflating x64/x86 or losing newer versions
        foreach (var r in registryApps)
        {
            if (string.IsNullOrWhiteSpace(r.Name)) continue;

            var rArch = !string.IsNullOrWhiteSpace(r.Architecture)
                ? r.Architecture.Trim().ToLowerInvariant()
                : DetectArchitecture(r.Name, r.ProductCode);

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
                         byWingetId.TryGetValue(mappedWingetId, out var mappedExisting) &&
                         AreArchitecturesCompatible(mappedExisting.Architecture, rArch))
                {
                    existing = mappedExisting;
                }
            }

            // Match B: normalized name + compatible architecture match
            var normName = NormalizeName(r.Name);
            if (existing == null && !string.IsNullOrWhiteSpace(normName))
            {
                existing = FindByNormNameAndArch(normName, rArch);
            }

            // Match C: WinGet truncated name prefix match (WinGet sometimes truncates long names with '…')
            if (existing == null && !string.IsNullOrWhiteSpace(normName) && normName.Length >= 8)
            {
                foreach (var item in merged)
                {
                    if (!item.FromWinGet) continue;
                    if (!AreArchitecturesCompatible(item.Architecture, rArch)) continue;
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
                // Enrich existing entry with Registry metadata (full untruncated name, publisher, uninstall commands, and HIGHEST valid version!)
                existing.FromRegistry = true;
                if (existing.Name.EndsWith('…') && r.Name.Length >= existing.Name.Length)
                    existing.Name = r.Name.Trim();
                if (string.IsNullOrWhiteSpace(existing.Publisher) && !string.IsNullOrWhiteSpace(r.Publisher))
                    existing.Publisher = r.Publisher.Trim();
                if (string.IsNullOrWhiteSpace(existing.Architecture) && !string.IsNullOrWhiteSpace(rArch))
                    existing.Architecture = rArch;

                // CRITICAL FIX: Always keep the highest valid installed version (never keep stale/unparseable version over a newer Registry version)
                MergeVersionIntoExisting(existing, r.Version, availableCandidate: null);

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
                    Architecture = rArch,
                    FromRegistry = true,
                    FromWinGet = false,
                    Source = "Registry"
                };

                merged.Add(added);
                if (!string.IsNullOrWhiteSpace(added.ProductCode))
                    byProductCode[added.ProductCode] = added;
                IndexNormName(normName, added);
                if (!string.IsNullOrWhiteSpace(mappedId))
                    byWingetId[mappedId] = added;
            }
        }

        return merged
            .OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private static void MergeVersionIntoExisting(InstalledApp existing, string? candidateVersion, string? availableCandidate)
    {
        var cand = candidateVersion?.Trim() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(cand))
        {
            var existingValid = VersionComparer.TryParse(existing.Version, out _);
            var candValid = VersionComparer.TryParse(cand, out _);

            if (string.IsNullOrWhiteSpace(existing.Version))
            {
                existing.Version = cand;
            }
            else if (!existingValid && candValid)
            {
                // Replace unparseable version like "Unknown" or "< 7.30.0" with real Registry version
                existing.Version = cand;
            }
            else if (existingValid && candValid && VersionComparer.IsNewer(existing.Version, cand))
            {
                // Keep the higher actually-installed version
                existing.Version = cand;
            }
        }

        if (!string.IsNullOrWhiteSpace(availableCandidate) &&
            string.IsNullOrWhiteSpace(existing.AvailableVersion))
        {
            existing.AvailableVersion = availableCandidate.Trim();
        }

        // Clear stale AvailableVersion if installed version already meets or exceeds it
        if (!string.IsNullOrWhiteSpace(existing.AvailableVersion) &&
            !VersionComparer.IsNewer(existing.Version, existing.AvailableVersion))
        {
            existing.AvailableVersion = string.Empty;
        }
    }

    public static string DetectArchitecture(string? name, string? idOrKey = null)
    {
        var combined = $"{name} {idOrKey}";
        if (string.IsNullOrWhiteSpace(combined)) return string.Empty;

        if (ArchArm64Regex.IsMatch(combined)) return "arm64";

        var has64 = ArchX64Regex.IsMatch(combined);
        var has86 = ArchX86Regex.IsMatch(combined);
        if (has64 && !has86) return "x64";
        if (has86 && !has64) return "x86";
        return string.Empty;
    }

    public static bool AreArchitecturesCompatible(string? arch1, string? arch2)
    {
        if (string.IsNullOrWhiteSpace(arch1) || string.IsNullOrWhiteSpace(arch2))
            return true;
        return arch1.Trim().Equals(arch2.Trim(), StringComparison.OrdinalIgnoreCase);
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
