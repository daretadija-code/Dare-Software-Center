using System.IO;
using System.IO.Compression;
using System.Net.Http;
using Microsoft.Data.Sqlite;

namespace DareSoftwareCenter.Services;

public sealed class WinGetIndexImporter
{
    public const string OfficialSource2Url = "https://cdn.winget.microsoft.com/cache/source2.msix";

    public async Task<(int PackageCount, string OutputPath)> DownloadAndBuildCatalogAsync(
        string outputCatalogDbPath,
        Action<string>? progressCallback = null,
        CancellationToken ct = default)
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"dsc_catalog_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var msixPath = Path.Combine(tempDir, "source2.msix");
            progressCallback?.Invoke("Preuzimanje zvaničnog Microsoft WinGet indeksa (source2.msix)...");

            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd($"DareSoftwareCenter/{AppUpdateService.AppVersion}");

            using (var resp = await http.GetAsync(OfficialSource2Url, HttpCompletionOption.ResponseHeadersRead, ct))
            {
                resp.EnsureSuccessStatusCode();
                await using var input = await resp.Content.ReadAsStreamAsync(ct);
                await using var output = File.Create(msixPath);
                await input.CopyToAsync(output, ct);
            }

            progressCallback?.Invoke("Raspakivanje zvaničnog WinGet indeksa...");
            var indexDbPath = ExtractIndexDb(msixPath, tempDir);

            progressCallback?.Invoke("Obrada i kategorizacija paketa...");
            var count = BuildCatalogFromWinGetIndex(indexDbPath, outputCatalogDbPath);
            progressCallback?.Invoke($"Katalog uspešno ažuriran: {count:N0} stvarnih programa.");
            return (count, outputCatalogDbPath);
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    public string ExtractIndexDb(string msixPath, string extractDir)
    {
        using var archive = ZipFile.OpenRead(msixPath);
        var entry = archive.Entries.FirstOrDefault(e =>
            e.FullName.EndsWith("index.db", StringComparison.OrdinalIgnoreCase));
        if (entry == null)
            throw new InvalidOperationException("index.db nije pronađen u source2.msix paketu.");

        var destPath = Path.Combine(extractDir, "winget_index.db");
        entry.ExtractToFile(destPath, true);
        return destPath;
    }

    public int BuildCatalogFromWinGetIndex(string sourceIndexDbPath, string targetCatalogDbPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(targetCatalogDbPath))!);
        var stagingPath = targetCatalogDbPath + ".tmp";
        if (File.Exists(stagingPath)) File.Delete(stagingPath);

        // Read all metadata from official WinGet source2 index.db
        var publishersByPkg = new Dictionary<long, string>();
        var tagsByPkg = new Dictionary<long, List<string>>();
        var cmdsByPkg = new Dictionary<long, List<string>>();
        var productCodesByPkg = new Dictionary<long, List<string>>();
        var packages = new List<(long RowId, string Id, string Name, string Moniker, string LatestVersion)>();

        using (var src = new SqliteConnection($"Data Source={sourceIndexDbPath};Mode=ReadOnly"))
        {
            src.Open();

            using (var cmd = src.CreateCommand())
            {
                cmd.CommandText = "SELECT rowid, id, name, IFNULL(moniker, ''), IFNULL(latest_version, '') FROM packages;";
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    var id = r.GetString(1).Trim();
                    var name = r.GetString(2).Trim();
                    if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name))
                        continue;
                    packages.Add((r.GetInt64(0), id, name, r.GetString(3).Trim(), r.GetString(4).Trim()));
                }
            }

            using (var cmd = src.CreateCommand())
            {
                cmd.CommandText = "SELECT package, norm_publisher FROM norm_publishers2;";
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    var pkg = r.GetInt64(0);
                    if (!publishersByPkg.ContainsKey(pkg))
                        publishersByPkg[pkg] = r.GetString(1);
                }
            }

            using (var cmd = src.CreateCommand())
            {
                cmd.CommandText = @"
                    SELECT m.package, t.tag
                    FROM tags2_map m
                    INNER JOIN tags2 t ON t.rowid = m.tag;";
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    var pkg = r.GetInt64(0);
                    if (!tagsByPkg.TryGetValue(pkg, out var list))
                    {
                        list = new List<string>(4);
                        tagsByPkg[pkg] = list;
                    }
                    list.Add(r.GetString(1));
                }
            }

            using (var cmd = src.CreateCommand())
            {
                cmd.CommandText = @"
                    SELECT m.package, c.command
                    FROM commands2_map m
                    INNER JOIN commands2 c ON c.rowid = m.command;";
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    var pkg = r.GetInt64(0);
                    if (!cmdsByPkg.TryGetValue(pkg, out var list))
                    {
                        list = new List<string>(2);
                        cmdsByPkg[pkg] = list;
                    }
                    list.Add(r.GetString(1));
                }
            }

            using (var cmd = src.CreateCommand())
            {
                cmd.CommandText = "SELECT package, productcode FROM productcodes2;";
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    var pkg = r.GetInt64(0);
                    if (!productCodesByPkg.TryGetValue(pkg, out var list))
                    {
                        list = new List<string>(2);
                        productCodesByPkg[pkg] = list;
                    }
                    list.Add(r.GetString(1));
                }
            }
        }

        // Write clean, fast, indexed Dare Software Center catalog.db
        using (var dst = new SqliteConnection($"Data Source={stagingPath}"))
        {
            dst.Open();
            using (var pragma = dst.CreateCommand())
            {
                pragma.CommandText = "PRAGMA journal_mode=OFF; PRAGMA synchronous=OFF; PRAGMA page_size=4096;";
                pragma.ExecuteNonQuery();
            }

            using (var ddl = dst.CreateCommand())
            {
                ddl.CommandText = @"
                    CREATE TABLE metadata (
                        key TEXT PRIMARY KEY,
                        value TEXT NOT NULL
                    );
                    CREATE TABLE packages (
                        id TEXT PRIMARY KEY,
                        name TEXT NOT NULL,
                        publisher TEXT NOT NULL,
                        latest_version TEXT NOT NULL,
                        moniker TEXT NOT NULL,
                        tags TEXT NOT NULL,
                        commands TEXT NOT NULL,
                        category_id TEXT NOT NULL,
                        summary TEXT NOT NULL,
                        featured_rank INTEGER NOT NULL DEFAULT 0,
                        search_blob TEXT NOT NULL
                    );
                    CREATE TABLE product_codes (
                        product_code TEXT NOT NULL,
                        package_id TEXT NOT NULL,
                        PRIMARY KEY (product_code, package_id)
                    );
                ";
                ddl.ExecuteNonQuery();
            }

            using var tx = dst.BeginTransaction();
            using var insertPkg = dst.CreateCommand();
            insertPkg.Transaction = tx;
            insertPkg.CommandText = @"
                INSERT OR REPLACE INTO packages
                (id, name, publisher, latest_version, moniker, tags, commands, category_id, summary, featured_rank, search_blob)
                VALUES ($id, $name, $pub, $ver, $moniker, $tags, $cmds, $cat, $sum, $rank, $blob);";

            var pId = insertPkg.Parameters.Add("$id", SqliteType.Text);
            var pName = insertPkg.Parameters.Add("$name", SqliteType.Text);
            var pPub = insertPkg.Parameters.Add("$pub", SqliteType.Text);
            var pVer = insertPkg.Parameters.Add("$ver", SqliteType.Text);
            var pMon = insertPkg.Parameters.Add("$moniker", SqliteType.Text);
            var pTags = insertPkg.Parameters.Add("$tags", SqliteType.Text);
            var pCmds = insertPkg.Parameters.Add("$cmds", SqliteType.Text);
            var pCat = insertPkg.Parameters.Add("$cat", SqliteType.Text);
            var pSum = insertPkg.Parameters.Add("$sum", SqliteType.Text);
            var pRank = insertPkg.Parameters.Add("$rank", SqliteType.Integer);
            var pBlob = insertPkg.Parameters.Add("$blob", SqliteType.Text);

            using var insertPc = dst.CreateCommand();
            insertPc.Transaction = tx;
            insertPc.CommandText = "INSERT OR IGNORE INTO product_codes (product_code, package_id) VALUES ($pc, $id);";
            var pPc = insertPc.Parameters.Add("$pc", SqliteType.Text);
            var pPcId = insertPc.Parameters.Add("$id", SqliteType.Text);

            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int count = 0;

            foreach (var pkg in packages)
            {
                if (!seenIds.Add(pkg.Id))
                    continue;

                publishersByPkg.TryGetValue(pkg.RowId, out var normPub);
                var publisher = CategoryClassifier.DeriveCleanPublisher(pkg.Id, normPub ?? string.Empty);
                var tags = tagsByPkg.TryGetValue(pkg.RowId, out var tList)
                    ? string.Join(", ", tList.Distinct(StringComparer.OrdinalIgnoreCase).Take(12))
                    : string.Empty;
                var cmds = cmdsByPkg.TryGetValue(pkg.RowId, out var cList)
                    ? string.Join(", ", cList.Distinct(StringComparer.OrdinalIgnoreCase).Take(6))
                    : string.Empty;

                var (catId, rank, summary) = CategoryClassifier.Classify(pkg.Id, pkg.Name, publisher, tags, cmds, pkg.Moniker);
                var searchBlob = $"{pkg.Name} {pkg.Id} {publisher} {pkg.Moniker} {tags} {cmds}".ToLowerInvariant();

                pId.Value = pkg.Id;
                pName.Value = pkg.Name;
                pPub.Value = publisher;
                pVer.Value = pkg.LatestVersion;
                pMon.Value = pkg.Moniker;
                pTags.Value = tags;
                pCmds.Value = cmds;
                pCat.Value = catId;
                pSum.Value = summary;
                pRank.Value = rank;
                pBlob.Value = searchBlob;
                insertPkg.ExecuteNonQuery();

                if (productCodesByPkg.TryGetValue(pkg.RowId, out var pcList))
                {
                    foreach (var pc in pcList.Distinct(StringComparer.OrdinalIgnoreCase))
                    {
                        if (string.IsNullOrWhiteSpace(pc)) continue;
                        pPc.Value = pc.Trim().ToLowerInvariant();
                        pPcId.Value = pkg.Id;
                        insertPc.ExecuteNonQuery();
                    }
                }

                count++;
            }

            using (var meta = dst.CreateCommand())
            {
                meta.Transaction = tx;
                meta.CommandText = @"
                    INSERT INTO metadata(key, value) VALUES ('source', 'Microsoft Official WinGet Repository (source2.msix)');
                    INSERT INTO metadata(key, value) VALUES ('built_utc', $utc);
                    INSERT INTO metadata(key, value) VALUES ('package_count', $cnt);
                    INSERT INTO metadata(key, value) VALUES ('schema_version', '1');
                ";
                meta.Parameters.AddWithValue("$utc", DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm 'UTC'"));
                meta.Parameters.AddWithValue("$cnt", count.ToString());
                meta.ExecuteNonQuery();
            }

            tx.Commit();

            using (var idx = dst.CreateCommand())
            {
                idx.CommandText = @"
                    CREATE INDEX idx_packages_category ON packages(category_id, featured_rank DESC, name COLLATE NOCASE);
                    CREATE INDEX idx_packages_featured ON packages(featured_rank DESC, name COLLATE NOCASE);
                    CREATE INDEX idx_packages_name ON packages(name COLLATE NOCASE);
                    CREATE INDEX idx_packages_publisher ON packages(publisher COLLATE NOCASE);
                    CREATE INDEX idx_product_codes_pc ON product_codes(product_code);
                    VACUUM;
                ";
                idx.ExecuteNonQuery();
            }

            SqliteConnection.ClearPool(dst);
        }

        if (File.Exists(targetCatalogDbPath))
            File.Delete(targetCatalogDbPath);
        File.Move(stagingPath, targetCatalogDbPath);

        EnsureCuratedAdditionsInDatabase(targetCatalogDbPath);
        return packages.Count;
    }

    /// <summary>
    /// Ensures curated official catalog additions (Audacity 3.7.9 alongside Audacity 4.0.x,
    /// and official Microsoft Office 2021 / 2024 packages via legal Microsoft ODT) exist in catalog.db
    /// without removing any existing WinGet packages.
    /// </summary>
    public static void EnsureCuratedAdditionsInDatabase(string catalogDbPath)
    {
        if (!File.Exists(catalogDbPath)) return;

        using var conn = new SqliteConnection($"Data Source={catalogDbPath}");
        conn.Open();

        using var tx = conn.BeginTransaction();

        // Ensure Audacity.Audacity latest version reflects 4.0.2 if catalog still had 3.x
        using (var checkAud = conn.CreateCommand())
        {
            checkAud.Transaction = tx;
            checkAud.CommandText = "SELECT latest_version FROM packages WHERE id = 'Audacity.Audacity' LIMIT 1;";
            var curVer = checkAud.ExecuteScalar()?.ToString() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(curVer) || VersionComparer.IsNewer(curVer, "4.0.2"))
            {
                using var updAud = conn.CreateCommand();
                updAud.Transaction = tx;
                updAud.CommandText = @"
                    INSERT OR REPLACE INTO packages
                    (id, name, publisher, latest_version, moniker, tags, commands, category_id, summary, featured_rank, search_blob)
                    VALUES (
                        'Audacity.Audacity',
                        'Audacity',
                        'Audacity',
                        '4.0.2',
                        'audacity',
                        'audio, editor, recording, sound, podcast, music, audacity 4.0',
                        'audacity',
                        'multimedia',
                        'Besplatan program otvorenog koda za snimanje i obradu zvuka (najnovija verzija 4.x — korisnička prijava Gradimira za probleme pristupačnosti sa NVDA/JAWS; preporuka za čitače ekrana je verzija 3.7.9).',
                        930,
                        'audacity audacity.audacity 4.0 4.0.2 audio editor recording sound podcast music'
                    );";
                updAud.ExecuteNonQuery();
            }
        }

        var curatedRows = new (string Id, string Name, string Publisher, string Version, string Moniker, string Tags, string Commands, string CategoryId, string Summary, int Rank, string SearchBlob)[]
        {
            (
                "Audacity.Audacity.3.7.9",
                "Audacity 3.7.9 (Prethodna verzija — preporučena za NVDA/JAWS)",
                "Audacity",
                "3.7.9",
                "audacity-3.7.9",
                "audio, editor, recording, accessibility, nvda, jaws, audacity 3.7.9",
                "audacity",
                "multimedia",
                "Prethodna stabilna verzija programa Audacity (3.7.9) iz zvaničnog GitHub izdanja. Preporučena na osnovu korisničke prijave (Gradimir) za korisnike čitača ekrana NVDA i JAWS.",
                935,
                "audacity 3.7.9 audacity.audacity.3.7.9 prethodna verzija previous version accessible nvda jaws audio editor recording"
            ),
            (
                "Microsoft.Office.2021",
                "Microsoft Office 2021",
                "Microsoft Corporation",
                "2021 (16.0)",
                "office-2021",
                "office, word, excel, powerpoint, outlook, microsoft office 2021, productivity",
                "office",
                "office",
                "Zvanični Microsoft Office 2021 paket (Word, Excel, PowerPoint, Outlook) instaliran putem zvaničnog Microsoft Office Deployment Tool (ODT) i Microsoft CDN servera. Zahteva važeću Microsoft licencu (bez aktivatora).",
                965,
                "microsoft office 2021 microsoft.office.2021 word excel powerpoint outlook office2021 odt productivity"
            ),
            (
                "Microsoft.Office.2021.HomeStudent",
                "Microsoft Office 2021 Home & Student",
                "Microsoft Corporation",
                "2021 (16.0)",
                "office-2021-home-student",
                "office, word, excel, powerpoint, microsoft office 2021, home student",
                "office",
                "office",
                "Zvanični Microsoft Office 2021 Home & Student paket (Word, Excel, PowerPoint, OneNote) putem zvaničnog Microsoft ODT instalera. Zahteva važeću Microsoft licencu (bez aktivatora).",
                955,
                "microsoft office 2021 home student microsoft.office.2021.homestudent word excel powerpoint office2021"
            ),
            (
                "Microsoft.Office.2021.ProPlus",
                "Microsoft Office 2021 Professional Plus",
                "Microsoft Corporation",
                "2021 (16.0)",
                "office-2021-proplus",
                "office, word, excel, powerpoint, outlook, access, publisher, microsoft office 2021",
                "office",
                "office",
                "Zvanični Microsoft Office 2021 Professional Plus paket (Word, Excel, PowerPoint, Outlook, Access, Publisher) putem zvaničnog Microsoft ODT instalera. Zahteva važeću Microsoft licencu (bez aktivatora).",
                950,
                "microsoft office 2021 professional plus proplus microsoft.office.2021.proplus word excel powerpoint outlook access"
            ),
            (
                "Microsoft.Office.2024",
                "Microsoft Office 2024",
                "Microsoft Corporation",
                "2024 (16.0)",
                "office-2024",
                "office, word, excel, powerpoint, outlook, microsoft office 2024, productivity",
                "office",
                "office",
                "Zvanični Microsoft Office 2024 paket instaliran putem zvaničnog Microsoft Office Deployment Tool (ODT) i Microsoft CDN servera. Zahteva važeću Microsoft licencu (bez aktivatora).",
                945,
                "microsoft office 2024 microsoft.office.2024 word excel powerpoint outlook office2024 odt"
            )
        };

        using var insert = conn.CreateCommand();
        insert.Transaction = tx;
        insert.CommandText = @"
            INSERT OR REPLACE INTO packages
            (id, name, publisher, latest_version, moniker, tags, commands, category_id, summary, featured_rank, search_blob)
            VALUES ($id, $name, $pub, $ver, $mon, $tags, $cmds, $cat, $sum, $rank, $blob);";

        var pId = insert.Parameters.Add("$id", SqliteType.Text);
        var pName = insert.Parameters.Add("$name", SqliteType.Text);
        var pPub = insert.Parameters.Add("$pub", SqliteType.Text);
        var pVer = insert.Parameters.Add("$ver", SqliteType.Text);
        var pMon = insert.Parameters.Add("$mon", SqliteType.Text);
        var pTags = insert.Parameters.Add("$tags", SqliteType.Text);
        var pCmds = insert.Parameters.Add("$cmds", SqliteType.Text);
        var pCat = insert.Parameters.Add("$cat", SqliteType.Text);
        var pSum = insert.Parameters.Add("$sum", SqliteType.Text);
        var pRank = insert.Parameters.Add("$rank", SqliteType.Integer);
        var pBlob = insert.Parameters.Add("$blob", SqliteType.Text);

        foreach (var row in curatedRows)
        {
            pId.Value = row.Id;
            pName.Value = row.Name;
            pPub.Value = row.Publisher;
            pVer.Value = row.Version;
            pMon.Value = row.Moniker;
            pTags.Value = row.Tags;
            pCmds.Value = row.Commands;
            pCat.Value = row.CategoryId;
            pSum.Value = row.Summary;
            pRank.Value = row.Rank;
            pBlob.Value = row.SearchBlob;
            insert.ExecuteNonQuery();
        }

        // Update package_count metadata accurately
        using (var cntCmd = conn.CreateCommand())
        {
            cntCmd.Transaction = tx;
            cntCmd.CommandText = "UPDATE metadata SET value = (SELECT CAST(COUNT(*) AS TEXT) FROM packages) WHERE key = 'package_count';";
            cntCmd.ExecuteNonQuery();
        }

        tx.Commit();
        SqliteConnection.ClearPool(conn);
    }
}
