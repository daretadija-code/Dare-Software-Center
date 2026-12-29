using System.IO;
using DareSoftwareCenter.Localization;
using DareSoftwareCenter.Models;
using Microsoft.Data.Sqlite;

namespace DareSoftwareCenter.Services;

public sealed class CatalogQueryResult
{
    public List<AppPackage> Items { get; init; } = new();
    public int TotalMatches { get; init; }
    public int TotalCatalogCount { get; init; }
}

public sealed class CatalogDatabaseService
{
    private readonly AppPaths _paths;
    private readonly LoggerService _logger;
    private int _cachedTotalCount;
    private string _cachedBuiltUtc = string.Empty;

    public CatalogDatabaseService(AppPaths paths, LoggerService logger)
    {
        _paths = paths;
        _logger = logger;
    }

    public string ActiveDatabasePath => _paths.GetActiveCatalogPath();
    public bool HasDatabase => File.Exists(ActiveDatabasePath);
    public int TotalCatalogCount => _cachedTotalCount;
    public string LastBuiltUtc => _cachedBuiltUtc;

    public void ReloadMetadata()
    {
        _cachedTotalCount = 0;
        _cachedBuiltUtc = string.Empty;

        if (!HasDatabase)
            return;

        try
        {
            using var conn = OpenReadOnly();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM packages;";
            _cachedTotalCount = Convert.ToInt32(cmd.ExecuteScalar());

            using var metaCmd = conn.CreateCommand();
            metaCmd.CommandText = "SELECT value FROM metadata WHERE key = 'built_utc' LIMIT 1;";
            var built = metaCmd.ExecuteScalar()?.ToString();
            _cachedBuiltUtc = string.IsNullOrWhiteSpace(built) ? "-" : built;
        }
        catch (Exception ex)
        {
            _logger.Error("Greška pri čitanju metapodataka kataloga.", ex);
        }
    }

    public List<CategoryInfo> GetCategories()
    {
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        int total = 0;

        if (HasDatabase)
        {
            try
            {
                using var conn = OpenReadOnly();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT category_id, COUNT(*) FROM packages GROUP BY category_id;";
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    var cat = r.GetString(0);
                    var cnt = r.GetInt32(1);
                    counts[cat] = cnt;
                    total += cnt;
                }
            }
            catch (Exception ex)
            {
                _logger.Error("Greška pri učitavanju kategorija.", ex);
            }
        }

        _cachedTotalCount = total;
        var loc = LocalizationService.Instance;
        var result = new List<CategoryInfo>();

        foreach (var catId in CategoryClassifier.OrderedCategoryIds)
        {
            var count = catId == "all" ? total : counts.GetValueOrDefault(catId, 0);
            result.Add(new CategoryInfo
            {
                Id = catId,
                LocalizationKey = $"Cat.{catId}",
                DisplayName = loc[$"Cat.{catId}"],
                Description = loc[$"Cat.{catId}.Desc"],
                Count = count
            });
        }

        return result;
    }

    public List<AppPackage> GetFeaturedPackages(int limit = 40)
    {
        var list = new List<AppPackage>();
        if (!HasDatabase) return list;

        try
        {
            using var conn = OpenReadOnly();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT id, name, publisher, latest_version, moniker, tags, commands, category_id, summary, featured_rank
                FROM packages
                WHERE featured_rank > 0
                ORDER BY featured_rank DESC, name COLLATE NOCASE
                LIMIT $limit;";
            cmd.Parameters.AddWithValue("$limit", limit);
            using var r = cmd.ExecuteReader();
            while (r.Read())
                list.Add(MapPackage(r));
        }
        catch (Exception ex)
        {
            _logger.Error("Greška pri učitavanju preporučenih programa.", ex);
        }

        return list;
    }

    public CatalogQueryResult QueryPackages(
        string? searchText,
        string? categoryId,
        string sortMode,
        int limit = 300,
        int offset = 0)
    {
        if (!HasDatabase)
            return new CatalogQueryResult { TotalCatalogCount = 0 };

        if (_cachedTotalCount == 0)
            ReloadMetadata();

        var clauses = new List<string>();
        using var conn = OpenReadOnly();
        using var countCmd = conn.CreateCommand();
        using var dataCmd = conn.CreateCommand();

        if (!string.IsNullOrWhiteSpace(categoryId) && !string.Equals(categoryId, "all", StringComparison.OrdinalIgnoreCase))
        {
            clauses.Add("category_id = $cat");
            countCmd.Parameters.AddWithValue("$cat", categoryId);
            dataCmd.Parameters.AddWithValue("$cat", categoryId);
        }

        var tokens = (searchText ?? string.Empty)
            .Trim()
            .ToLowerInvariant()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        for (int i = 0; i < tokens.Length; i++)
        {
            var param = $"$t{i}";
            clauses.Add($"search_blob LIKE {param}");
            var likeVal = $"%{tokens[i]}%";
            countCmd.Parameters.AddWithValue(param, likeVal);
            dataCmd.Parameters.AddWithValue(param, likeVal);
        }

        var where = clauses.Count > 0 ? "WHERE " + string.Join(" AND ", clauses) : string.Empty;

        string orderBy;
        if (tokens.Length > 0 && sortMode == "relevance")
        {
            var exactTerm = string.Join(' ', tokens);
            dataCmd.Parameters.AddWithValue("$exact", exactTerm);
            dataCmd.Parameters.AddWithValue("$prefix", exactTerm + "%");
            orderBy = @"
                CASE
                    WHEN LOWER(name) = $exact OR LOWER(id) = $exact OR LOWER(moniker) = $exact THEN 0
                    WHEN LOWER(name) LIKE $prefix OR LOWER(moniker) LIKE $prefix THEN 1
                    WHEN featured_rank > 0 THEN 2
                    ELSE 3
                END,
                featured_rank DESC,
                name COLLATE NOCASE";
        }
        else
        {
            orderBy = sortMode switch
            {
                "name_asc" => "name COLLATE NOCASE ASC",
                "name_desc" => "name COLLATE NOCASE DESC",
                "publisher" => "publisher COLLATE NOCASE ASC, name COLLATE NOCASE ASC",
                _ => "featured_rank DESC, name COLLATE NOCASE ASC"
            };
        }

        countCmd.CommandText = $"SELECT COUNT(*) FROM packages {where};";
        var totalMatches = Convert.ToInt32(countCmd.ExecuteScalar());

        dataCmd.CommandText = $@"
            SELECT id, name, publisher, latest_version, moniker, tags, commands, category_id, summary, featured_rank
            FROM packages
            {where}
            ORDER BY {orderBy}
            LIMIT $limit OFFSET $offset;";
        dataCmd.Parameters.AddWithValue("$limit", limit);
        dataCmd.Parameters.AddWithValue("$offset", offset);

        var items = new List<AppPackage>(Math.Min(limit, totalMatches));
        using var r = dataCmd.ExecuteReader();
        while (r.Read())
            items.Add(MapPackage(r));

        return new CatalogQueryResult
        {
            Items = items,
            TotalMatches = totalMatches,
            TotalCatalogCount = _cachedTotalCount
        };
    }

    public AppPackage? GetPackageById(string id)
    {
        if (!HasDatabase || string.IsNullOrWhiteSpace(id)) return null;
        try
        {
            using var conn = OpenReadOnly();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT id, name, publisher, latest_version, moniker, tags, commands, category_id, summary, featured_rank
                FROM packages
                WHERE id = $id COLLATE NOCASE
                LIMIT 1;";
            cmd.Parameters.AddWithValue("$id", id.Trim());
            using var r = cmd.ExecuteReader();
            if (r.Read())
                return MapPackage(r);
        }
        catch (Exception ex)
        {
            _logger.Error($"Greška pri učitavanju paketa {id}.", ex);
        }
        return null;
    }

    public Dictionary<string, string> LoadProductCodeMap()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!HasDatabase) return map;

        try
        {
            using var conn = OpenReadOnly();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT product_code, package_id FROM product_codes;";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var pc = r.GetString(0);
                var pid = r.GetString(1);
                if (!map.ContainsKey(pc))
                    map[pc] = pid;
            }
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nije moguće učitati mapu ProductCode-ova: {ex.Message}");
        }
        return map;
    }

    public (Dictionary<string, CatalogVersionRecord> ById, Dictionary<string, List<CatalogVersionRecord>> ByNormName) LoadCatalogVersionIndex()
    {
        var byId = new Dictionary<string, CatalogVersionRecord>(StringComparer.OrdinalIgnoreCase);
        var byNormName = new Dictionary<string, List<CatalogVersionRecord>>(StringComparer.Ordinal);
        if (!HasDatabase) return (byId, byNormName);

        try
        {
            using var conn = OpenReadOnly();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT id, name, publisher, latest_version FROM packages WHERE latest_version != '';";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var rec = new CatalogVersionRecord
                {
                    Id = r.GetString(0),
                    Name = r.GetString(1),
                    Publisher = r.GetString(2),
                    LatestVersion = r.GetString(3)
                };

                if (!byId.ContainsKey(rec.Id))
                    byId[rec.Id] = rec;

                var norm = SoftwareUpdateDatabase.NormalizeForMatch(rec.Name);
                if (!string.IsNullOrWhiteSpace(norm))
                {
                    if (!byNormName.TryGetValue(norm, out var list))
                    {
                        list = new List<CatalogVersionRecord>(2);
                        byNormName[norm] = list;
                    }
                    list.Add(rec);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nije moguće učitati indeks verzija kataloga: {ex.Message}");
        }

        return (byId, byNormName);
    }

    private SqliteConnection OpenReadOnly()
    {
        var conn = new SqliteConnection($"Data Source={ActiveDatabasePath};Mode=ReadOnly;Cache=Shared");
        conn.Open();
        return conn;
    }

    private static AppPackage MapPackage(SqliteDataReader r)
    {
        var catId = r.GetString(7);
        return new AppPackage
        {
            Id = r.GetString(0),
            Name = r.GetString(1),
            Publisher = r.GetString(2),
            LatestVersion = r.GetString(3),
            Moniker = r.GetString(4),
            Tags = r.GetString(5),
            Commands = r.GetString(6),
            CategoryId = catId,
            CategoryName = LocalizationService.Instance[$"Cat.{catId}"],
            Summary = r.GetString(8),
            FeaturedRank = r.GetInt32(9)
        };
    }
}
