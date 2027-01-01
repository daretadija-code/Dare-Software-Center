using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using DareSoftwareCenter.Localization;

namespace DareSoftwareCenter.Services;

public sealed class VersionChangeItem
{
    public string Category { get; init; } = "added"; // added | fixed | changed | removed
    public string Sr { get; init; } = string.Empty;
    public string En { get; init; } = string.Empty;
}

public sealed class VersionReleaseRecord
{
    public string Version { get; init; } = string.Empty;
    public string ReleaseDate { get; init; } = string.Empty;
    public string TitleSr { get; init; } = string.Empty;
    public string TitleEn { get; init; } = string.Empty;
    public string SummarySr { get; init; } = string.Empty;
    public string SummaryEn { get; init; } = string.Empty;
    public IReadOnlyList<VersionChangeItem> Entries { get; init; } = Array.Empty<VersionChangeItem>();
}

public sealed class VersionReleaseSectionItem
{
    public string Version { get; init; } = string.Empty;
    public string ReleaseDate { get; init; } = string.Empty;
    public string SectionKey { get; init; } = string.Empty;
    public string Heading { get; init; } = string.Empty;
    public string BodyText { get; init; } = string.Empty;
    public string CopyText { get; init; } = string.Empty;
    public string CopyButtonText { get; init; } = "Kopiraj";
    public string CopyButtonAccessibleName { get; init; } = string.Empty;
    public string SectionAccessibleName { get; init; } = string.Empty;
    public string CopiedAnnouncement { get; init; } = string.Empty;
}

public sealed class VersionReleaseDisplayItem : INotifyPropertyChanged
{
    private bool _isExpanded;

    public string Version { get; init; } = string.Empty;
    public string ReleaseDate { get; init; } = string.Empty;
    public bool IsLatest { get; init; }
    public string LatestBadge { get; init; } = string.Empty;
    public string StateExpandedText { get; init; } = string.Empty;
    public string StateCollapsedText { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Summary { get; init; } = string.Empty;
    public bool HasSummary => !string.IsNullOrWhiteSpace(Summary);
    public string FormattedDetails { get; init; } = string.Empty;
    public string CopyableText { get; init; } = string.Empty;
    public string CopyVersionAccessibleName { get; init; } = string.Empty;
    public IReadOnlyList<VersionReleaseSectionItem> Sections { get; init; } = Array.Empty<VersionReleaseSectionItem>();

    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (_isExpanded != value)
            {
                _isExpanded = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ExpandedStateLabel));
            }
        }
    }

    public string ExpandedStateLabel => IsExpanded ? StateExpandedText : StateCollapsedText;

    public string ListDisplayTitle => IsLatest
        ? $"Dare Software Center {Version} ({ReleaseDate}) — {LatestBadge}"
        : $"Dare Software Center {Version} ({ReleaseDate})";

    public string AccessibleLabel => $"{ListDisplayTitle}. {Title}";

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? prop = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
}

/// <summary>
/// Loads and formats structured release history for Dare Software Center (Data/version-history.json),
/// modeled directly after Dare World Radio's VersionHistoryService with full keyboard &amp; screen reader Copy support.
/// </summary>
public sealed class VersionHistoryService
{
    private IReadOnlyList<VersionReleaseRecord> _releases = Array.Empty<VersionReleaseRecord>();

    public IReadOnlyList<VersionReleaseRecord> Releases => _releases;
    public VersionReleaseRecord? LatestRelease => _releases.Count > 0 ? _releases[0] : null;

    public VersionHistoryService()
    {
        LoadBundled();
    }

    public void LoadBundled()
    {
        var json = TryReadLocalFile();
        if (!string.IsNullOrWhiteSpace(json))
        {
            var parsed = ParseJson(json);
            if (parsed.Count > 0)
            {
                _releases = parsed;
                return;
            }
        }

        _releases = BuildBuiltInFallback();
    }

    public IReadOnlyList<VersionReleaseDisplayItem> BuildDisplayItems(LocalizationService loc)
    {
        var langCode = loc.CurrentLanguage;
        var latestVersion = _releases.FirstOrDefault()?.Version;
        var list = new List<VersionReleaseDisplayItem>(_releases.Count);

        foreach (var rel in _releases)
        {
            var isLatest = string.Equals(rel.Version, latestVersion, StringComparison.OrdinalIgnoreCase);
            var title = ResolveLocalizedText(rel.TitleSr, rel.TitleEn, langCode);
            var summary = ResolveLocalizedText(rel.SummarySr, rel.SummaryEn, langCode);
            var latestBadge = isLatest ? loc["WhatsNew.BadgeLatest"] : string.Empty;
            var copyText = FormatSingleVersionForCopy(rel, loc);
            var sections = BuildReleaseSections(rel, langCode, loc);

            list.Add(new VersionReleaseDisplayItem
            {
                Version = rel.Version,
                ReleaseDate = rel.ReleaseDate,
                IsLatest = isLatest,
                IsExpanded = isLatest,
                LatestBadge = latestBadge,
                StateExpandedText = loc["WhatsNew.StateExpanded"],
                StateCollapsedText = loc["WhatsNew.StateCollapsed"],
                Title = title,
                Summary = summary,
                FormattedDetails = copyText,
                CopyableText = copyText,
                CopyVersionAccessibleName = $"{loc["WhatsNew.BtnCopy"]} — Dare Software Center {rel.Version}",
                Sections = sections
            });
        }

        return list;
    }

    public string FormatSingleVersionForCopy(VersionReleaseRecord rel, LocalizationService loc)
    {
        var langCode = loc.CurrentLanguage;
        var title = ResolveLocalizedText(rel.TitleSr, rel.TitleEn, langCode);
        var summary = ResolveLocalizedText(rel.SummarySr, rel.SummaryEn, langCode);

        var sb = new StringBuilder();
        sb.AppendLine($"Dare Software Center {rel.Version} ({rel.ReleaseDate})");
        if (!string.IsNullOrWhiteSpace(title))
            sb.AppendLine(title);
        if (!string.IsNullOrWhiteSpace(summary))
        {
            sb.AppendLine();
            sb.AppendLine(summary);
        }

        string[] buckets = ["added", "fixed", "changed", "removed"];
        foreach (var bucket in buckets)
        {
            var bucketItems = rel.Entries.Where(e => NormalizeBucket(e.Category) == bucket).ToList();
            if (bucketItems.Count == 0) continue;

            sb.AppendLine();
            sb.AppendLine($"{GetBucketHeading(bucket, loc)}:");
            foreach (var item in bucketItems)
            {
                sb.AppendLine($"- {ResolveLocalizedText(item.Sr, item.En, langCode)}");
            }
        }

        return sb.ToString().Trim();
    }

    public string FormatSectionForCopy(VersionReleaseRecord rel, string bucket, LocalizationService loc)
    {
        var langCode = loc.CurrentLanguage;
        var normBucket = NormalizeBucket(bucket);
        var items = rel.Entries.Where(e => NormalizeBucket(e.Category) == normBucket).ToList();
        if (items.Count == 0) return string.Empty;

        var sb = new StringBuilder();
        sb.AppendLine($"Dare Software Center {rel.Version} ({rel.ReleaseDate}) — {GetBucketHeading(normBucket, loc)}:");
        foreach (var item in items)
        {
            sb.AppendLine($"- {ResolveLocalizedText(item.Sr, item.En, langCode)}");
        }
        return sb.ToString().Trim();
    }

    public string FormatAllVersionsForCopy(LocalizationService loc)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Dare Software Center — {loc["WhatsNew.AllVersionsHeading"]}");
        sb.AppendLine(new string('=', 52));
        foreach (var rel in _releases)
        {
            sb.AppendLine();
            sb.AppendLine(FormatSingleVersionForCopy(rel, loc));
            sb.AppendLine();
            sb.AppendLine(new string('-', 44));
        }
        return sb.ToString().Trim();
    }

    private IReadOnlyList<VersionReleaseSectionItem> BuildReleaseSections(
        VersionReleaseRecord rel,
        string langCode,
        LocalizationService loc)
    {
        var copyLabel = loc["WhatsNew.BtnCopy"];
        var result = new List<VersionReleaseSectionItem>(4);
        string[] buckets = ["added", "fixed", "changed", "removed"];

        foreach (var bucket in buckets)
        {
            var items = rel.Entries.Where(e => NormalizeBucket(e.Category) == bucket).ToList();
            if (items.Count == 0) continue;

            var heading = GetBucketHeading(bucket, loc);
            var bodySb = new StringBuilder();
            foreach (var item in items)
            {
                bodySb.AppendLine($"• {ResolveLocalizedText(item.Sr, item.En, langCode)}");
            }

            result.Add(new VersionReleaseSectionItem
            {
                Version = rel.Version,
                ReleaseDate = rel.ReleaseDate,
                SectionKey = bucket,
                Heading = heading,
                BodyText = bodySb.ToString().TrimEnd(),
                CopyText = FormatSectionForCopy(rel, bucket, loc),
                CopyButtonText = copyLabel,
                CopyButtonAccessibleName = $"{copyLabel}: {heading} — Dare Software Center {rel.Version}",
                SectionAccessibleName = $"{heading} — Dare Software Center {rel.Version}",
                CopiedAnnouncement = loc.Format("WhatsNew.MsgSectionCopied", heading, rel.Version)
            });
        }

        return result;
    }

    public static string NormalizeBucket(string? category) => (category ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "added" => "added",
        "fixed" => "fixed",
        "removed" => "removed",
        _ => "changed"
    };

    private static string GetBucketHeading(string bucket, LocalizationService loc) => bucket switch
    {
        "added" => loc["WhatsNew.SecNew"],
        "fixed" => loc["WhatsNew.SecFixed"],
        "removed" => loc["WhatsNew.SecRemoved"],
        _ => loc["WhatsNew.SecChanged"]
    };

    public static string ResolveLocalizedText(string srFallback, string enFallback, string languageCode)
    {
        var lang = (languageCode ?? "en").Trim();
        var useSerbianRegion = lang is "sr-Latn" or "sr-Cyrl" or "hr" or "bs" or "sl" or "mk";
        var raw = useSerbianRegion && !string.IsNullOrWhiteSpace(srFallback)
            ? srFallback
            : (!string.IsNullOrWhiteSpace(enFallback) ? enFallback : srFallback);
        return lang.Equals("sr-Cyrl", StringComparison.OrdinalIgnoreCase) ? LatinToCyrillic(raw) : raw;
    }

    public static IReadOnlyList<VersionReleaseRecord> ParseJson(string json)
    {
        var result = new List<VersionReleaseRecord>();
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("releases", out var arr) || arr.ValueKind != JsonValueKind.Array)
            return result;

        foreach (var r in arr.EnumerateArray())
        {
            var version = r.TryGetProperty("version", out var v) ? v.GetString() ?? "" : "";
            if (string.IsNullOrWhiteSpace(version)) continue;

            var date = r.TryGetProperty("releaseDate", out var d) ? d.GetString() ?? "" : "";
            var titleSr = ReadLang(r, "title", "sr");
            var titleEn = ReadLang(r, "title", "en");
            var sumSr = ReadLang(r, "summary", "sr");
            var sumEn = ReadLang(r, "summary", "en");
            var entries = new List<VersionChangeItem>();

            if (r.TryGetProperty("entries", out var eArr) && eArr.ValueKind == JsonValueKind.Array)
            {
                foreach (var e in eArr.EnumerateArray())
                {
                    var cat = e.TryGetProperty("category", out var c) ? c.GetString() ?? "added" : "added";
                    var sr = e.TryGetProperty("sr", out var s) ? s.GetString() ?? "" : "";
                    var en = e.TryGetProperty("en", out var enEl) ? enEl.GetString() ?? "" : "";
                    if (string.IsNullOrWhiteSpace(sr) && string.IsNullOrWhiteSpace(en)) continue;
                    entries.Add(new VersionChangeItem { Category = cat, Sr = sr, En = en });
                }
            }

            result.Add(new VersionReleaseRecord
            {
                Version = version.Trim(),
                ReleaseDate = date.Trim(),
                TitleSr = titleSr,
                TitleEn = titleEn,
                SummarySr = sumSr,
                SummaryEn = sumEn,
                Entries = entries
            });
        }

        return result;
    }

    private static string ReadLang(JsonElement parent, string prop, string lang)
    {
        if (!parent.TryGetProperty(prop, out var obj) || obj.ValueKind != JsonValueKind.Object)
            return string.Empty;
        return obj.TryGetProperty(lang, out var val) ? val.GetString() ?? string.Empty : string.Empty;
    }

    private static string? TryReadLocalFile()
    {
        string[] candidates =
        [
            Path.Combine(AppContext.BaseDirectory, "Data", "version-history.json"),
            Path.Combine(AppContext.BaseDirectory, "version-history.json")
        ];
        foreach (var path in candidates)
        {
            try
            {
                if (File.Exists(path))
                    return File.ReadAllText(path, Encoding.UTF8);
            }
            catch { }
        }
        return null;
    }

    private static IReadOnlyList<VersionReleaseRecord> BuildBuiltInFallback() =>
    [
        new VersionReleaseRecord
        {
            Version = AppUpdateService.AppVersion,
            ReleaseDate = "2027-01-01",
            TitleSr = "Sistem od 30 kartica u podešavanjima, 4 nove opšte kartice, ispravka detekcije ažuriranja, pristupačnost programa, Audacity 3.7.9/4.0 i Microsoft Office 2021",
            TitleEn = "30-tab settings system, 4 new general tabs, fixed update detection, program accessibility info, Audacity 3.7.9/4.0, and Microsoft Office 2021",
            SummarySr = "Veliko unapređenje po uzoru na Dare World Radio sa 30 kartica u podešavanjima, odvojenom statistikom preuzimanja i ažuriranja, stvarnom ispravkom ponovljenih ažuriranja, informacijama o pristupačnosti i legalnim Microsoft Office paketima.",
            SummaryEn = "Major upgrade aligned with Dare World Radio featuring 30 settings tabs, separate download and update statistics, fixed repeated update detection, accessibility info, and official Microsoft Office packages.",
            Entries =
            [
                new VersionChangeItem { Category = "added", Sr = "Dodate četiri nove opšte kartice u podešavanja: Ažuriranja, Šta je novo i izmenjeno (sa dugmetom Kopiraj), Statistika preuzimanja i Statistika ažuriranja.", En = "Added four new general Settings tabs: Updates, What's New & Changed (with Copy button), Download Statistics, and Update Statistics." },
                new VersionChangeItem { Category = "added", Sr = "Uveden kompletan sistem od 30 kartica u podešavanjima po uzoru na Dare World Radio sa uključivanjem/isključivanjem kartica, pamćenjem poslednje kartice i tačnim obračunom aktivnih kartica za NVDA i JAWS.", En = "Introduced complete 30-tab Settings system modeled after Dare World Radio with tab visibility toggles, last-tab persistence, and accurate screen reader position/count announcements." },
                new VersionChangeItem { Category = "fixed", Sr = "Ispravljena greška sa ponavljanjem istih ažuriranja (Microsoft Visual C++ Redistributable x64/x86, WinRAR i drugi programi) kroz stvarnu detekciju najviše instalirane verzije, odvajanje arhitektura i odbacivanje netačnih '< verzija' procena.", En = "Fixed repeated updates bug (Microsoft Visual C++ Redistributable x64/x86, WinRAR, and other apps) via accurate highest-version detection, architecture separation, and filtering of unparseable '< version' estimates." },
                new VersionChangeItem { Category = "added", Sr = "Dodate verifikovane informacije o pristupačnosti programa (NVDA i JAWS) sa jasno označenim korisničkim prijavama (Gradimirova prijava za Audacity 4.0).", En = "Added verifiable program accessibility info (NVDA and JAWS) with clearly labeled user reports (Gradimir's report for Audacity 4.0)." },
                new VersionChangeItem { Category = "added", Sr = "Audacity 3.7.9 dodat u katalog pored najnovije verzije Audacity 4.0, uz izbor verzije i obavezno upozorenje sa potvrdom pre prelaska na 4.0.", En = "Added Audacity 3.7.9 alongside Audacity 4.0 in the catalog, with version selection and mandatory accessibility warning/confirmation before installing or upgrading to 4.0." },
                new VersionChangeItem { Category = "added", Sr = "Proširen katalog legalnim Microsoft Office 2021 (Home & Student, Professional Plus), Office 2024 i Microsoft 365 paketima preko zvaničnog Microsoft Office Deployment Tool (ODT), bez aktivatora.", En = "Expanded catalog with official legal Microsoft Office 2021 (Home & Student, Professional Plus), Office 2024, and Microsoft 365 via official Microsoft ODT, without any cracks or activators." }
            ]
        }
    ];

    public static string LatinToCyrillic(string input)
    {
        if (string.IsNullOrEmpty(input)) return input;
        var sb = new StringBuilder(input.Length);
        int i = 0;
        while (i < input.Length)
        {
            if (i + 1 < input.Length)
            {
                var pair = input.Substring(i, 2);
                string? mapped = pair switch
                {
                    "LJ" => "Љ", "Lj" => "Љ", "lj" => "љ",
                    "NJ" => "Њ", "Nj" => "Њ", "nj" => "њ",
                    "DŽ" => "Џ", "Dž" => "Џ", "dž" => "џ",
                    _ => null
                };
                if (mapped is not null)
                {
                    sb.Append(mapped);
                    i += 2;
                    continue;
                }
            }
            sb.Append(input[i] switch
            {
                'A' => 'А', 'B' => 'Б', 'V' => 'В', 'G' => 'Г', 'D' => 'Д', 'Đ' => 'Ђ',
                'E' => 'Е', 'Ž' => 'Ж', 'Z' => 'З', 'I' => 'И', 'J' => 'Ј', 'K' => 'К',
                'L' => 'Л', 'M' => 'М', 'N' => 'Н', 'O' => 'О', 'P' => 'П', 'R' => 'Р',
                'S' => 'С', 'T' => 'Т', 'Ć' => 'Ћ', 'U' => 'У', 'F' => 'Ф', 'H' => 'Х',
                'C' => 'Ц', 'Č' => 'Ч', 'Š' => 'Ш',
                'a' => 'а', 'b' => 'б', 'v' => 'в', 'g' => 'г', 'd' => 'д', 'đ' => 'ђ',
                'e' => 'е', 'ž' => 'ж', 'z' => 'з', 'i' => 'и', 'j' => 'ј', 'k' => 'к',
                'l' => 'л', 'm' => 'м', 'n' => 'н', 'o' => 'о', 'p' => 'п', 'r' => 'р',
                's' => 'с', 't' => 'т', 'ć' => 'ћ', 'u' => 'у', 'f' => 'ф', 'h' => 'х',
                'c' => 'ц', 'č' => 'ч', 'š' => 'ш',
                var ch => ch
            });
            i++;
        }
        return sb.ToString();
    }
}
