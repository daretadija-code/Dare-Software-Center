using DareSoftwareCenter.Models;
using Microsoft.Win32;

namespace DareSoftwareCenter.Services;

public sealed class RegistryInstalledAppsService
{
    private const string UninstallPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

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

                    var version = subKey.GetValue("DisplayVersion")?.ToString()?.Trim() ?? string.Empty;
                    var publisher = subKey.GetValue("Publisher")?.ToString()?.Trim() ?? string.Empty;
                    var installLocation = subKey.GetValue("InstallLocation")?.ToString()?.Trim() ?? string.Empty;

                    // Deduplicate identical entries across 32/64 or HKCU/HKLM views
                    var sig = $"{displayName.ToLowerInvariant()}|{version.ToLowerInvariant()}|{publisher.ToLowerInvariant()}";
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
}
