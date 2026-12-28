using System.IO;
using DareSoftwareCenter.Services;
using Xunit;

namespace DareSoftwareCenter.Tests;

public sealed class CatalogTests
{
    private static CatalogDatabaseService CreateCatalogService()
    {
        var baseDir = AppContext.BaseDirectory;
        var paths = new AppPaths(baseDir);
        var logger = new LoggerService(paths);
        return new CatalogDatabaseService(paths, logger);
    }

    [Fact]
    public void CatalogDatabase_Exists_AndHasAtLeast5000RealPackages()
    {
        var db = CreateCatalogService();
        Assert.True(db.HasDatabase, $"Expected catalog.db at {db.ActiveDatabasePath}");
        db.ReloadMetadata();
        Assert.True(db.TotalCatalogCount >= 5000, $"Expected >= 5000 packages, got {db.TotalCatalogCount}");
    }

    [Fact]
    public void Categories_AllContainRealPrograms_NoneEmpty()
    {
        var db = CreateCatalogService();
        var cats = db.GetCategories();
        Assert.True(cats.Count >= 11);

        foreach (var cat in cats)
        {
            Assert.False(string.IsNullOrWhiteSpace(cat.DisplayName));
            Assert.True(cat.Count > 100, $"Category '{cat.Id}' has too few items: {cat.Count}");
        }
    }

    [Theory]
    [InlineData("NVAccess.NVDA", "accessibility")]
    [InlineData("Mozilla.Firefox", "internet")]
    [InlineData("VideoLAN.VLC", "multimedia")]
    [InlineData("7zip.7zip", "system")]
    [InlineData("TheDocumentFoundation.LibreOffice", "office")]
    public void Catalog_ContainsKeyRealApplicationsInExpectedCategories(string id, string expectedCategory)
    {
        var db = CreateCatalogService();
        var pkg = db.GetPackageById(id);
        Assert.NotNull(pkg);
        Assert.Equal(expectedCategory, pkg!.CategoryId);
        Assert.False(string.IsNullOrWhiteSpace(pkg.Name));
        Assert.False(string.IsNullOrWhiteSpace(pkg.LatestVersion));
    }

    [Fact]
    public void CatalogSearch_FindsFirefoxAndNvdaAccurately()
    {
        var db = CreateCatalogService();

        var ff = db.QueryPackages("firefox", "all", "relevance", 50, 0);
        Assert.True(ff.TotalMatches > 0);
        Assert.Contains(ff.Items, p => p.Id.Equals("Mozilla.Firefox", StringComparison.OrdinalIgnoreCase));

        var nvda = db.QueryPackages("nvda", "accessibility", "relevance", 50, 0);
        Assert.True(nvda.TotalMatches > 0);
        Assert.Contains(nvda.Items, p => p.Id.Equals("NVAccess.NVDA", StringComparison.OrdinalIgnoreCase));
    }
}
