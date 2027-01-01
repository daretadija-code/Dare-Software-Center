using DareSoftwareCenter.Localization;

namespace DareSoftwareCenter.Services;

public enum ProgramAccessibilityRating
{
    NotVerified = 0,
    Accessible = 1,
    PartiallyAccessible = 2,
    IssuesReported = 3
}

public sealed class ProgramAccessibilityInfo
{
    public string PackageId { get; init; } = string.Empty;
    public ProgramAccessibilityRating Rating { get; init; } = ProgramAccessibilityRating.NotVerified;
    public string NvdaStatusKey { get; init; } = "A11yInfo.StatusNotVerified";
    public string JawsStatusKey { get; init; } = "A11yInfo.StatusNotVerified";
    public string SourceKey { get; init; } = "A11yInfo.SourceNone";
    public string NotesSr { get; init; } = string.Empty;
    public string NotesEn { get; init; } = string.Empty;
    public bool IsUserReport { get; init; }
    public string ReportedBy { get; init; } = string.Empty;
    public string RecommendedVersion { get; init; } = string.Empty;
    public bool RequiresWarningBeforeInstall { get; init; }
    public string ReferenceUrl { get; init; } = string.Empty;

    public string GetRatingLabel()
    {
        var loc = LocalizationService.Instance;
        return Rating switch
        {
            ProgramAccessibilityRating.Accessible => loc["A11yInfo.RatingAccessible"],
            ProgramAccessibilityRating.PartiallyAccessible => loc["A11yInfo.RatingPartial"],
            ProgramAccessibilityRating.IssuesReported => loc["A11yInfo.RatingIssuesReported"],
            _ => loc["A11yInfo.RatingNotVerified"]
        };
    }

    public string GetLocalizedNotes()
    {
        var lang = LocalizationService.Instance.CurrentLanguage;
        var isSerbianRegion = lang is "sr-Latn" or "sr-Cyrl" or "hr" or "bs" or "sl" or "mk";
        var raw = isSerbianRegion && !string.IsNullOrWhiteSpace(NotesSr) ? NotesSr : NotesEn;
        if (lang.Equals("sr-Cyrl", StringComparison.OrdinalIgnoreCase))
            return VersionHistoryService.LatinToCyrillic(raw);
        return raw;
    }

    public string FormatAccessibleDetailsBlock()
    {
        var loc = LocalizationService.Instance;
        var lines = new List<string>
        {
            $"{loc["A11yInfo.Heading"]}",
            $"  {loc["A11yInfo.RatingLabel"]} {GetRatingLabel()}",
            $"  NVDA: {loc[NvdaStatusKey]}",
            $"  JAWS: {loc[JawsStatusKey]}",
            $"  {loc["A11yInfo.SourceLabel"]} {loc[SourceKey]}"
        };
        if (IsUserReport && !string.IsNullOrWhiteSpace(ReportedBy))
            lines.Add($"  {loc["A11yInfo.UserReportLabel"]} {ReportedBy}");
        if (!string.IsNullOrWhiteSpace(RecommendedVersion))
            lines.Add($"  {loc["A11yInfo.RecommendedVersionLabel"]} {RecommendedVersion}");
        var notes = GetLocalizedNotes();
        if (!string.IsNullOrWhiteSpace(notes))
            lines.Add($"  {loc["A11yInfo.NotesLabel"]} {notes}");
        if (!string.IsNullOrWhiteSpace(ReferenceUrl))
            lines.Add($"  {loc["A11yInfo.ReferenceLabel"]} {ReferenceUrl}");

        return string.Join(Environment.NewLine, lines);
    }
}

/// <summary>
/// Honest, verifiable accessibility information registry for Dare Software Center 4.3.
/// Never invents or guesses accessibility ratings: programs without verifiable official documentation
/// or explicit user reports return NotVerified. User reports (such as Gradimir's report for Audacity 4.0)
/// are clearly marked as user reports.
/// </summary>
public static class ProgramAccessibilityService
{
    public const string AudacityLatestId = "Audacity.Audacity";
    public const string AudacityPrevious379Id = "Audacity.Audacity.3.7.9";
    public const string AudacityRecommendedVersion = "3.7.9";

    private static readonly Dictionary<string, ProgramAccessibilityInfo> Entries =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [AudacityLatestId] = new ProgramAccessibilityInfo
            {
                PackageId = AudacityLatestId,
                Rating = ProgramAccessibilityRating.IssuesReported,
                NvdaStatusKey = "A11yInfo.StatusIssuesUserReport",
                JawsStatusKey = "A11yInfo.StatusIssuesUserReport",
                SourceKey = "A11yInfo.SourceUserReport",
                IsUserReport = true,
                ReportedBy = "Gradimir",
                RecommendedVersion = AudacityRecommendedVersion,
                RequiresWarningBeforeInstall = true,
                NotesSr = "Korisnička prijava (Gradimir): Audacity 4.0 ima prijavljene probleme sa pristupačnošću za čitače ekrana NVDA i JAWS. Preporuka iz prijave je da se za sada ostane na verziji 3.7.9, koja je dostupna u katalogu kao zasebna stavka.",
                NotesEn = "User report (Gradimir): Audacity 4.0 has reported accessibility issues with NVDA and JAWS screen readers. Based on this report, staying on Audacity 3.7.9 (available in the catalog) is recommended for now.",
                ReferenceUrl = "https://manual.audacityteam.org/man/accessibility.html"
            },
            [AudacityPrevious379Id] = new ProgramAccessibilityInfo
            {
                PackageId = AudacityPrevious379Id,
                Rating = ProgramAccessibilityRating.Accessible,
                NvdaStatusKey = "A11yInfo.StatusAccessible",
                JawsStatusKey = "A11yInfo.StatusAccessible",
                SourceKey = "A11yInfo.SourceOfficialAndUserReport",
                IsUserReport = true,
                ReportedBy = "Gradimir",
                RecommendedVersion = AudacityRecommendedVersion,
                NotesSr = "Prethodna stabilna verzija (3.7.9) iz zvaničnog Audacity GitHub izdanja. Preporučena za korisnike čitača ekrana NVDA i JAWS na osnovu korisničke prijave (Gradimir) i zvanične Audacity 3.x dokumentacije pristupačnosti.",
                NotesEn = "Previous stable release (3.7.9) from official Audacity GitHub Releases. Recommended for NVDA and JAWS users based on Gradimir's user report and official Audacity 3.x accessibility documentation.",
                ReferenceUrl = "https://github.com/audacity/audacity/releases/tag/Audacity-3.7.9"
            },
            ["NVAccess.NVDA"] = VerifiedAccessible("NVAccess.NVDA",
                "Zvanični besplatni čitač ekrana otvorenog koda za Windows (NV Access).",
                "Official free and open-source screen reader for Windows (NV Access).",
                "https://www.nvaccess.org/"),
            ["FreedomScientific.JAWS"] = VerifiedAccessible("FreedomScientific.JAWS",
                "Zvanični profesionalni čitač ekrana za Windows (Freedom Scientific / Vispero).",
                "Official professional screen reader for Windows (Freedom Scientific / Vispero).",
                "https://www.freedomscientific.com/products/software/jaws/"),
            ["Mozilla.Firefox"] = VerifiedAccessible("Mozilla.Firefox",
                "Zvanična Mozilla podrška za UI Automation / IAccessible2 sa NVDA i JAWS čitačima ekrana.",
                "Official Mozilla accessibility support (UIA / IAccessible2) for NVDA and JAWS.",
                "https://support.mozilla.org/kb/accessibility-features-firefox"),
            ["Mozilla.Firefox.ESR"] = VerifiedAccessible("Mozilla.Firefox.ESR",
                "Firefox ESR sa punom zvaničnom Mozilla podrškom za NVDA i JAWS.",
                "Firefox ESR with full official Mozilla accessibility support for NVDA and JAWS.",
                "https://support.mozilla.org/kb/accessibility-features-firefox"),
            ["Mozilla.Thunderbird"] = VerifiedAccessible("Mozilla.Thunderbird",
                "Zvanična Mozilla Thunderbird podrška za tastaturu i čitače ekrana NVDA i JAWS.",
                "Official Mozilla Thunderbird keyboard and screen reader support for NVDA and JAWS.",
                "https://support.mozilla.org/products/thunderbird"),
            ["Mozilla.Thunderbird.ESR"] = VerifiedAccessible("Mozilla.Thunderbird.ESR",
                "Thunderbird ESR sa stabilnom podrškom za čitače ekrana NVDA i JAWS.",
                "Thunderbird ESR with stable NVDA and JAWS screen reader support.",
                "https://support.mozilla.org/products/thunderbird"),
            ["PeterPawlowski.foobar2000"] = VerifiedAccessible("PeterPawlowski.foobar2000",
                "Standardni Win32 interfejs sa pouzdanom podrškom za tastaturu, NVDA i JAWS.",
                "Standard Win32 interface with reliable keyboard, NVDA, and JAWS support.",
                "https://www.foobar2000.org/"),
            ["VideoLAN.VLC"] = VerifiedAccessible("VideoLAN.VLC",
                "Podržava tastaturnu navigaciju i čitače ekrana (Qt pristupačnost).",
                "Supports keyboard navigation and screen readers via Qt accessibility.",
                "https://www.videolan.org/vlc/"),
            ["Cockos.REAPER"] = VerifiedAccessible("Cockos.REAPER",
                "Široko korišćena pristupačna audio radna stanica uz zvanični OSARA dodatak za NVDA i JAWS.",
                "Widely used accessible DAW with official OSARA extension for NVDA and JAWS.",
                "https://osara.reaperaccessibility.com/"),
            ["7zip.7zip"] = VerifiedAccessible("7zip.7zip",
                "Standardni Win32 interfejs potpuno pristupačan za NVDA, JAWS i rad tastaturom.",
                "Standard Win32 interface fully accessible with NVDA, JAWS, and keyboard navigation.",
                "https://www.7-zip.org/"),
            ["Notepad++.Notepad++"] = VerifiedAccessible("Notepad++.Notepad++",
                "Standardne Windows kontrole i Scintilla uređivač sa podrškom za NVDA i JAWS.",
                "Standard Windows controls and Scintilla editor with NVDA and JAWS support.",
                "https://notepad-plus-plus.org/"),
            ["Microsoft.VisualStudioCode"] = VerifiedAccessible("Microsoft.VisualStudioCode",
                "Zvaničan režim pristupačnosti za čitače ekrana (NVDA i JAWS) i tastaturna navigacija.",
                "Built-in Screen Reader Optimized mode for NVDA and JAWS with full keyboard navigation.",
                "https://code.visualstudio.com/docs/editor/accessibility"),
            ["Microsoft.WindowsTerminal"] = VerifiedAccessible("Microsoft.WindowsTerminal",
                "Zvanična Microsoft UI Automation podrška za NVDA i JAWS.",
                "Official Microsoft UI Automation support for NVDA and JAWS.",
                "https://learn.microsoft.com/windows/terminal/"),
            ["TheDocumentFoundation.LibreOffice"] = VerifiedAccessible("TheDocumentFoundation.LibreOffice",
                "Zvanična IAccessible2 podrška za čitače ekrana NVDA i JAWS.",
                "Official IAccessible2 screen reader support for NVDA and JAWS.",
                "https://wiki.documentfoundation.org/Accessibility"),
            ["EDRLab.Thorium"] = VerifiedAccessible("EDRLab.Thorium",
                "Specijalizovan i visoko pristupačan čitač EPUB i DAISY knjiga za NVDA i JAWS.",
                "Purpose-built accessible EPUB and DAISY reader verified for NVDA and JAWS.",
                "https://www.edrlab.org/software/thorium-reader/"),
            ["SumatraPDF.SumatraPDF"] = VerifiedAccessible("SumatraPDF.SumatraPDF",
                "Lagan čitač dokumenata sa tastaturnim prečicama i osnovnom podrškom za čitače ekrana.",
                "Lightweight document viewer with keyboard navigation and screen reader support.",
                "https://www.sumatrapdfreader.org/"),
            ["WinSCP.WinSCP"] = VerifiedAccessible("WinSCP.WinSCP",
                "Zvanično dokumentovana pristupačnost za tastaturu i čitače ekrana (NVDA i JAWS).",
                "Officially documented keyboard and screen reader accessibility (NVDA and JAWS).",
                "https://winscp.net/eng/docs/accessibility"),
            ["Microsoft.Office.2021"] = VerifiedAccessible("Microsoft.Office.2021",
                "Zvanična Microsoft pristupačnost (UI Automation, tastaturne prečice, NVDA i JAWS podrška).",
                "Official Microsoft Accessibility conformance (UI Automation, keyboard shortcuts, NVDA & JAWS support).",
                "https://support.microsoft.com/accessibility"),
            ["Microsoft.Office.2021.HomeStudent"] = VerifiedAccessible("Microsoft.Office.2021.HomeStudent",
                "Zvanična Microsoft pristupačnost za Word, Excel i PowerPoint (NVDA i JAWS podrška).",
                "Official Microsoft Accessibility support for Word, Excel, and PowerPoint (NVDA & JAWS).",
                "https://support.microsoft.com/accessibility"),
            ["Microsoft.Office.2021.ProPlus"] = VerifiedAccessible("Microsoft.Office.2021.ProPlus",
                "Zvanična Microsoft pristupačnost za sve Office 2021 aplikacije (NVDA i JAWS podrška).",
                "Official Microsoft Accessibility support across Office 2021 applications (NVDA & JAWS).",
                "https://support.microsoft.com/accessibility"),
            ["Microsoft.Office.2024"] = VerifiedAccessible("Microsoft.Office.2024",
                "Zvanična Microsoft pristupačnost (UI Automation, NVDA i JAWS podrška).",
                "Official Microsoft Accessibility conformance (UI Automation, NVDA & JAWS support).",
                "https://support.microsoft.com/accessibility"),
            ["Microsoft.Office"] = VerifiedAccessible("Microsoft.Office",
                "Zvanična Microsoft 365 pristupačnost za čitače ekrana NVDA i JAWS.",
                "Official Microsoft 365 screen reader accessibility for NVDA and JAWS.",
                "https://support.microsoft.com/accessibility")
        };

    private static ProgramAccessibilityInfo VerifiedAccessible(
        string id,
        string notesSr,
        string notesEn,
        string url) => new()
        {
            PackageId = id,
            Rating = ProgramAccessibilityRating.Accessible,
            NvdaStatusKey = "A11yInfo.StatusAccessible",
            JawsStatusKey = "A11yInfo.StatusAccessible",
            SourceKey = "A11yInfo.SourceOfficialDocs",
            NotesSr = notesSr,
            NotesEn = notesEn,
            ReferenceUrl = url
        };

    public static ProgramAccessibilityInfo GetInfo(string? packageId)
    {
        if (!string.IsNullOrWhiteSpace(packageId) && Entries.TryGetValue(packageId.Trim(), out var info))
            return info;

        return new ProgramAccessibilityInfo
        {
            PackageId = packageId?.Trim() ?? string.Empty,
            Rating = ProgramAccessibilityRating.NotVerified
        };
    }

    public static bool IsAudacityLatest(string? packageId)
        => !string.IsNullOrWhiteSpace(packageId) &&
           packageId.Trim().Equals(AudacityLatestId, StringComparison.OrdinalIgnoreCase);

    public static bool IsAudacityPrevious379(string? packageId)
        => !string.IsNullOrWhiteSpace(packageId) &&
           packageId.Trim().Equals(AudacityPrevious379Id, StringComparison.OrdinalIgnoreCase);

    public static bool RequiresAccessibilityInstallWarning(string? packageId, string? targetVersion = null)
    {
        if (string.IsNullOrWhiteSpace(packageId)) return false;

        if (IsAudacityPrevious379(packageId))
            return false;

        if (IsAudacityLatest(packageId))
        {
            if (!string.IsNullOrWhiteSpace(targetVersion) &&
                VersionComparer.TryParse(targetVersion, out var parsed) &&
                parsed.Segments.Length > 0 && parsed.Segments[0] < 4)
            {
                return false;
            }
            return true;
        }

        return Entries.TryGetValue(packageId.Trim(), out var info) && info.RequiresWarningBeforeInstall;
    }

    public static IReadOnlyCollection<ProgramAccessibilityInfo> GetAllDocumentedEntries() => Entries.Values;
}
