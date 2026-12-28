using System.IO;
using System.Text.Json;
using DareSoftwareCenter.Localization;
using DareSoftwareCenter.Services;
using Xunit;

namespace DareSoftwareCenter.Tests;

public sealed class LocalizationAndClassifierTests
{
    [Fact]
    public void LocalizationFiles_SerbianAndEnglishHaveMatchingKeys()
    {
        var locDir = LocalizationService.GetLocalizationDirectory();
        var srPath = Path.Combine(locDir, "Strings.sr-Latn.json");
        var enPath = Path.Combine(locDir, "Strings.en.json");

        Assert.True(File.Exists(srPath));
        Assert.True(File.Exists(enPath));

        var sr = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(srPath))!;
        var en = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(enPath))!;

        var missingInEn = sr.Keys.Except(en.Keys).ToList();
        var missingInSr = en.Keys.Except(sr.Keys).ToList();

        Assert.Empty(missingInEn);
        Assert.Empty(missingInSr);
        Assert.True(sr.Count >= 100);
    }

    [Fact]
    public void LocalizationService_SwitchesBetweenSerbianAndEnglish()
    {
        var loc = LocalizationService.Instance;
        Assert.True(loc.LoadLanguage("sr-Latn"));
        Assert.Equal("Početna", loc["Nav.HomeShort"]);

        Assert.True(loc.LoadLanguage("en"));
        Assert.Equal("Home", loc["Nav.HomeShort"]);

        // Restore Serbian default
        Assert.True(loc.LoadLanguage("sr-Latn"));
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
