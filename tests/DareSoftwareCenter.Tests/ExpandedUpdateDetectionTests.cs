using DareSoftwareCenter.Models;
using DareSoftwareCenter.Services;
using Xunit;

namespace DareSoftwareCenter.Tests;

public sealed class ExpandedUpdateDetectionTests
{
    [Fact]
    public void SoftwareUpdateDatabase_HasSubstantialExpandedCatalogIncludingThunderbird()
    {
        Assert.True(SoftwareUpdateDatabase.AllEntries.Count >= 180,
            $"Expected >= 180 curated entries, got {SoftwareUpdateDatabase.AllEntries.Count}");

        Assert.True(SoftwareUpdateDatabase.ByWingetId.ContainsKey("Mozilla.Thunderbird"));
        Assert.True(SoftwareUpdateDatabase.ByWingetId.ContainsKey("Mozilla.Thunderbird.ESR"));
        Assert.True(SoftwareUpdateDatabase.ByWingetId.ContainsKey("Mozilla.Firefox"));
        Assert.True(SoftwareUpdateDatabase.ByWingetId.ContainsKey("VideoLAN.VLC"));
        Assert.True(SoftwareUpdateDatabase.ByWingetId.ContainsKey("NVAccess.NVDA"));
        Assert.True(SoftwareUpdateDatabase.ByWingetId.ContainsKey("FreedomScientific.JAWS"));
        Assert.True(SoftwareUpdateDatabase.ByWingetId.ContainsKey("7zip.7zip"));
        Assert.True(SoftwareUpdateDatabase.ByWingetId.ContainsKey("TheDocumentFoundation.LibreOffice"));
        Assert.True(SoftwareUpdateDatabase.ByWingetId.ContainsKey("RARLab.WinRAR"));
        Assert.True(SoftwareUpdateDatabase.ByWingetId.ContainsKey("Ghisler.TotalCommander"));
    }

    [Fact]
    public void SoftwareUpdateDatabase_MatchesLocalizedRegistryThunderbirdWithoutFalsePositives()
    {
        var tbSr = new InstalledApp
        {
            Name = "Mozilla Thunderbird 78.14.0 (x86 sr)",
            Version = "78.14.0",
            Publisher = "Mozilla",
            WingetId = @"ARP\Machine\X86\Mozilla Thunderbird 78.14.0 (x86 sr)",
            FromRegistry = true
        };

        var matched = SoftwareUpdateDatabase.MatchInstalledApp(tbSr);
        Assert.NotNull(matched);
        Assert.Equal("Mozilla.Thunderbird", matched!.WingetId);

        var tbEsr = new InstalledApp
        {
            Name = "Mozilla Thunderbird ESR 128.5.0 (x64 en-US)",
            Version = "128.5.0",
            Publisher = "Mozilla",
            FromRegistry = true
        };
        var matchedEsr = SoftwareUpdateDatabase.MatchInstalledApp(tbEsr);
        Assert.NotNull(matchedEsr);
        Assert.Equal("Mozilla.Thunderbird.ESR", matchedEsr!.WingetId);

        var maint = new InstalledApp
        {
            Name = "Mozilla Maintenance Service",
            Version = "68.3.0",
            Publisher = "Mozilla",
            FromRegistry = true
        };
        Assert.Null(SoftwareUpdateDatabase.MatchInstalledApp(maint));
    }

    [Theory]
    [InlineData("78.14.0", "162.0", true)]
    [InlineData("3.0.21", "3.0.24", true)]
    [InlineData("26.06", "26.07", true)]
    [InlineData("2024.4", "2026.3.3", true)]
    [InlineData("2026.3.3.58941", "2026.3.3", false)]
    [InlineData("14.42.34433.0", "14.42.34433", false)]
    [InlineData("26.06", "26.06", false)]
    [InlineData("162.0", "78.14.0", false)]
    [InlineData("Unknown", "1.0.0", false)]
    [InlineData("1.2.0", "1.3.0-beta", false)]
    [InlineData("1.3.0-beta", "1.3.0", true)]
    public void VersionComparer_ComparesWindowsSoftwareVersionsAccurately(string installed, string available, bool expected)
    {
        Assert.Equal(expected, VersionComparer.IsNewer(installed, available));
    }

    [Fact]
    public void UpdateDetectionService_DetectsRegistryThunderbirdAndCatalogUpdatesAlongsideWinGet()
    {
        var detector = new UpdateDetectionService();

        var installed = new List<InstalledApp>
        {
            new()
            {
                Name = "Mozilla Thunderbird 78.14.0 (x86 sr)",
                Version = "78.14.0",
                Publisher = "Mozilla",
                WingetId = @"ARP\Machine\X86\Mozilla Thunderbird 78.14.0 (x86 sr)",
                FromRegistry = true,
                FromWinGet = true
            },
            new()
            {
                Name = "NVDA 2026.3.3",
                Version = "2026.3.3.58941",
                Publisher = "NV Access",
                FromRegistry = true
            },
            new()
            {
                Name = "7-Zip 26.06 (x64)",
                Version = "26.06",
                Publisher = "Igor Pavlov",
                WingetId = "7zip.7zip",
                FromRegistry = true,
                FromWinGet = true
            },
            new()
            {
                Name = "VLC media player",
                Version = "3.0.20",
                Publisher = "VideoLAN",
                FromRegistry = true
            },
            new()
            {
                Name = "Custom Unlisted Utility",
                Version = "1.0.0",
                Publisher = "Acme Dev",
                FromRegistry = true
            }
        };

        var wingetUpgrades = new List<UpdatableApp>
        {
            new()
            {
                Name = "Outlook for Windows",
                Id = "Microsoft.Outlook",
                CurrentVersion = "1.2026.1013.100",
                AvailableVersion = "1.2026.1201.200",
                Source = "winget"
            }
        };

        var catalogById = new Dictionary<string, CatalogVersionRecord>(StringComparer.OrdinalIgnoreCase)
        {
            ["Mozilla.Thunderbird"] = new() { Id = "Mozilla.Thunderbird", Name = "Mozilla Thunderbird", Publisher = "Mozilla", LatestVersion = "162.0" },
            ["NVAccess.NVDA"] = new() { Id = "NVAccess.NVDA", Name = "NVDA", Publisher = "NV Access", LatestVersion = "2026.3.3" },
            ["7zip.7zip"] = new() { Id = "7zip.7zip", Name = "7-Zip", Publisher = "Igor Pavlov", LatestVersion = "26.06" },
            ["VideoLAN.VLC"] = new() { Id = "VideoLAN.VLC", Name = "VLC media player", Publisher = "VideoLAN", LatestVersion = "3.0.24" },
            ["Acme.CustomUnlistedUtility"] = new() { Id = "Acme.CustomUnlistedUtility", Name = "Custom Unlisted Utility", Publisher = "Acme Dev", LatestVersion = "2.1.0" }
        };

        var catalogByNormName = new Dictionary<string, List<CatalogVersionRecord>>(StringComparer.Ordinal)
        {
            [SoftwareUpdateDatabase.NormalizeForMatch("Custom Unlisted Utility")] = new() { catalogById["Acme.CustomUnlistedUtility"] }
        };

        var updates = detector.DetectAllUpdates(installed, wingetUpgrades, catalogById, catalogByNormName);

        // Should find: Outlook (WinGet), Thunderbird (Expanded DB), VLC (Expanded DB), Custom Unlisted Utility (Full Catalog)
        // Should NOT include up-to-date NVDA (2026.3.3.58941 vs 2026.3.3) or 7-Zip (26.06 vs 26.06)
        Assert.Equal(4, updates.Count);

        var tb = Assert.Single(updates, u => u.Id == "Mozilla.Thunderbird");
        Assert.Equal("Mozilla Thunderbird", tb.Name);
        Assert.Equal("78.14.0", tb.CurrentVersion);
        Assert.Equal("162.0", tb.AvailableVersion);
        Assert.False(tb.IsTrackedByWinGet);
        Assert.Contains("Mozilla Thunderbird", tb.AccessibleSummary);
        Assert.Contains("78.14.0", tb.AccessibleSummary);
        Assert.Contains("162.0", tb.AccessibleSummary);

        Assert.Contains(updates, u => u.Id == "VideoLAN.VLC" && u.AvailableVersion == "3.0.24");
        Assert.Contains(updates, u => u.Id == "Microsoft.Outlook" && u.IsTrackedByWinGet);
        Assert.Contains(updates, u => u.Id == "Acme.CustomUnlistedUtility" && u.AvailableVersion == "2.1.0");
        Assert.DoesNotContain(updates, u => u.Id == "NVAccess.NVDA");
        Assert.DoesNotContain(updates, u => u.Id == "7zip.7zip");
    }

    [Fact]
    public void WinGetService_DetectsUntrackedUpgradeExitCodesAndMessages()
    {
        Assert.True(WinGetService.IsUpgradeNotTrackedByWinGet(-1978335189, ""));
        Assert.True(WinGetService.IsUpgradeNotTrackedByWinGet(-1978335212, ""));
        Assert.True(WinGetService.IsUpgradeNotTrackedByWinGet(1, "No installed package found matching input criteria."));
        Assert.False(WinGetService.IsUpgradeNotTrackedByWinGet(0, "Successfully installed"));
    }

    [Fact]
    public void AppVersion_IsUpdatedTo4_3()
    {
        Assert.Equal("4.3", AppUpdateService.AppVersion);
    }

    [Fact]
    public void RealCatalogIntegration_DetectsMozillaThunderbirdUpdateFromRegistryEntry()
    {
        var baseDir = AppContext.BaseDirectory;
        var paths = new AppPaths(baseDir);
        var logger = new LoggerService(paths);
        var db = new CatalogDatabaseService(paths, logger);

        Assert.True(db.HasDatabase);
        var (byId, byNormName) = db.LoadCatalogVersionIndex();
        Assert.True(byId.ContainsKey("Mozilla.Thunderbird"), "catalog.db must contain Mozilla.Thunderbird");

        var installed = new List<InstalledApp>
        {
            new()
            {
                Name = "Mozilla Thunderbird 78.14.0 (x86 sr)",
                Version = "78.14.0",
                Publisher = "Mozilla",
                WingetId = @"ARP\Machine\X86\Mozilla Thunderbird 78.14.0 (x86 sr)",
                FromRegistry = true
            },
            new()
            {
                Name = "7-Zip 23.01 (x64)",
                Version = "23.01",
                Publisher = "Igor Pavlov",
                FromRegistry = true
            },
            new()
            {
                Name = "VLC media player",
                Version = "3.0.18",
                Publisher = "VideoLAN",
                FromRegistry = true
            }
        };

        var detector = new UpdateDetectionService();
        var updates = detector.DetectAllUpdates(installed, Array.Empty<UpdatableApp>(), byId, byNormName);

        Assert.Contains(updates, u => u.Id == "Mozilla.Thunderbird" && u.CurrentVersion == "78.14.0");
        Assert.Contains(updates, u => u.Id == "7zip.7zip" && u.CurrentVersion == "23.01");
        Assert.Contains(updates, u => u.Id == "VideoLAN.VLC" && u.CurrentVersion == "3.0.18");
    }
}
