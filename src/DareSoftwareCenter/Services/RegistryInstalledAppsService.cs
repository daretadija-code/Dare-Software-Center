using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using DareSoftwareCenter.Models;
using Microsoft.Win32;

namespace DareSoftwareCenter.Services;

public sealed class RegistryInstalledAppsService
{
    private const string UninstallPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    private static readonly Regex NameVersionRegex = new(
        @"(?:\b(?:version|ver\.?|v)?\s*|[-–—]\s*)(\d+(?:\.\d+){1,3})\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public List<InstalledApp> GetInstalledApps()
    {
        var results = new List<InstalledApp>();
        var seenKeySignatures = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        ReadHive(RegistryHive.LocalMachine, RegistryView.Registry64, results, seenKeySignatures);
        ReadHive(RegistryHive.LocalMachine, RegistryView.Registry32, results, seenKeySignatures);
        ReadHive(RegistryHive.CurrentUser, RegistryView.Registry64, results, seenKeySignatures);
        ReadHive(RegistryHive.CurrentUser, RegistryView.Registry32, results, seenKeySignatures);

        return results;
    }

    private static void ReadHive(
        RegistryHive hive,
        RegistryView view,
        List<InstalledApp> results,
        HashSet<string> seen)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, view);
            using var uninstallKey = baseKey.OpenSubKey(UninstallPath);
            if (uninstallKey == null) return;

            foreach (var subKeyName in uninstallKey.GetSubKeyNames())
            {
                try
                {
                    using var subKey = uninstallKey.OpenSubKey(subKeyName);
                    if (subKey == null) continue;

                    var displayName = subKey.GetValue("DisplayName")?.ToString()?.Trim();
                    if (string.IsNullOrWhiteSpace(displayName))
                        continue;

                    // Skip system components and Windows KB patches
                    var sysComp = subKey.GetValue("SystemComponent");
                    if (sysComp != null && Convert.ToInt32(sysComp) == 1)
                        continue;

                    var parentKey = subKey.GetValue("ParentKeyName")?.ToString();
                    if (!string.IsNullOrWhiteSpace(parentKey))
                        continue;

                    var releaseType = subKey.GetValue("ReleaseType")?.ToString();
                    if (!string.IsNullOrWhiteSpace(releaseType) &&
                        (releaseType.Contains("Update", StringComparison.OrdinalIgnoreCase)
                         || releaseType.Contains("Hotfix", StringComparison.OrdinalIgnoreCase)))
                        continue;

                    var uninstallString = subKey.GetValue("UninstallString")?.ToString()?.Trim() ?? string.Empty;
                    var quietUninstallString = subKey.GetValue("QuietUninstallString")?.ToString()?.Trim() ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(uninstallString) && string.IsNullOrWhiteSpace(quietUninstallString))
                        continue;

                    var displayVersion = subKey.GetValue("DisplayVersion")?.ToString()?.Trim() ?? string.Empty;
                    var publisher = subKey.GetValue("Publisher")?.ToString()?.Trim() ?? string.Empty;
                    var installLocation = subKey.GetValue("InstallLocation")?.ToString()?.Trim() ?? string.Empty;
                    var displayIcon = subKey.GetValue("DisplayIcon")?.ToString()?.Trim() ?? string.Empty;

                    var version = ResolveBestRegistryVersion(subKey, displayName, displayVersion, installLocation, displayIcon);
                    var arch = DetectArchitectureFromRegistry(displayName, subKeyName, installLocation, view);

                    // Deduplicate identical entries across 32/64 or HKCU/HKLM views while keeping x64 and x86 distinct
                    var sig = $"{displayName.ToLowerInvariant()}|{version.ToLowerInvariant()}|{publisher.ToLowerInvariant()}|{arch}";
                    if (!seen.Add(sig))
                        continue;

                    results.Add(new InstalledApp
                    {
                        Name = displayName,
                        Version = version,
                        Publisher = publisher,
                        UninstallString = uninstallString,
                        QuietUninstallString = quietUninstallString,
                        InstallLocation = installLocation,
                        ProductCode = subKeyName,
                        Architecture = arch,
                        FromRegistry = true,
                        Source = "Registry"
                    });
                }
                catch
                {
                    // Skip unreadable subkey
                }
            }
        }
        catch
        {
            // Skip inaccessible registry hive
        }
    }

    internal static string ResolveBestRegistryVersion(
        RegistryKey subKey,
        string displayName,
        string displayVersion,
        string installLocation,
        string displayIcon)
    {
        var best = displayVersion?.Trim() ?? string.Empty;

        // 1. If DisplayVersion is missing or not parseable, check VersionMajor/VersionMinor DWORDs
        if (!VersionComparer.TryParse(best, out _))
        {
            var majObj = subKey.GetValue("VersionMajor") ?? subKey.GetValue("MajorVersion");
            var minObj = subKey.GetValue("VersionMinor") ?? subKey.GetValue("MinorVersion");
            if (majObj != null && minObj != null)
            {
                try
                {
                    var maj = Convert.ToInt32(majObj);
                    var min = Convert.ToInt32(minObj);
                    if (maj > 0 || min > 0)
                        best = $"{maj}.{min}";
                }
                catch { }
            }
        }

        // 2. Check version embedded in DisplayName (e.g. "WinRAR 7.30 (64-bit)" or "Visual C++ v14 - 14.52.37029")
        var fromName = ExtractVersionFromDisplayName(displayName);
        if (!string.IsNullOrWhiteSpace(fromName))
        {
            if (!VersionComparer.TryParse(best, out _))
            {
                best = fromName;
            }
            else if (VersionComparer.IsNewer(best, fromName))
            {
                // Avoid replacing a full semantic version with a year like 2022 from "2015-2022"
                if (VersionComparer.TryParse(fromName, out var parsedFromName) &&
                    parsedFromName.Segments.Length >= 2 &&
                    !(parsedFromName.Segments[0] >= 1990 && parsedFromName.Segments[0] <= 2100 && parsedFromName.Segments.Length == 2))
                {
                    best = fromName;
                }
            }
        }

        // 3. Last-resort FileVersionInfo probe if Registry still lacked a parseable version
        if (!VersionComparer.TryParse(best, out _))
        {
            var exePath = TryResolveExePath(displayIcon, installLocation);
            if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
            {
                try
                {
                    var fvi = FileVersionInfo.GetVersionInfo(exePath);
                    var fv = !string.IsNullOrWhiteSpace(fvi.ProductVersion) ? fvi.ProductVersion : fvi.FileVersion;
                    if (!string.IsNullOrWhiteSpace(fv) && VersionComparer.TryParse(fv, out _))
                        best = fv.Trim();
                }
                catch { }
            }
        }

        return best;
    }

    internal static string ExtractVersionFromDisplayName(string displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName)) return string.Empty;
        var matches = NameVersionRegex.Matches(displayName);
        for (int i = matches.Count - 1; i >= 0; i--)
        {
            var candidate = matches[i].Groups[1].Value;
            if (VersionComparer.TryParse(candidate, out _))
                return candidate;
        }
        return string.Empty;
    }

    internal static string DetectArchitectureFromRegistry(
        string displayName,
        string subKeyName,
        string installLocation,
        RegistryView view)
    {
        var explicitArch = InstalledAppsAggregator.DetectArchitecture(displayName, subKeyName);
        if (!string.IsNullOrEmpty(explicitArch))
            return explicitArch;

        if (!string.IsNullOrWhiteSpace(installLocation))
        {
            if (installLocation.Contains("Program Files (x86)", StringComparison.OrdinalIgnoreCase))
                return "x86";
            if (installLocation.Contains("Program Files\\", StringComparison.OrdinalIgnoreCase))
                return "x64";
        }

        return view == RegistryView.Registry32 ? "x86" : "x64";
    }

    private static string TryResolveExePath(string displayIcon, string installLocation)
    {
        if (!string.IsNullOrWhiteSpace(displayIcon))
        {
            var clean = displayIcon.Trim();
            var comma = clean.LastIndexOf(',');
            if (comma > 0) clean = clean[..comma];
            clean = clean.Trim('"', ' ');
            if (clean.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(clean))
                return clean;
        }

        return string.Empty;
    }
}
