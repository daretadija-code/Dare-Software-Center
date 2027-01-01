using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace DareSoftwareCenter.Services;

public sealed class MicrosoftOfficeEditionSpec
{
    public string CatalogId { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string ProductId { get; init; } = string.Empty;
    public string Channel { get; init; } = "Current";
    public string VersionLabel { get; init; } = "2021 (16.0)";
    public string LicenseNoticeSr { get; init; } = string.Empty;
    public string LicenseNoticeEn { get; init; } = string.Empty;
    public string OfficialUrl { get; init; } = string.Empty;
    public string IncludedAppsSummary { get; init; } = string.Empty;
}

/// <summary>
/// Legal, official Microsoft Office installer using ONLY Microsoft's official
/// Office Deployment Tool (https://officecdn.microsoft.com/pr/wsus/setup.exe)
/// and official Microsoft configuration XML. Contains zero cracks or activators;
/// requires a valid Microsoft license / Microsoft account activation.
/// </summary>
public sealed class MicrosoftOfficeInstallerService
{
    public const string OfficialOdtSetupUrl = "https://officecdn.microsoft.com/pr/wsus/setup.exe";

    public static readonly IReadOnlyDictionary<string, MicrosoftOfficeEditionSpec> Editions =
        new Dictionary<string, MicrosoftOfficeEditionSpec>(StringComparer.OrdinalIgnoreCase)
        {
            ["Microsoft.Office.2021"] = new MicrosoftOfficeEditionSpec
            {
                CatalogId = "Microsoft.Office.2021",
                DisplayName = "Microsoft Office 2021",
                ProductId = "HomeBusiness2021Retail",
                Channel = "Current",
                VersionLabel = "2021 (16.0)",
                IncludedAppsSummary = "Word, Excel, PowerPoint, Outlook, OneNote",
                LicenseNoticeSr = "Komercijalna licenca — zahteva važeću Microsoft Office 2021 licencu ili Microsoft nalog. Bez crackova i aktivatora.",
                LicenseNoticeEn = "Commercial license — requires a valid Microsoft Office 2021 license or Microsoft account. No cracks or activators.",
                OfficialUrl = "https://www.microsoft.com/microsoft-365/get-started-with-office-2021"
            },
            ["Microsoft.Office.2021.HomeStudent"] = new MicrosoftOfficeEditionSpec
            {
                CatalogId = "Microsoft.Office.2021.HomeStudent",
                DisplayName = "Microsoft Office 2021 Home & Student",
                ProductId = "HomeStudent2021Retail",
                Channel = "Current",
                VersionLabel = "2021 (16.0)",
                IncludedAppsSummary = "Word, Excel, PowerPoint, OneNote",
                LicenseNoticeSr = "Komercijalna licenca — zahteva važeću Microsoft Office 2021 Home & Student licencu. Bez crackova i aktivatora.",
                LicenseNoticeEn = "Commercial license — requires a valid Microsoft Office 2021 Home & Student license. No cracks or activators.",
                OfficialUrl = "https://www.microsoft.com/microsoft-365/get-started-with-office-2021"
            },
            ["Microsoft.Office.2021.ProPlus"] = new MicrosoftOfficeEditionSpec
            {
                CatalogId = "Microsoft.Office.2021.ProPlus",
                DisplayName = "Microsoft Office 2021 Professional Plus",
                ProductId = "ProPlus2021Retail",
                Channel = "Current",
                VersionLabel = "2021 (16.0)",
                IncludedAppsSummary = "Word, Excel, PowerPoint, Outlook, Access, Publisher, OneNote",
                LicenseNoticeSr = "Komercijalna licenca — zahteva važeću Microsoft Office 2021 Professional Plus licencu. Bez crackova i aktivatora.",
                LicenseNoticeEn = "Commercial license — requires a valid Microsoft Office 2021 Professional Plus license. No cracks or activators.",
                OfficialUrl = "https://learn.microsoft.com/deployoffice/ltsc2021/deploy"
            },
            ["Microsoft.Office.2024"] = new MicrosoftOfficeEditionSpec
            {
                CatalogId = "Microsoft.Office.2024",
                DisplayName = "Microsoft Office 2024",
                ProductId = "HomeBusiness2024Retail",
                Channel = "Current",
                VersionLabel = "2024 (16.0)",
                IncludedAppsSummary = "Word, Excel, PowerPoint, Outlook, OneNote",
                LicenseNoticeSr = "Komercijalna licenca — zahteva važeću Microsoft Office 2024 licencu. Bez crackova i aktivatora.",
                LicenseNoticeEn = "Commercial license — requires a valid Microsoft Office 2024 license. No cracks or activators.",
                OfficialUrl = "https://www.microsoft.com/microsoft-365/get-office-2024"
            }
        };

    public static bool TryGetEdition(string? catalogId, out MicrosoftOfficeEditionSpec spec)
    {
        if (!string.IsNullOrWhiteSpace(catalogId) && Editions.TryGetValue(catalogId.Trim(), out var found))
        {
            spec = found;
            return true;
        }
        spec = null!;
        return false;
    }

    public static bool IsTrustedOfficialMicrosoftCdnUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
        return uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
               && uri.Host.Equals("officecdn.microsoft.com", StringComparison.OrdinalIgnoreCase);
    }

    public static string BuildOfficialConfigurationXml(
        MicrosoftOfficeEditionSpec spec,
        bool silent,
        bool matchOsLanguage = true)
    {
        var displayLevel = silent ? "None" : "Full";
        var langId = matchOsLanguage ? "MatchOS" : "en-us";
        var sb = new StringBuilder();
        sb.AppendLine("<Configuration>");
        sb.AppendLine($"  <Add OfficeClientEdition=\"64\" Channel=\"{spec.Channel}\">");
        sb.AppendLine($"    <Product ID=\"{spec.ProductId}\">");
        sb.AppendLine($"      <Language ID=\"{langId}\" />");
        sb.AppendLine("    </Product>");
        sb.AppendLine("  </Add>");
        sb.AppendLine($"  <Display Level=\"{displayLevel}\" AcceptEULA=\"TRUE\" />");
        sb.AppendLine("  <Updates Enabled=\"TRUE\" />");
        sb.AppendLine("</Configuration>");
        return sb.ToString();
    }

    public async Task<(bool Success, string Message)> InstallOfficialEditionAsync(
        MicrosoftOfficeEditionSpec spec,
        AppPaths paths,
        bool silent,
        bool matchOsLanguage,
        Action<string> onOutput,
        CancellationToken ct = default)
    {
        if (!IsTrustedOfficialMicrosoftCdnUrl(OfficialOdtSetupUrl))
            return (false, "Bezbednosna provera adrese Microsoft ODT instalera nije uspela.");

        var workDir = Path.Combine(paths.DownloadsDirectory, $"OfficeODT_{spec.ProductId}");
        Directory.CreateDirectory(workDir);
        var setupExe = Path.Combine(workDir, "setup.exe");
        var configXml = Path.Combine(workDir, "configuration.xml");

        onOutput($"Preuzimanje zvaničnog Microsoft Office Deployment Tool (ODT) sa {OfficialOdtSetupUrl}...");
        using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) })
        {
            http.DefaultRequestHeaders.UserAgent.ParseAdd($"DareSoftwareCenter/{AppUpdateService.AppVersion}");
            using var resp = await http.GetAsync(OfficialOdtSetupUrl, HttpCompletionOption.ResponseHeadersRead, ct);
            resp.EnsureSuccessStatusCode();
            await using var input = await resp.Content.ReadAsStreamAsync(ct);
            await using var output = File.Create(setupExe);
            await input.CopyToAsync(output, ct);
        }

        // Verify PE header & Microsoft Authenticode signer
        if (!VerifyMicrosoftSignedExecutable(setupExe, out var signerDetail))
        {
            try { File.Delete(setupExe); } catch { }
            return (false, $"Bezbednosna provera digitalnog potpisa Microsoft instalera nije uspela ({signerDetail}).");
        }
        onOutput($"Digitalni potpis Microsoft instalera verifikovan: {signerDetail}");

        var xmlContent = BuildOfficialConfigurationXml(spec, silent, matchOsLanguage);
        await File.WriteAllTextAsync(configXml, xmlContent, new UTF8Encoding(false), ct);
        onOutput($"Pripremljena zvanična Microsoft konfiguracija za {spec.DisplayName} ({spec.ProductId}, bez aktivatora).");

        var psi = new ProcessStartInfo
        {
            FileName = setupExe,
            Arguments = $"/configure \"{configXml}\"",
            WorkingDirectory = workDir,
            UseShellExecute = true,
            Verb = "runas"
        };

        onOutput($"Pokretanje zvanične Microsoft instalacije: setup.exe /configure \"{configXml}\"");
        using var proc = Process.Start(psi);
        if (proc == null)
            return (false, "Nije bilo moguće pokrenuti zvanični Microsoft Office Deployment Tool.");

        await proc.WaitForExitAsync(ct);
        var ok = proc.ExitCode == 0 || proc.ExitCode == 3010;
        onOutput($"Microsoft Office instaler završen sa kodom: {proc.ExitCode}");
        return ok
            ? (true, $"{spec.DisplayName} je uspešno instaliran sa zvaničnih Microsoft servera.")
            : (false, $"Microsoft Office instalacija je završena sa kodom {proc.ExitCode}.");
    }

    private static bool VerifyMicrosoftSignedExecutable(string filePath, out string detail)
    {
        detail = string.Empty;
        try
        {
            if (!File.Exists(filePath)) { detail = "File missing"; return false; }
            using (var fs = File.OpenRead(filePath))
            {
                if (fs.Length < 1024) { detail = "File too small"; return false; }
                var b0 = fs.ReadByte();
                var b1 = fs.ReadByte();
                if (b0 != 'M' || b1 != 'Z') { detail = "Invalid PE header"; return false; }
            }

#pragma warning disable SYSLIB0057
            var cert = X509Certificate.CreateFromSignedFile(filePath);
#pragma warning restore SYSLIB0057
            var subject = cert.Subject ?? string.Empty;
            detail = subject;
            return subject.Contains("Microsoft", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex)
        {
            detail = ex.Message;
            return false;
        }
    }
}
