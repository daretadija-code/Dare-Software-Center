using DareSoftwareCenter.Services;
using Xunit;

namespace DareSoftwareCenter.Tests;

public sealed class AppUpdateAndStatsTests
{
    [Theory]
    [InlineData("2.1", "2.2", true)]
    [InlineData("2.1", "2.1.1", true)]
    [InlineData("2.1", "3.0.0", true)]
    [InlineData("2.1", "2.1", false)]
    [InlineData("2.1", "2.1.0", false)]
    [InlineData("2.1", "1.0.0", false)]
    public void IsNewerVersion_ComparesSemanticVersionsAccurately(string current, string latest, bool expected)
    {
        Assert.Equal(expected, AppUpdateService.IsNewerVersion(current, latest));
    }

    [Theory]
    [InlineData("https://github.com/daretadija-code/Dare-Software-Center/releases/download/v2.1/Dare.Software.Center.Setup.exe", true)]
    [InlineData("https://github.com/daretadija-code/Dare-Software-Center/releases/download/v2.2/Dare.Software.Center.Portable.zip", true)]
    [InlineData("http://github.com/daretadija-code/Dare-Software-Center/releases/download/v2.1/file.exe", false)]
    [InlineData("https://evil.example.com/daretadija-code/Dare-Software-Center/releases/download/v2.1/file.exe", false)]
    [InlineData("https://github.com/otheruser/Dare-Software-Center/releases/download/v2.1/file.exe", false)]
    public void IsTrustedOfficialDownloadUrl_AllowsOnlyOfficialGitHubReleasesHttps(string url, bool expected)
    {
        Assert.Equal(expected, AppUpdateService.IsTrustedOfficialDownloadUrl(url));
    }

    [Fact]
    public void ParseGitHubReleaseJson_SelectsMatchingSetupOrPortableAsset()
    {
        var json = """
        {
          "tag_name": "v2.2",
          "name": "Dare Software Center 2.2",
          "body": "Notes here\nSHA256: AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA Dare.Software.Center.Setup.exe",
          "html_url": "https://github.com/daretadija-code/Dare-Software-Center/releases/tag/v2.2",
          "published_at": "2027-01-15T12:00:00Z",
          "assets": [
            {
              "name": "Dare.Software.Center.Setup.exe",
              "browser_download_url": "https://github.com/daretadija-code/Dare-Software-Center/releases/download/v2.2/Dare.Software.Center.Setup.exe",
              "size": 52000000
            },
            {
              "name": "Dare.Software.Center.Portable.zip",
              "browser_download_url": "https://github.com/daretadija-code/Dare-Software-Center/releases/download/v2.2/Dare.Software.Center.Portable.zip",
              "size": 74000000
            },
            {
              "name": "update-manifest.json",
              "browser_download_url": "https://github.com/daretadija-code/Dare-Software-Center/releases/download/v2.2/update-manifest.json",
              "size": 1024
            }
          ]
        }
        """;

        var setupRel = AppUpdateService.ParseGitHubReleaseJson(json, preferPortable: false);
        Assert.NotNull(setupRel);
        Assert.Equal("2.2", setupRel!.Version);
        Assert.False(setupRel.IsPortablePackage);
        Assert.EndsWith(".exe", setupRel.PackageFileName);
        Assert.Equal("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA", setupRel.ExpectedSha256);

        var portableRel = AppUpdateService.ParseGitHubReleaseJson(json, preferPortable: true);
        Assert.NotNull(portableRel);
        Assert.True(portableRel!.IsPortablePackage);
        Assert.EndsWith(".zip", portableRel.PackageFileName);
    }

    [Fact]
    public void GitHubDownloadStats_CountsOnlyRealPackagesAndExcludesAuxiliaryFiles()
    {
        var json = """
        [
          {
            "tag_name": "v2.1",
            "draft": false,
            "prerelease": false,
            "published_at": "2026-12-28T21:00:00Z",
            "assets": [
              { "name": "Dare.Software.Center.Setup.exe", "download_count": 42, "size": 52000000 },
              { "name": "Dare.Software.Center.Portable.zip", "download_count": 18, "size": 74000000 },
              { "name": "update-manifest.json", "download_count": 999, "size": 1200 },
              { "name": "SHA256SUMS.txt", "download_count": 500, "size": 256 }
            ]
          },
          {
            "tag_name": "v2.0",
            "draft": true,
            "prerelease": false,
            "published_at": "2026-12-01T10:00:00Z",
            "assets": [
              { "name": "Dare.Software.Center.Setup.exe", "download_count": 100, "size": 50000000 }
            ]
          }
        ]
        """;

        var releases = GitHubDownloadStatsService.ParseReleasesPageJson(json);
        var snap = GitHubDownloadStatsService.BuildSnapshot(releases, DateTime.UtcNow);

        Assert.Single(snap.Releases); // Draft excluded
        Assert.Equal(60, snap.TotalDownloads); // 42 + 18 (auxiliary 999 + 500 excluded!)
        Assert.Equal(42, snap.SetupExeDownloads);
        Assert.Equal(18, snap.PortableZipDownloads);
        Assert.Equal("2.1", snap.LatestVersion);
        Assert.Equal(60, snap.LatestVersionDownloads);
    }

    [Fact]
    public void BuildLocaleCandidates_ExpandsThreePartAndTwoPartSystemCultures()
    {
        var sr = WinGetService.BuildLocaleCandidates("sr-Latn-RS");
        Assert.Equal(new[] { "sr-Latn-RS", "sr-RS", "sr" }, sr);

        var de = WinGetService.BuildLocaleCandidates("de-DE");
        Assert.Equal(new[] { "de-DE", "de" }, de);
    }

    [Fact]
    public void PickBestInstaller_PrefersSystemLocaleOverEnglishWhenBothExistForX64()
    {
        var yaml = """
        Installers:
        - Architecture: x64
          InstallerLocale: en-US
          InstallerType: exe
          InstallerUrl: https://example.org/app-en-x64.exe
          InstallerSha256: 1111111111111111111111111111111111111111111111111111111111111111
        - Architecture: x64
          InstallerLocale: sr-RS
          InstallerType: exe
          InstallerUrl: https://example.org/app-sr-x64.exe
          InstallerSha256: 2222222222222222222222222222222222222222222222222222222222222222
        """;

        var locales = WinGetService.BuildLocaleCandidates("sr-Latn-RS");
        var picked = DirectManifestFallbackService.PickBestInstaller(yaml, locales);
        Assert.Equal("https://example.org/app-sr-x64.exe", picked.Url);
    }
}
