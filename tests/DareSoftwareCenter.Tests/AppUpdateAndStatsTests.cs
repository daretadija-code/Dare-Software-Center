using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DareSoftwareCenter.Services;
using Xunit;

namespace DareSoftwareCenter.Tests;

public sealed class AppUpdateAndStatsTests
{
    [Theory]
    [InlineData("2.1", "2.2", true)]
    [InlineData("2.1", "2.1.1", true)]
    [InlineData("2.1", "3.0.0", true)]
    [InlineData("3.2", "4.2", true)]
    [InlineData("4.2", "4.2", false)]
    [InlineData("4.2", "4.2.0", false)]
    [InlineData("4.2", "3.2", false)]
    public void IsNewerVersion_ComparesSemanticVersionsAccurately(string current, string latest, bool expected)
    {
        Assert.Equal(expected, AppUpdateService.IsNewerVersion(current, latest));
    }

    [Theory]
    [InlineData("3.2", "4.2", UpdateKind.MajorUpdate)]
    [InlineData("4.2", "5.0", UpdateKind.MajorUpdate)]
    [InlineData("4.2", "4.3", UpdateKind.SmallUpdate)]
    [InlineData("4.2", "4.2.1", UpdateKind.SmallUpdate)]
    public void ClassifyUpdateKind_DistinguishesMajorAndSmallUpdates(string current, string latest, UpdateKind expected)
    {
        Assert.Equal(expected, AppUpdateService.ClassifyUpdateKind(current, latest));
    }

    [Theory]
    [InlineData("https://github.com/daretadija-code/Dare-Software-Center/releases/download/v4.2/Dare.Software.Center.4.2.Setup.exe", true)]
    [InlineData("https://github.com/daretadija-code/Dare-Software-Center/releases/download/v4.2/Dare.Software.Center.4.2.Portable.zip", true)]
    [InlineData("http://github.com/daretadija-code/Dare-Software-Center/releases/download/v4.2/file.exe", false)]
    [InlineData("https://evil.example.com/daretadija-code/Dare-Software-Center/releases/download/v4.2/file.exe", false)]
    [InlineData("https://github.com/otheruser/Dare-Software-Center/releases/download/v4.2/file.exe", false)]
    public void IsTrustedOfficialDownloadUrl_AllowsOnlyOfficialGitHubReleasesHttps(string url, bool expected)
    {
        Assert.Equal(expected, AppUpdateService.IsTrustedOfficialDownloadUrl(url));
    }

    [Fact]
    public void ParseGitHubReleaseJson_SelectsMatchingSetupOrPortableAsset()
    {
        var json = """
        {
          "tag_name": "v4.2",
          "name": "Dare Software Center 4.2",
          "body": "Notes here\nSHA256: AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA Dare.Software.Center.4.2.Setup.exe",
          "html_url": "https://github.com/daretadija-code/Dare-Software-Center/releases/tag/v4.2",
          "published_at": "2026-12-31T12:00:00Z",
          "assets": [
            {
              "name": "Dare.Software.Center.4.2.Setup.exe",
              "browser_download_url": "https://github.com/daretadija-code/Dare-Software-Center/releases/download/v4.2/Dare.Software.Center.4.2.Setup.exe",
              "size": 52000000
            },
            {
              "name": "Dare.Software.Center.4.2.Portable.zip",
              "browser_download_url": "https://github.com/daretadija-code/Dare-Software-Center/releases/download/v4.2/Dare.Software.Center.4.2.Portable.zip",
              "size": 74000000
            },
            {
              "name": "update-manifest.json",
              "browser_download_url": "https://github.com/daretadija-code/Dare-Software-Center/releases/download/v4.2/update-manifest.json",
              "size": 1024
            }
          ]
        }
        """;

        var setupRel = AppUpdateService.ParseGitHubReleaseJson(json, preferPortable: false, currentVersion: "3.2");
        Assert.NotNull(setupRel);
        Assert.Equal("4.2", setupRel!.Version);
        Assert.False(setupRel.IsPortablePackage);
        Assert.Equal(UpdateDeliveryMode.SilentInstaller, setupRel.DeliveryMode);
        Assert.Equal(UpdateKind.MajorUpdate, setupRel.UpdateKind);
        Assert.EndsWith(".exe", setupRel.PackageFileName);
        Assert.Equal("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA", setupRel.ExpectedSha256);

        var portableRel = AppUpdateService.ParseGitHubReleaseJson(json, preferPortable: true, currentVersion: "3.2");
        Assert.NotNull(portableRel);
        Assert.True(portableRel!.IsPortablePackage);
        Assert.Equal(UpdateDeliveryMode.PortableZip, portableRel.DeliveryMode);
        Assert.EndsWith(".zip", portableRel.PackageFileName);
    }

    [Fact]
    public void ParseWindowsManifest_ParsesDareWorldRadioStandardSchema()
    {
        var manifest = """
        {
          "schema_version": 1,
          "platform": "windows",
          "version": "4.2",
          "tag_name": "v4.2",
          "published_at_utc": "2026-12-31T10:00:00Z",
          "prerelease": false,
          "setup_file": "Dare.Software.Center.4.2.Setup.exe",
          "setup_sha256": "1111111111111111111111111111111111111111111111111111111111111111",
          "setup_size_bytes": 53000000,
          "portable_file": "Dare.Software.Center.4.2.Portable.zip",
          "portable_sha256": "2222222222222222222222222222222222222222222222222222222222222222",
          "portable_size_bytes": 75000000,
          "release_notes": "Auto-update parity with Dare World Radio."
        }
        """;

        var setup = AppUpdateService.ParseWindowsManifest(manifest, isPortableMode: false, currentVersion: "3.2");
        Assert.NotNull(setup);
        Assert.Equal("4.2", setup!.Version);
        Assert.Equal("v4.2", setup.TagName);
        Assert.Equal("Dare.Software.Center.4.2.Setup.exe", setup.PackageFileName);
        Assert.Equal("1111111111111111111111111111111111111111111111111111111111111111", setup.ExpectedSha256);
        Assert.Equal(UpdateDeliveryMode.SilentInstaller, setup.DeliveryMode);
        Assert.Equal(UpdateKind.MajorUpdate, setup.UpdateKind);
        Assert.True(AppUpdateService.IsTrustedOfficialDownloadUrl(setup.PackageDownloadUrl));

        var portable = AppUpdateService.ParseWindowsManifest(manifest, isPortableMode: true, currentVersion: "4.1");
        Assert.NotNull(portable);
        Assert.Equal("Dare.Software.Center.4.2.Portable.zip", portable!.PackageFileName);
        Assert.Equal("2222222222222222222222222222222222222222222222222222222222222222", portable.ExpectedSha256);
        Assert.Equal(UpdateDeliveryMode.PortableZip, portable.DeliveryMode);
        Assert.Equal(UpdateKind.SmallUpdate, portable.UpdateKind);
    }

    [Fact]
    public void BuildSilentInstallerArguments_ProducesWizardFreeAutoUpdateArgs()
    {
        var argsUser = AppUpdateService.BuildSilentInstallerArguments(@"C:\Apps\Dare Software Center\", "sr-Latn", @"C:\Logs\u.log", requiresElevation: false);
        Assert.Contains("/VERYSILENT", argsUser);
        Assert.Contains("/SUPPRESSMSGBOXES", argsUser);
        Assert.Contains("/NORESTART", argsUser);
        Assert.Contains("/AUTOUPDATE=1", argsUser);
        Assert.Contains("/CURRENTUSER", argsUser);
        Assert.Contains("/LANG=serbian", argsUser);
        Assert.Contains("/DIR=\"C:\\Apps\\Dare Software Center\"", argsUser);

        var argsAdmin = AppUpdateService.BuildSilentInstallerArguments(@"C:\Program Files\Dare Software Center", "en", @"C:\Logs\u.log", requiresElevation: true);
        Assert.Contains("/ALLUSERS", argsAdmin);
        Assert.Contains("/LANG=english", argsAdmin);
    }

    [Fact]
    public void ApplyPortableUpdateWithRollback_PreservesUserDataAndRollsBackOnFailure()
    {
        var root = Path.Combine(Path.GetTempPath(), $"dsc_rollback_test_{Guid.NewGuid():N}");
        var targetDir = Path.Combine(root, "App");
        var stagingDir = Path.Combine(root, "Staging");
        var backupDir = Path.Combine(root, "Backup");

        try
        {
            Directory.CreateDirectory(Path.Combine(targetDir, "UserData"));
            File.WriteAllText(Path.Combine(targetDir, "DareSoftwareCenter.exe"), "OLD_EXE_32");
            File.WriteAllText(Path.Combine(targetDir, "portable.flag"), "portable");
            File.WriteAllText(Path.Combine(targetDir, "UserData", "settings.json"), "{\"Language\":\"sr-Cyrl\"}");

            Directory.CreateDirectory(stagingDir);
            File.WriteAllText(Path.Combine(stagingDir, "DareSoftwareCenter.exe"), "NEW_EXE_42");
            File.WriteAllText(Path.Combine(stagingDir, "new_module.dll"), "DLL_42");

            // 1. Simulated failure triggers full automatic rollback while preserving UserData & portable.flag
            var failRes = AppUpdateService.ApplyPortableUpdateWithRollback(targetDir, stagingDir, backupDir, simulateFailureAfterCopy: true);
            Assert.False(failRes.Success);
            Assert.True(failRes.RolledBack);
            Assert.Equal("OLD_EXE_32", File.ReadAllText(Path.Combine(targetDir, "DareSoftwareCenter.exe")));
            Assert.False(File.Exists(Path.Combine(targetDir, "new_module.dll")));
            Assert.Equal("{\"Language\":\"sr-Cyrl\"}", File.ReadAllText(Path.Combine(targetDir, "UserData", "settings.json")));
            Assert.True(File.Exists(Path.Combine(targetDir, "portable.flag")));

            // 2. Clean update succeeds while keeping UserData & portable.flag intact
            var okRes = AppUpdateService.ApplyPortableUpdateWithRollback(targetDir, stagingDir, backupDir, simulateFailureAfterCopy: false);
            Assert.True(okRes.Success);
            Assert.False(okRes.RolledBack);
            Assert.Equal("NEW_EXE_42", File.ReadAllText(Path.Combine(targetDir, "DareSoftwareCenter.exe")));
            Assert.True(File.Exists(Path.Combine(targetDir, "new_module.dll")));
            Assert.Equal("{\"Language\":\"sr-Cyrl\"}", File.ReadAllText(Path.Combine(targetDir, "UserData", "settings.json")));
            Assert.True(File.Exists(Path.Combine(targetDir, "portable.flag")));
        }
        finally
        {
            try { Directory.Delete(root, true); } catch { }
        }
    }

    [Fact]
    public void VerifyAndFinalizePostUpdate_CleansUpdatesDirOnlyAfterConfirmedVersionAndNeverTouchesUserSettings()
    {
        var root = Path.Combine(Path.GetTempPath(), $"dsc_postupdate_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "portable.flag"), "portable");

        try
        {
            var paths = new AppPaths(root);
            var logger = new LoggerService(paths);
            using var updater = new AppUpdateService(paths, logger);

            // Create protected user settings outside UpdatesDirectory
            File.WriteAllText(paths.SettingsFilePath, "{\"Language\":\"en\"}");

            // Create old update package and backup inside UpdatesDirectory
            var oldPkg = Path.Combine(paths.UpdatesDirectory, "Dare.Software.Center.4.2.Portable.zip");
            var oldBackup = Path.Combine(paths.UpdatesDirectory, "AppBackup_v3.2");
            Directory.CreateDirectory(oldBackup);
            File.WriteAllText(oldPkg, "dummy");
            File.WriteAllText(Path.Combine(oldBackup, "old.dll"), "old");

            var completed = new UpdateCompletedRecord
            {
                PreviousVersion = "3.2",
                TargetVersion = "4.2",
                DownloadedPackagePath = oldPkg,
                AppBackupDir = oldBackup,
                TimestampUtc = DateTime.UtcNow
            };
            File.WriteAllText(updater.UpdateCompletedMarkerPath, JsonSerializer.Serialize(completed));

            // 1. If running version does NOT match target (e.g. still 3.2), must NOT report success or delete backups
            var mismatch = updater.VerifyAndFinalizePostUpdate(runningVersionOverride: "3.2");
            Assert.True(mismatch.HasPostUpdateEvent);
            Assert.False(mismatch.IsSuccess);
            Assert.True(File.Exists(oldPkg));
            Assert.True(Directory.Exists(oldBackup));

            // 2. Rewrite marker and verify when running version IS 4.2 -> confirms success and cleans UpdatesDirectory artifacts
            File.WriteAllText(updater.UpdateCompletedMarkerPath, JsonSerializer.Serialize(completed));
            var confirmed = updater.VerifyAndFinalizePostUpdate(runningVersionOverride: "4.2");
            Assert.True(confirmed.HasPostUpdateEvent);
            Assert.True(confirmed.IsSuccess);
            Assert.Equal("3.2", confirmed.PreviousVersion);
            Assert.Equal("4.2", confirmed.RunningVersion);
            Assert.True(confirmed.CleanedArtifactCount >= 2);
            Assert.False(File.Exists(oldPkg));
            Assert.False(Directory.Exists(oldBackup));
            Assert.True(File.Exists(paths.SettingsFilePath)); // User settings strictly preserved!

            // 3. Failure marker always reports failure/rollback cleanly
            var failRec = new UpdateFailureRecord
            {
                PreviousVersion = "3.2",
                TargetVersion = "4.2",
                ErrorDetail = "Installer exit 5",
                RolledBack = true,
                TimestampUtc = DateTime.UtcNow
            };
            File.WriteAllText(updater.UpdateFailureMarkerPath, JsonSerializer.Serialize(failRec));
            var failVer = updater.VerifyAndFinalizePostUpdate(runningVersionOverride: "3.2");
            Assert.True(failVer.HasPostUpdateEvent);
            Assert.False(failVer.IsSuccess);
            Assert.True(failVer.RolledBack);
            Assert.False(File.Exists(updater.UpdateFailureMarkerPath));
        }
        finally
        {
            try { Directory.Delete(root, true); } catch { }
        }
    }

    [Fact]
    public void IsUpdateInProgress_CleansStalePidLockAndDetectsLivePidLock()
    {
        var root = Path.Combine(Path.GetTempPath(), $"dsc_lock_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "portable.flag"), "portable");

        try
        {
            var paths = new AppPaths(root);
            var lockFile = Path.Combine(paths.UpdatesDirectory, "update_in_progress.lock");

            // Stale PID -> returns false and deletes stale file
            File.WriteAllText(lockFile, "999999");
            Assert.False(AppUpdateService.IsUpdateInProgress(paths));
            Assert.False(File.Exists(lockFile));

            // Live PID (current process) -> returns true
            File.WriteAllText(lockFile, Environment.ProcessId.ToString());
            Assert.True(AppUpdateService.IsUpdateInProgress(paths));
            File.Delete(lockFile);
        }
        finally
        {
            try { Directory.Delete(root, true); } catch { }
        }
    }

    [Fact]
    public async Task CheckForUpdateAsync_ClassifiesGitHubUnavailableVsNoInternetAndRateLimit()
    {
        var root = Path.Combine(Path.GetTempPath(), $"dsc_errclass_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "portable.flag"), "portable");

        try
        {
            var paths = new AppPaths(root);
            var logger = new LoggerService(paths);

            // 1. Rate-limited (403)
            using (var http403 = new HttpClient(new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden))))
            using (var updater = new AppUpdateService(paths, logger, http403, _ => Task.FromResult(true)))
            {
                var res = await updater.CheckForUpdateAsync();
                Assert.False(res.Success);
                Assert.Equal(UpdateErrorKind.GitHubRateLimited, res.ErrorKind);
                Assert.Equal("Update_Err_GitHubRateLimit", res.ErrorKey);
            }

            // 2. Network error while internet IS reachable -> GitHubUnavailable (never falsely says NoInternet)
            using (var httpNetErr = new HttpClient(new StubHttpHandler(_ => throw new HttpRequestException("Connection refused"))))
            using (var updater = new AppUpdateService(paths, logger, httpNetErr, _ => Task.FromResult(true)))
            {
                var res = await updater.CheckForUpdateAsync();
                Assert.False(res.Success);
                Assert.Equal(UpdateErrorKind.GitHubUnavailable, res.ErrorKind);
                Assert.Equal("Update_Err_ServerUnavailable", res.ErrorKey);
            }

            // 3. Network error while internet is NOT reachable -> NoInternet
            using (var httpOffline = new HttpClient(new StubHttpHandler(_ => throw new HttpRequestException("No network"))))
            using (var updater = new AppUpdateService(paths, logger, httpOffline, _ => Task.FromResult(false)))
            {
                var res = await updater.CheckForUpdateAsync();
                Assert.False(res.Success);
                Assert.Equal(UpdateErrorKind.NoInternet, res.ErrorKind);
                Assert.Equal("Update_Err_NoNetwork", res.ErrorKey);
            }

            // 4. TLS error -> TlsError
            using (var httpTls = new HttpClient(new StubHttpHandler(_ => throw new HttpRequestException("SSL", new AuthenticationException("TLS handshake failed")))))
            using (var updater = new AppUpdateService(paths, logger, httpTls, _ => Task.FromResult(true)))
            {
                var res = await updater.CheckForUpdateAsync();
                Assert.False(res.Success);
                Assert.Equal(UpdateErrorKind.TlsError, res.ErrorKind);
                Assert.Equal("Update_Err_Tls", res.ErrorKey);
            }
        }
        finally
        {
            try { Directory.Delete(root, true); } catch { }
        }
    }

    [Fact]
    public async Task DownloadAndVerifyPackageAsync_EnforcesSha256AndArchiveIntegrity()
    {
        var root = Path.Combine(Path.GetTempPath(), $"dsc_dl_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "portable.flag"), "portable");

        try
        {
            var paths = new AppPaths(root);
            var logger = new LoggerService(paths);

            // Build a valid in-memory ZIP package
            byte[] zipBytes;
            using (var ms = new MemoryStream())
            {
                using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
                {
                    var entry = archive.CreateEntry("DareSoftwareCenter.exe");
                    using var es = entry.Open();
                    es.Write(Encoding.ASCII.GetBytes("MZ" + new string('0', 80)));
                }
                zipBytes = ms.ToArray();
            }
            var goodSha = Convert.ToHexString(SHA256.HashData(zipBytes));

            using var http = new HttpClient(new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(zipBytes)
            }));
            using var updater = new AppUpdateService(paths, logger, http);

            // 1. Missing SHA-256 -> refused
            var noShaRelease = new AppUpdateReleaseInfo
            {
                Version = "4.3",
                PackageFileName = "Dare.Software.Center.4.3.Portable.zip",
                PackageDownloadUrl = "https://github.com/daretadija-code/Dare-Software-Center/releases/download/v4.3/Dare.Software.Center.4.3.Portable.zip",
                ExpectedSha256 = "",
                IsPortablePackage = true,
                DeliveryMode = UpdateDeliveryMode.PortableZip
            };
            var resMissing = await updater.DownloadAndVerifyPackageAsync(noShaRelease);
            Assert.False(resMissing.Success);
            Assert.Equal("Update_Err_ChecksumMissing", resMissing.ErrorKey);

            // 2. Wrong SHA-256 -> rejected and deleted
            var badShaRelease = new AppUpdateReleaseInfo
            {
                Version = "4.3",
                PackageFileName = "Dare.Software.Center.4.3.Portable.zip",
                PackageDownloadUrl = "https://github.com/daretadija-code/Dare-Software-Center/releases/download/v4.3/Dare.Software.Center.4.3.Portable.zip",
                ExpectedSha256 = new string('F', 64),
                IsPortablePackage = true,
                DeliveryMode = UpdateDeliveryMode.PortableZip
            };
            var resMismatch = await updater.DownloadAndVerifyPackageAsync(badShaRelease);
            Assert.False(resMismatch.Success);
            Assert.Equal("Update_Err_ChecksumMismatch", resMismatch.ErrorKey);

            // 3. Valid SHA-256 + valid ZIP -> succeeds inside UpdatesDirectory
            var goodRelease = new AppUpdateReleaseInfo
            {
                Version = "4.3",
                PackageFileName = "Dare.Software.Center.4.3.Portable.zip",
                PackageDownloadUrl = "https://github.com/daretadija-code/Dare-Software-Center/releases/download/v4.3/Dare.Software.Center.4.3.Portable.zip",
                ExpectedSha256 = goodSha,
                PackageSizeBytes = zipBytes.Length,
                IsPortablePackage = true,
                DeliveryMode = UpdateDeliveryMode.PortableZip
            };
            var resOk = await updater.DownloadAndVerifyPackageAsync(goodRelease);
            Assert.True(resOk.Success);
            Assert.True(resOk.ChecksumVerified);
            Assert.Equal(goodSha, resOk.ComputedSha256);
            Assert.True(File.Exists(resOk.DownloadedFilePath));
            Assert.StartsWith(paths.UpdatesDirectory, resOk.DownloadedFilePath, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            try { Directory.Delete(root, true); } catch { }
        }
    }

    [Fact]
    public void SupervisorScripts_IncludeMutexLockBackupRollbackAndUpdatedArgs()
    {
        var installerScript = AppUpdateService.BuildSilentInstallerUpdateScript(
            1234, @"C:\U\Setup.exe", "/VERYSILENT /AUTOUPDATE=1", @"C:\App", "DareSoftwareCenter.exe",
            @"C:\U\AppBackup", @"C:\U\UserBackup", @"C:\Data\settings.json", @"C:\Data\catalog.db",
            @"C:\U\update_in_progress.lock", @"C:\U\update_failed.json", @"C:\Logs\sup.log",
            "3.2", "4.2", requiresElevation: true);

        Assert.Contains(AppUpdateService.ActiveUpdateMutexName, installerScript);
        Assert.Contains("-Verb RunAs", installerScript);
        Assert.Contains("--updated-from", installerScript);
        Assert.Contains("--updated-to", installerScript);
        Assert.Contains("update_completed.json", installerScript);
        Assert.Contains("update_failed.json", installerScript);

        var archiveScript = AppUpdateService.BuildArchiveUpdatePowerShellScript(
            1234, @"C:\App", @"C:\U\Stage", @"C:\U\StageRoot", @"C:\U\Backup", @"C:\U\UserBackup",
            @"C:\App\UserData\settings.json", @"C:\App\UserData\catalog.db", "DareSoftwareCenter.exe",
            @"C:\U\update_in_progress.lock", @"C:\U\update_failed.json", @"C:\Logs\port.log",
            "3.2", "4.2", isOverlayPatch: false);

        Assert.Contains(AppUpdateService.ActiveUpdateMutexName, archiveScript);
        Assert.Contains("UserData", archiveScript);
        Assert.Contains("portable.flag", archiveScript);
        Assert.Contains("--updated-from", archiveScript);
        Assert.Contains("--updated-to", archiveScript);
    }

    [Fact]
    public void GitHubDownloadStats_CountsOnlyRealPackagesAndExcludesAuxiliaryFiles()
    {
        var json = """
        [
          {
            "tag_name": "v4.2",
            "draft": false,
            "prerelease": false,
            "published_at": "2026-12-31T09:00:00Z",
            "assets": [
              { "name": "Dare.Software.Center.4.2.Setup.exe", "download_count": 42, "size": 52000000 },
              { "name": "Dare.Software.Center.4.2.Portable.zip", "download_count": 18, "size": 74000000 },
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

        Assert.Single(snap.Releases);
        Assert.Equal(60, snap.TotalDownloads);
        Assert.Equal(42, snap.SetupExeDownloads);
        Assert.Equal(18, snap.PortableZipDownloads);
        Assert.Equal("4.2", snap.LatestVersion);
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

    private sealed class StubHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(responder(request));
    }
}
