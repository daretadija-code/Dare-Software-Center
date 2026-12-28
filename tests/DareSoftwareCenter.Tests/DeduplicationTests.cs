using DareSoftwareCenter.Models;
using DareSoftwareCenter.Services;
using Xunit;

namespace DareSoftwareCenter.Tests;

public sealed class DeduplicationTests
{
    [Fact]
    public void MergeAndDeduplicate_CombinesWinGetAndRegistryWithoutDuplicates()
    {
        var agg = new InstalledAppsAggregator();

        var winget = new List<InstalledApp>
        {
            new() { Name = "Mozilla Firefox (x64 sr)", WingetId = "Mozilla.Firefox", Version = "133.0", Source = "winget", FromWinGet = true },
            new() { Name = "7-Zip 24.08 (x64)", WingetId = "7zip.7zip", Version = "24.08", Source = "winget", FromWinGet = true },
            new() { Name = "Very Long Application Name That Gets Tru…", WingetId = "Vendor.LongApp", Version = "2.1.0", Source = "winget", FromWinGet = true }
        };

        var registry = new List<InstalledApp>
        {
            new() { Name = "Mozilla Firefox 133.0 (x64 sr)", Version = "133.0", Publisher = "Mozilla", UninstallString = "\"C:\\Program Files\\Mozilla Firefox\\uninstall\\helper.exe\"", ProductCode = "Mozilla Firefox 133.0", FromRegistry = true },
            new() { Name = "7-Zip 24.08 (x64 edition)", Version = "24.08", Publisher = "Igor Pavlov", UninstallString = "C:\\Program Files\\7-Zip\\Uninstall.exe", ProductCode = "{23170F69-40C1-2702-2408-000001000000}", FromRegistry = true },
            new() { Name = "Very Long Application Name That Gets Truncated By WinGet", Version = "2.1.0", Publisher = "Vendor Inc.", UninstallString = "uninst.exe", FromRegistry = true },
            new() { Name = "Custom Local Utility", Version = "1.0.0", Publisher = "Local Dev", UninstallString = "C:\\Tools\\uninst.exe", FromRegistry = true }
        };

        var merged = agg.MergeAndDeduplicate(winget, registry);

        Assert.Equal(4, merged.Count);

        var firefox = Assert.Single(merged, a => a.WingetId == "Mozilla.Firefox");
        Assert.True(firefox.FromWinGet);
        Assert.True(firefox.FromRegistry);
        Assert.Equal("Mozilla", firefox.Publisher);
        Assert.False(string.IsNullOrWhiteSpace(firefox.UninstallString));

        var longApp = Assert.Single(merged, a => a.WingetId == "Vendor.LongApp");
        Assert.Equal("Very Long Application Name That Gets Truncated By WinGet", longApp.Name);

        var local = Assert.Single(merged, a => a.Name == "Custom Local Utility");
        Assert.False(local.FromWinGet);
        Assert.True(local.FromRegistry);
    }

    [Fact]
    public void MergeAndDeduplicate_WorksWithoutWinGet_AndMapsProductCodes()
    {
        var agg = new InstalledAppsAggregator();
        var pcMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["{1111-2222}"] = "VideoLAN.VLC"
        };

        var registry = new List<InstalledApp>
        {
            new() { Name = "VLC media player", Version = "3.0.21", Publisher = "VideoLAN", ProductCode = "{1111-2222}", UninstallString = "C:\\VLC\\uninstall.exe", FromRegistry = true }
        };

        var merged = agg.MergeAndDeduplicate(Array.Empty<InstalledApp>(), registry, pcMap);
        var vlc = Assert.Single(merged);
        Assert.Equal("VideoLAN.VLC", vlc.WingetId);
        Assert.True(vlc.CanUninstall);
    }
}
