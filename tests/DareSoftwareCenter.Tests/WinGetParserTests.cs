using DareSoftwareCenter.Services;
using Xunit;

namespace DareSoftwareCenter.Tests;

public sealed class WinGetParserTests
{
    [Fact]
    public void ParseWinGetListOutput_ParsesStandardTableWithSpinners()
    {
        var sample = "\r-\r\\\r|\r/\rName                      Id                    Version    Available  Source\n"
                   + "----------------------------------------------------------------------------\n"
                   + "Mozilla Firefox           Mozilla.Firefox       132.0      133.0      winget\n"
                   + "7-Zip 24.08 (x64)         7zip.7zip             24.08                 winget\n"
                   + "NVDA                      NVAccess.NVDA         2024.4                winget\n";

        var items = WinGetService.ParseWinGetListOutput(sample);
        Assert.Equal(3, items.Count);
        Assert.Equal("Mozilla.Firefox", items[0].WingetId);
        Assert.Equal("133.0", items[0].AvailableVersion);
        Assert.Equal("NVAccess.NVDA", items[2].WingetId);
    }

    [Fact]
    public void ParseWinGetUpgradeOutput_ParsesUpgradesAndStopsAtFooter()
    {
        var sample = "Name                 Id                Version  Available  Source\n"
                   + "------------------------------------------------------------------\n"
                   + "Mozilla Firefox      Mozilla.Firefox   132.0    133.0      winget\n"
                   + "VLC media player     VideoLAN.VLC      3.0.20   3.0.21     winget\n"
                   + "2 upgrades available.\n";

        var upgrades = WinGetService.ParseWinGetUpgradeOutput(sample);
        Assert.Equal(2, upgrades.Count);
        Assert.Equal("Mozilla.Firefox", upgrades[0].Id);
        Assert.Equal("3.0.21", upgrades[1].AvailableVersion);
    }

    [Fact]
    public void ParseWinGetShowOutput_ExtractsMetadata()
    {
        var sample = "Found NVDA [NVAccess.NVDA]\n"
                   + "Version: 2024.4\n"
                   + "Publisher: NV Access\n"
                   + "Homepage: https://www.nvaccess.org/\n"
                   + "License: GPL-2.0\n"
                   + "Description: Free screen reader for Windows.\n"
                   + "Installer Type: nullsoft\n"
                   + "Installer Url: https://download.nvaccess.org/releases/2024.4/nvda_2024.4.exe\n";

        var details = WinGetService.ParseWinGetShowOutput("NVAccess.NVDA", sample);
        Assert.NotNull(details);
        Assert.Equal("NVDA", details!.Name);
        Assert.Equal("NV Access", details.Publisher);
        Assert.Equal("https://www.nvaccess.org/", details.Homepage);
        Assert.Equal("GPL-2.0", details.License);
    }

    [Fact]
    public void SplitCommandLine_HandlesQuotedAndMsiExecCommands()
    {
        var (exe1, args1) = DirectManifestFallbackService.SplitCommandLine("\"C:\\Program Files\\App\\uninstall.exe\" /S");
        Assert.Equal("C:\\Program Files\\App\\uninstall.exe", exe1);
        Assert.Equal("/S", args1);

        var (exe2, args2) = DirectManifestFallbackService.SplitCommandLine("MsiExec.exe /X{1234-5678} /qn");
        Assert.Equal("MsiExec.exe", exe2);
        Assert.Equal("/X{1234-5678} /qn", args2);
    }
}
