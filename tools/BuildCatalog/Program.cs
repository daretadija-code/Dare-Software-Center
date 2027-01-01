using System.IO;
using DareSoftwareCenter.Services;
using Microsoft.Data.Sqlite;

var projectRoot = args.Length > 0
    ? args[0]
    : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

var outputDb = Path.Combine(projectRoot, "src", "DareSoftwareCenter", "Data", "catalog.db");
if (args.Contains("--curated-only", StringComparer.OrdinalIgnoreCase))
{
    Console.WriteLine($"Applying curated 4.3 additions (Audacity 3.7.9/4.0, Microsoft Office 2021/2024) to {outputDb}...");
    WinGetIndexImporter.EnsureCuratedAdditionsInDatabase(outputDb);
    Console.WriteLine("Curated additions applied successfully.");
    return;
}

var localIndexDb = Path.Combine(Path.GetTempPath(), "dsc_winget_check", "extracted2", "Public", "index.db");

var importer = new WinGetIndexImporter();
int count;

if (File.Exists(localIndexDb))
{
    Console.WriteLine($"Building catalog from local official WinGet index: {localIndexDb}");
    count = importer.BuildCatalogFromWinGetIndex(localIndexDb, outputDb);
}
else
{
    Console.WriteLine("Downloading official Microsoft WinGet source2.msix...");
    var res = await importer.DownloadAndBuildCatalogAsync(outputDb, msg => Console.WriteLine(msg));
    count = res.PackageCount;
}

Console.WriteLine($"SUCCESS: Built {outputDb} ({new FileInfo(outputDb).Length:N0} bytes) with {count:N0} packages.");

using var conn = new SqliteConnection($"Data Source={outputDb};Mode=ReadOnly");
conn.Open();
using var cmd = conn.CreateCommand();
cmd.CommandText = "SELECT category_id, COUNT(*) FROM packages GROUP BY category_id ORDER BY COUNT(*) DESC;";
using var r = cmd.ExecuteReader();
Console.WriteLine("=== CATEGORY BREAKDOWN ===");
while (r.Read())
{
    Console.WriteLine($"  {r.GetString(0),-16}: {r.GetInt32(1):N0}");
}

using var featCmd = conn.CreateCommand();
featCmd.CommandText = "SELECT COUNT(*) FROM packages WHERE featured_rank > 0;";
Console.WriteLine($"Featured curated apps verified in DB: {featCmd.ExecuteScalar()}");

using var pcCmd = conn.CreateCommand();
pcCmd.CommandText = "SELECT COUNT(*) FROM product_codes;";
Console.WriteLine($"ProductCode mappings stored: {pcCmd.ExecuteScalar()}");
