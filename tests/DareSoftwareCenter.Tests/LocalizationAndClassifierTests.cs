using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using DareSoftwareCenter.Localization;
using DareSoftwareCenter.Models;
using DareSoftwareCenter.Services;
using Xunit;

namespace DareSoftwareCenter.Tests;

[Collection("Localization")]
public sealed class LocalizationAndClassifierTests
{
    private static readonly string[] Expected27LanguageCodes =
    [
        "en", "sr-Latn", "sr-Cyrl", "de", "fr", "es", "it", "ru",
        "hr", "bs", "sl", "mk", "sv", "nl", "cs", "hu", "uk",
        "zh-CN", "ar", "ja", "pt", "pl", "tr", "bg", "ro", "el", "sq"
    ];

    [Fact]
    public void LocalizationService_SupportsExact27DareWorldRadioLanguages()
    {
        Assert.Equal(27, LocalizationService.SupportedLanguages.Count);
        var actualCodes = LocalizationService.SupportedLanguages.Select(l => l.Code).ToList();
        Assert.Equal(Expected27LanguageCodes, actualCodes);

        var loc = LocalizationService.Instance;
        loc.DiscoverLanguages();
        Assert.True(loc.AvailableLanguages.Count >= 27);
        foreach (var code in Expected27LanguageCodes)
        {
            Assert.Contains(loc.AvailableLanguages, l => l.Code == code);
        }
    }

    [Fact]
    public void LocalizationFiles_All27LanguagesExistWithMatchingKeysAndPlaceholders()
    {
        var locDir = LocalizationService.GetLocalizationDirectory();
        var enPath = Path.Combine(locDir, "Strings.en.json");
        Assert.True(File.Exists(enPath));

        var en = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(enPath))!;
        Assert.True(en.Count >= 350, $"Expected >= 350 localization keys, got {en.Count}");

        var placeholderRegex = new Regex(@"\{[0-9](?::[^}]+)?\}", RegexOptions.Compiled);

        foreach (var code in Expected27LanguageCodes)
        {
            var path = Path.Combine(locDir, $"Strings.{code}.json");
            Assert.True(File.Exists(path), $"Missing localization file: {path}");

            var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path));
            Assert.NotNull(dict);

            var missing = en.Keys.Except(dict!.Keys).ToList();
            var extra = dict.Keys.Except(en.Keys).ToList();
            Assert.Empty(missing);
            Assert.Empty(extra);

            foreach (var (key, enVal) in en)
            {
                Assert.True(dict.TryGetValue(key, out var val) && !string.IsNullOrWhiteSpace(val),
                    $"Empty or missing value for '{key}' in '{code}'");

                var enPh = placeholderRegex.Matches(enVal).Select(m => m.Value).Distinct().OrderBy(x => x).ToList();
                var trPh = placeholderRegex.Matches(val).Select(m => m.Value).Distinct().OrderBy(x => x).ToList();
                Assert.Equal(enPh, trPh);
            }
        }
    }

    [Fact]
    public void LocalizationService_SwitchesAcrossAll27LanguagesAndHandlesRtl()
    {
        var loc = LocalizationService.Instance;
        try
        {
            foreach (var code in Expected27LanguageCodes)
            {
                Assert.True(loc.LoadLanguage(code), $"Failed to load language '{code}'");
                Assert.Equal(code, loc.CurrentLanguage);
                Assert.False(string.IsNullOrWhiteSpace(loc["Nav.HomeShort"]));
                Assert.False(string.IsNullOrWhiteSpace(loc["A11y.MainWindow"]));

                if (code == "ar")
                {
                    Assert.True(loc.IsRightToLeft);
                    Assert.Equal(FlowDirection.RightToLeft, loc.CurrentFlowDirection);
                }
                else
                {
                    Assert.False(loc.IsRightToLeft);
                    Assert.Equal(FlowDirection.LeftToRight, loc.CurrentFlowDirection);
                }
            }

            Assert.True(loc.LoadLanguage("sr-Cyrl"));
            Assert.Equal("Почетна", loc["Nav.HomeShort"]);
            Assert.Equal("Српски (ћирилица)", loc["Language.DisplayName"]);

            Assert.True(loc.LoadLanguage("en"));
            Assert.Equal("Home", loc["Nav.HomeShort"]);

            Assert.True(loc.LoadLanguage("de"));
            Assert.Equal("Startseite", loc["Nav.HomeShort"]);

            Assert.True(loc.LoadLanguage("ja"));
            Assert.Equal("ホーム", loc["Nav.HomeShort"]);
        }
        finally
        {
            loc.LoadLanguage("en");
        }
    }

    [Fact]
    public void PermanentRule_EnglishIsDefaultOnFirstLaunch_RegardlessOfWindowsCulture()
    {
        Assert.Equal("en", LocalizationService.DefaultLanguageCode);
        Assert.Equal("en", LocalizationService.SupportedLanguages[0].Code);
        Assert.Equal("English", LocalizationService.SupportedLanguages[0].DisplayName);
        Assert.Equal("en", LocalizationService.NormalizeLanguageCode(null));
        Assert.Equal("en", LocalizationService.NormalizeLanguageCode(""));
        Assert.Equal("en", LocalizationService.NormalizeLanguageCode("not-a-real-lang-999"));

        var tempDir = Path.Combine(Path.GetTempPath(), $"dsc_en_default_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        File.WriteAllText(Path.Combine(tempDir, "portable.flag"), "test");

        var originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            // Even on Serbian or German Windows, fresh first launch MUST default to English ("en")
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("sr-Latn-RS");
            var paths = new AppPaths(tempDir);
            var freshSettings = new SettingsService(paths);
            Assert.Equal("en", freshSettings.Current.Language);

            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
            var freshSettingsDe = new SettingsService(paths);
            Assert.Equal("en", freshSettingsDe.Current.Language);
        }
        finally
        {
            CultureInfo.CurrentUICulture = originalUiCulture;
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public void InstallerScript_EnforcesEnglishAsDefaultFromStartToFinish()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        string? issPath = null;
        for (var i = 0; i < 8 && dir is not null; i++)
        {
            var candidate = Path.Combine(dir.FullName, "Installer", "DareSoftwareCenter.iss");
            if (File.Exists(candidate)) { issPath = candidate; break; }
            dir = dir.Parent;
        }
        Assert.NotNull(issPath);
        var iss = File.ReadAllText(issPath!);

        Assert.Contains("#define MyAppVersion \"4.4\"", iss);
        Assert.Contains("ShowLanguageDialog=no", iss);
        Assert.Contains("LanguageDetectionMethod=none", iss);
        Assert.Contains("UsePreviousLanguage=no", iss);
        Assert.Contains("InfoAfterFile=..\\USER_GUIDE.txt", iss);

        var enIdx = iss.IndexOf("Name: \"english\"", StringComparison.OrdinalIgnoreCase);
        var srIdx = iss.IndexOf("Name: \"serbian\"", StringComparison.OrdinalIgnoreCase);
        Assert.True(enIdx > 0, "English language entry missing in DareSoftwareCenter.iss");
        Assert.True(srIdx < 0 || enIdx < srIdx, "English must appear BEFORE Serbian in [Languages] so English is always default.");
    }

    [Theory]
    [InlineData("sr-Cyrl-RS", "sr-Cyrl")]
    [InlineData("sr-Latn-RS", "sr-Latn")]
    [InlineData("sr-Latn-BA", "sr-Latn")]
    [InlineData("zh-Hans-CN", "zh-CN")]
    [InlineData("zh-CN", "zh-CN")]
    [InlineData("ar-SA", "ar")]
    [InlineData("de-AT", "de")]
    [InlineData("pt-BR", "pt")]
    [InlineData("uk-UA", "uk")]
    [InlineData("el-GR", "el")]
    [InlineData("sq-AL", "sq")]
    [InlineData("ja-JP", "ja")]
    [InlineData("ko-KR", "en")]
    public void DetectSystemLanguageCode_MapsRegionalCulturesCorrectly(string cultureName, string expected)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);
        Assert.Equal(expected, LocalizationService.DetectSystemLanguageCode(culture));
    }

    [Fact]
    public void SettingsService_PersistsSelectedLanguageAcrossReloads()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"dsc_lang_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        File.WriteAllText(Path.Combine(tempDir, "portable.flag"), "test");

        try
        {
            var paths = new AppPaths(tempDir);
            var settings = new SettingsService(paths);
            settings.Current.Language = "sr-Cyrl";
            settings.Save();

            var reloaded = new SettingsService(paths);
            Assert.Equal("sr-Cyrl", reloaded.Current.Language);

            reloaded.Current.Language = "ar";
            reloaded.Save();

            var reloadedAr = new SettingsService(paths);
            Assert.Equal("ar", reloadedAr.Current.Language);
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public void AppPackage_DisplaySummary_AdaptsToSelectedLanguageWithoutLeakingSerbian()
    {
        var loc = LocalizationService.Instance;
        var pkg = new AppPackage
        {
            Id = "VideoLAN.VLC",
            Name = "VLC media player",
            Publisher = "VideoLAN",
            CategoryId = "multimedia",
            Tags = "video, audio, media",
            Summary = "Univerzalni besplatni multimedijalni plejer."
        };

        try
        {
            loc.LoadLanguage("sr-Latn");
            Assert.Equal("Univerzalni besplatni multimedijalni plejer.", pkg.DisplaySummary);

            loc.LoadLanguage("en");
            Assert.Contains("Multimedia audio/video application", pkg.DisplaySummary);
            Assert.DoesNotContain("plejer", pkg.DisplaySummary);

            loc.LoadLanguage("de");
            Assert.Contains("Multimedia-Audio-/Videoanwendung", pkg.DisplaySummary);
            Assert.DoesNotContain("plejer", pkg.DisplaySummary);
        }
        finally
        {
            loc.LoadLanguage("sr-Latn");
        }
    }

    [Fact]
    public void CategoryClassifier_ClassifiesKnownAndGenericPackagesAccurately()
    {
        var (cat1, rank1, _) = CategoryClassifier.Classify("NVAccess.NVDA", "NVDA", "NV Access", "screenreader", "", "nvda");
        Assert.Equal("accessibility", cat1);
        Assert.True(rank1 > 0);

        var (cat2, _, _) = CategoryClassifier.Classify("Acme.SuperBrowser", "Super Browser", "Acme", "browser, web", "", "");
        Assert.Equal("internet", cat2);

        var (cat3, _, _) = CategoryClassifier.Classify("Acme.PassVault", "PassVault", "Acme", "password-manager, security", "", "");
        Assert.Equal("security", cat3);
    }
}
