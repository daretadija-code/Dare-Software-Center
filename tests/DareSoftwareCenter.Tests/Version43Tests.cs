using System.IO;
using DareSoftwareCenter.Localization;
using DareSoftwareCenter.Models;
using DareSoftwareCenter.Services;
using Xunit;

namespace DareSoftwareCenter.Tests;

[Collection("Localization")]
public sealed class Version43Tests
{
    // ==================== 1. REPEATED UPDATES BUG FIX (VC++ x64/x86, WinRAR, < version) ====================

    [Fact]
    public void UpdateDetection_DoesNotRepeatUpdates_ForVisualCppV14AndWinRarWhenAlreadyUpToDate()
    {
        var aggregator = new InstalledAppsAggregator();
        var detector = new UpdateDetectionService();

        var wingetInstalled = new List<InstalledApp>
        {
            new() { Name = "Microsoft Visual C++ 2015-2022 Redistributable (x64)", WingetId = "Microsoft.VCRedist.2015+.x64", Version = "14.44.35211.0", FromWinGet = true },
            new() { Name = "Microsoft Visual C++ 2015-2022 Redistributable (x86)", WingetId = "Microsoft.VCRedist.2015+.x86", Version = "14.44.35211.0", FromWinGet = true },
            new() { Name = "WinRAR 7.30 (64-bit)", WingetId = "RARLab.WinRAR", Version = "< 7.30.0", FromWinGet = true }
        };

        // Fresh Windows Registry already reflects the updated versions installed!
        var registryInstalled = new List<InstalledApp>
        {
            new() { Name = "Microsoft Visual C++ v14 Redistributable (x64) - 14.52.37029", Version = "14.52.37029.0", Publisher = "Microsoft Corporation", Architecture = "x64", FromRegistry = true },
            new() { Name = "Microsoft Visual C++ v14 Redistributable (x86) - 14.52.37029", Version = "14.52.37029.0", Publisher = "Microsoft Corporation", Architecture = "x86", FromRegistry = true },
            new() { Name = "WinRAR 7.30 (64-bit)", Version = "7.30.0", Publisher = "win.rar GmbH", Architecture = "x64", ProductCode = "WinRAR archiver", FromRegistry = true }
        };

        // Stale/phantom winget upgrade output that previously caused infinite repeated update loops
        var wingetUpgrades = new List<UpdatableApp>
        {
            new() { Name = "Microsoft Visual C++ 2015-2022 Redistributable (x64)", Id = "Microsoft.VCRedist.2015+.x64", CurrentVersion = "14.44.35211.0", AvailableVersion = "14.52.37029.0" },
            new() { Name = "Microsoft Visual C++ 2015-2022 Redistributable (x86)", Id = "Microsoft.VCRedist.2015+.x86", CurrentVersion = "14.44.35211.0", AvailableVersion = "14.52.37029.0" },
            new() { Name = "WinRAR", Id = "RARLab.WinRAR", CurrentVersion = "< 7.30.0", AvailableVersion = "7.30.0" }
        };

        var catalogById = new Dictionary<string, CatalogVersionRecord>(StringComparer.OrdinalIgnoreCase)
        {
            ["Microsoft.VCRedist.2015+.x64"] = new() { Id = "Microsoft.VCRedist.2015+.x64", Name = "Microsoft Visual C++ 2015-2022 Redistributable (x64)", Publisher = "Microsoft", LatestVersion = "14.52.37029.0" },
            ["Microsoft.VCRedist.2015+.x86"] = new() { Id = "Microsoft.VCRedist.2015+.x86", Name = "Microsoft Visual C++ 2015-2022 Redistributable (x86)", Publisher = "Microsoft", LatestVersion = "14.52.37029.0" },
            ["RARLab.WinRAR"] = new() { Id = "RARLab.WinRAR", Name = "WinRAR", Publisher = "win.rar GmbH", LatestVersion = "7.30.0" }
        };

        var merged = aggregator.MergeAndDeduplicate(wingetInstalled, registryInstalled);
        var updates = detector.DetectAllUpdates(merged, wingetUpgrades, catalogById, new Dictionary<string, List<CatalogVersionRecord>>());

        Assert.Empty(updates);
    }

    [Fact]
    public void Aggregator_KeepsVisualCppX64AndX86Distinct_AndDetectsOnlyOutdatedArchitecture()
    {
        var aggregator = new InstalledAppsAggregator();
        var detector = new UpdateDetectionService();

        var registryInstalled = new List<InstalledApp>
        {
            new() { Name = "Microsoft Visual C++ v14 Redistributable (x64) - 14.52.37029", Version = "14.52.37029.0", Publisher = "Microsoft Corporation", Architecture = "x64", FromRegistry = true },
            new() { Name = "Microsoft Visual C++ 2015-2022 Redistributable (x86) - 14.40.33816", Version = "14.40.33816.0", Publisher = "Microsoft Corporation", Architecture = "x86", FromRegistry = true }
        };

        var catalogById = new Dictionary<string, CatalogVersionRecord>(StringComparer.OrdinalIgnoreCase)
        {
            ["Microsoft.VCRedist.2015+.x64"] = new() { Id = "Microsoft.VCRedist.2015+.x64", Name = "VC++ x64", Publisher = "Microsoft", LatestVersion = "14.52.37029.0" },
            ["Microsoft.VCRedist.2015+.x86"] = new() { Id = "Microsoft.VCRedist.2015+.x86", Name = "VC++ x86", Publisher = "Microsoft", LatestVersion = "14.52.37029.0" }
        };

        var merged = aggregator.MergeAndDeduplicate(Array.Empty<InstalledApp>(), registryInstalled);
        Assert.Equal(2, merged.Count);

        var updates = detector.DetectAllUpdates(merged, Array.Empty<UpdatableApp>(), catalogById, new Dictionary<string, List<CatalogVersionRecord>>());
        var onlyUpdate = Assert.Single(updates);
        Assert.Equal("Microsoft.VCRedist.2015+.x86", onlyUpdate.Id);
        Assert.Equal("14.40.33816.0", onlyUpdate.CurrentVersion);
    }

    [Fact]
    public void UpdateDetection_StillDetectsRealWinRarUpdateWhenOlderVersionInstalled()
    {
        var detector = new UpdateDetectionService();
        var installed = new List<InstalledApp>
        {
            new() { Name = "WinRAR 7.01 (64-bit)", Version = "7.01.0", Publisher = "win.rar GmbH", Architecture = "x64", FromRegistry = true }
        };
        var catalogById = new Dictionary<string, CatalogVersionRecord>(StringComparer.OrdinalIgnoreCase)
        {
            ["RARLab.WinRAR"] = new() { Id = "RARLab.WinRAR", Name = "WinRAR", Publisher = "win.rar GmbH", LatestVersion = "7.30.0" }
        };

        var updates = detector.DetectAllUpdates(installed, Array.Empty<UpdatableApp>(), catalogById, new Dictionary<string, List<CatalogVersionRecord>>());
        var winrar = Assert.Single(updates);
        Assert.Equal("RARLab.WinRAR", winrar.Id);
        Assert.Equal("7.01.0", winrar.CurrentVersion);
        Assert.Equal("7.30.0", winrar.AvailableVersion);
    }

    // ==================== 2. 30-TAB SETTINGS SYSTEM & 4 NEW GENERAL TABS ====================

    [Fact]
    public void SettingsTabManager_HasExact30GeneralTabsWithAccurateDynamicPositions()
    {
        var mgr = new SettingsTabManager();
        Assert.Equal(30, mgr.Tabs.Count);
        Assert.Equal(30, mgr.EnabledTabCount);

        // Verify the 4 new general tabs occupy exact Dare World Radio-aligned positions when all 30 enabled
        var updatesTab = mgr.GetTabByKey(SettingsTabManager.KeyUpdates)!;
        var whatsNewTab = mgr.GetTabByKey(SettingsTabManager.KeyWhatsNew)!;
        var dlStatsTab = mgr.GetTabByKey(SettingsTabManager.KeyDownloadStats)!;
        var updStatsTab = mgr.GetTabByKey(SettingsTabManager.KeyUpdateStats)!;

        Assert.Equal(8, updatesTab.VisiblePosition);
        Assert.Equal(30, updatesTab.VisibleTotal);
        Assert.Equal(13, whatsNewTab.VisiblePosition);
        Assert.Equal(30, whatsNewTab.VisibleTotal);
        Assert.Equal(14, dlStatsTab.VisiblePosition);
        Assert.Equal(30, dlStatsTab.VisibleTotal);
        Assert.Equal(15, updStatsTab.VisiblePosition);
        Assert.Equal(30, updStatsTab.VisibleTotal);

        // Disabling 2 tabs before Tab 8 dynamically updates ALL positions and total so counts are NEVER inaccurate
        mgr.SetTabEnabled("installation", false);
        mgr.SetTabEnabled("catalog", false);

        Assert.Equal(28, mgr.EnabledTabCount);
        Assert.Equal(6, updatesTab.VisiblePosition);
        Assert.Equal(28, updatesTab.VisibleTotal);
        Assert.Equal(12, dlStatsTab.VisiblePosition);
        Assert.Equal(28, dlStatsTab.VisibleTotal);

        // Tab 29 (Manage Tabs) and Tab 1 (General) cannot be disabled to prevent lockout
        mgr.SetTabEnabled(SettingsTabManager.KeyTabVisibility, false);
        Assert.True(mgr.GetTabByKey(SettingsTabManager.KeyTabVisibility)!.IsEnabled);

        mgr.EnableAllTabs();
        Assert.Equal(30, mgr.EnabledTabCount);
        Assert.Equal(14, dlStatsTab.VisiblePosition);
    }

    // ==================== 3. WHAT'S NEW & COPY BUTTON ====================

    [Fact]
    public void VersionHistoryService_Loads43AndFormatsCleanCopyTextWithProgramName()
    {
        var loc = LocalizationService.Instance;
        loc.LoadLanguage("sr-Latn");

        var svc = new VersionHistoryService();
        Assert.NotEmpty(svc.Releases);
        Assert.NotNull(svc.LatestRelease);
        Assert.Equal("4.4", svc.LatestRelease!.Version);

        var singleCopy = svc.FormatSingleVersionForCopy(svc.LatestRelease, loc);
        Assert.Contains("Dare Software Center 4.4", singleCopy);
        Assert.Contains("Šta je novo", singleCopy);

        var allCopy = svc.FormatAllVersionsForCopy(loc);
        Assert.Contains("Dare Software Center", allCopy);
        Assert.Contains("4.4", allCopy);
        Assert.Contains("4.3", allCopy);
        Assert.Contains("4.2", allCopy);

        var displayItems = svc.BuildDisplayItems(loc);
        Assert.NotEmpty(displayItems);
        Assert.True(displayItems[0].IsLatest);
        Assert.True(displayItems[0].IsExpanded);
        Assert.NotEmpty(displayItems[0].Sections);
        Assert.All(displayItems[0].Sections, sec =>
        {
            Assert.False(string.IsNullOrWhiteSpace(sec.CopyText));
            Assert.Contains("Dare Software Center", sec.CopyText);
        });
    }

    // ==================== 4. SEPARATE UPDATE STATISTICS (REAL DATA ONLY, ZERO FABRICATION) ====================

    [Fact]
    public void AppUpdateStatsService_TracksRealChecksDownloadsAndVerifiedUpdatesOnly()
    {
        var root = Path.Combine(Path.GetTempPath(), $"dsc_updstats_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "portable.flag"), "portable");

        try
        {
            var paths = new AppPaths(root);
            var stats = new AppUpdateStatsService(paths);

            // Fresh installation starts at genuine 0 — never fabricated numbers
            var initial = stats.Load();
            Assert.Equal(0, initial.TotalSuccessfulUpdates);
            Assert.Equal(0, initial.TotalUpdatePackagesDownloaded);
            Assert.Equal(0, initial.TotalChecksPerformed);
            Assert.Empty(initial.Events);

            // Record real check, package download, and confirmed self-update separately
            stats.RecordCheckResult(new AppUpdateCheckResult { Success = true, IsUpdateAvailable = false, CurrentVersion = "4.3" });
            stats.RecordPackageDownloaded("4.2", "4.3", "Dare.Software.Center.4.3.Setup.exe");
            stats.RecordPostUpdateVerification(new PostUpdateVerificationResult
            {
                HasPostUpdateEvent = true,
                IsSuccess = true,
                PreviousVersion = "4.2",
                TargetVersion = "4.3",
                RunningVersion = "4.3",
                CleanedArtifactCount = 3
            });

            var after = stats.Load();
            Assert.Equal(1, after.TotalChecksPerformed);
            Assert.Equal(1, after.TotalUpdatePackagesDownloaded);
            Assert.Equal(1, after.TotalSuccessfulUpdates);
            Assert.Equal(0, after.TotalFailedOrRolledBackUpdates);
            Assert.Equal("4.2", after.LastSuccessfulFromVersion);
            Assert.Equal("4.3", after.LastSuccessfulToVersion);
            Assert.Equal(3, after.Events.Count);

            var report = stats.FormatAccessibleReport(after, "4.3");
            Assert.Contains("Dare Software Center 4.3", report);
            Assert.Contains("1", report);
        }
        finally
        {
            try { Directory.Delete(root, true); } catch { }
        }
    }

    // ==================== 5. ACCESSIBILITY INFO & AUDACITY 4.0 / 3.7.9 ====================

    [Fact]
    public void ProgramAccessibilityService_MarksAudacity4WarningAndAudacity379Accessible_NeverFabricatesUnknown()
    {
        var aud4 = ProgramAccessibilityService.GetInfo("Audacity.Audacity");
        Assert.Equal(ProgramAccessibilityRating.IssuesReported, aud4.Rating);
        Assert.True(aud4.IsUserReport);
        Assert.Equal("Gradimir", aud4.ReportedBy);
        Assert.Equal("3.7.9", aud4.RecommendedVersion);
        Assert.True(ProgramAccessibilityService.RequiresAccessibilityInstallWarning("Audacity.Audacity"));

        var aud379 = ProgramAccessibilityService.GetInfo("Audacity.Audacity.3.7.9");
        Assert.Equal(ProgramAccessibilityRating.Accessible, aud379.Rating);
        Assert.False(ProgramAccessibilityService.RequiresAccessibilityInstallWarning("Audacity.Audacity.3.7.9"));

        // Unknown / unverified apps must honestly report NotVerified (never fabricated)
        var unknown = ProgramAccessibilityService.GetInfo("SomeVendor.UnverifiedTool");
        Assert.Equal(ProgramAccessibilityRating.NotVerified, unknown.Rating);
    }

    [Fact]
    public void UpdateDetection_ShowsAudacity4AvailableWhen379Installed_WithAccessibilityWarning()
    {
        var detector = new UpdateDetectionService();
        var installed = new List<InstalledApp>
        {
            new() { Name = "Audacity 3.7.9", Version = "3.7.9", Publisher = "Audacity", FromRegistry = true }
        };
        var catalogById = new Dictionary<string, CatalogVersionRecord>(StringComparer.OrdinalIgnoreCase)
        {
            ["Audacity.Audacity"] = new() { Id = "Audacity.Audacity", Name = "Audacity", Publisher = "Audacity", LatestVersion = "4.0.2" }
        };

        var updates = detector.DetectAllUpdates(installed, Array.Empty<UpdatableApp>(), catalogById, new Dictionary<string, List<CatalogVersionRecord>>());
        var audUpdate = Assert.Single(updates);
        Assert.Equal("Audacity.Audacity", audUpdate.Id);
        Assert.Equal("3.7.9", audUpdate.CurrentVersion);
        Assert.Equal("4.0.2", audUpdate.AvailableVersion);
        Assert.True(audUpdate.HasAccessibilityWarning);
        Assert.False(string.IsNullOrWhiteSpace(audUpdate.AccessibilityWarningNote));
    }

    // ==================== 6. MICROSOFT OFFICE 2021 / 2024 OFFICIAL LEGAL PACKAGES ====================

    [Fact]
    public void MicrosoftOfficeInstaller_UsesOnlyOfficialMicrosoftCdnAndLegalXmlWithoutActivators()
    {
        Assert.True(MicrosoftOfficeInstallerService.IsTrustedOfficialMicrosoftCdnUrl(MicrosoftOfficeInstallerService.OfficialOdtSetupUrl));
        Assert.False(MicrosoftOfficeInstallerService.IsTrustedOfficialMicrosoftCdnUrl("http://officecdn.microsoft.com/pr/wsus/setup.exe"));
        Assert.False(MicrosoftOfficeInstallerService.IsTrustedOfficialMicrosoftCdnUrl("https://evil.example.com/setup.exe"));

        Assert.True(MicrosoftOfficeInstallerService.TryGetEdition("Microsoft.Office.2021", out var office2021));
        Assert.Equal("Microsoft Office 2021", office2021.DisplayName);

        var xml = MicrosoftOfficeInstallerService.BuildOfficialConfigurationXml(office2021, silent: true, matchOsLanguage: true);
        Assert.Contains("HomeBusiness2021Retail", xml);
        Assert.Contains("MatchOS", xml);
        Assert.DoesNotContain("PIDKEY", xml, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("KMS", xml, StringComparison.OrdinalIgnoreCase);
    }

    // ==================== 7. CATALOG CONTAINS BOTH AUDACITY 4.0 & 3.7.9 AND OFFICE 2021 ====================

    [Fact]
    public void BundledCatalog_ContainsAudacity40_Audacity379_AndMicrosoftOffice2021()
    {
        var paths = new AppPaths(AppContext.BaseDirectory);
        var logger = new LoggerService(paths);
        var db = new CatalogDatabaseService(paths, logger);

        Assert.True(db.HasDatabase);

        var aud4 = db.GetPackageById("Audacity.Audacity");
        Assert.NotNull(aud4);
        Assert.StartsWith("4.", aud4!.LatestVersion);

        var aud379 = db.GetPackageById("Audacity.Audacity.3.7.9");
        Assert.NotNull(aud379);
        Assert.Equal("3.7.9", aud379!.LatestVersion);

        var office2021 = db.GetPackageById("Microsoft.Office.2021");
        Assert.NotNull(office2021);
        Assert.Equal("office", office2021!.CategoryId);
        Assert.Contains("Microsoft Office 2021", office2021.Name);

        Assert.NotNull(db.GetPackageById("Microsoft.Office.2021.HomeStudent"));
        Assert.NotNull(db.GetPackageById("Microsoft.Office.2021.ProPlus"));
        Assert.NotNull(db.GetPackageById("Microsoft.Office.2024"));
    }
}
