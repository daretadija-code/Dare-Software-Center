using System.Text.RegularExpressions;

namespace DareSoftwareCenter.Services;

/// <summary>
/// Safe, deterministic version comparison for Windows software versions
/// (supports 2/3/4-part semantic versions, calendar versions like 2026.3.3,
/// build suffixes, leading 'v', and avoids false positives on trailing build numbers).
/// </summary>
public static class VersionComparer
{
    private static readonly Regex NumericPrefixRegex = new(
        @"^[vV]?(?<nums>\d+(?:\.\d+){0,4})(?<rest>.*)$",
        RegexOptions.Compiled);

    private static readonly Regex EmbeddedVersionRegex = new(
        @"(?<nums>\d+(?:\.\d+){1,3})",
        RegexOptions.Compiled);

    public sealed record ParsedVersion(long[] Segments, bool IsPrerelease);

    public static bool TryParse(string? raw, out ParsedVersion parsed)
    {
        parsed = new ParsedVersion(Array.Empty<long>(), false);
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var trimmed = raw.Trim();
        if (trimmed.Equals("Unknown", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("Nepoznato", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("Latest", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("<", StringComparison.Ordinal)
            || trimmed.StartsWith(">", StringComparison.Ordinal))
        {
            return false;
        }

        string numPart;
        string rest = string.Empty;

        var m = NumericPrefixRegex.Match(trimmed);
        if (m.Success)
        {
            numPart = m.Groups["nums"].Value;
            rest = m.Groups["rest"].Value;
        }
        else
        {
            var emb = EmbeddedVersionRegex.Match(trimmed);
            if (!emb.Success)
                return false;
            numPart = emb.Groups["nums"].Value;
            rest = trimmed[(emb.Index + emb.Length)..];
        }

        var parts = numPart.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
            return false;

        var segs = new long[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            if (!long.TryParse(parts[i], out segs[i]) || segs[i] < 0)
                return false;
        }

        var isPrerelease = rest.Contains("alpha", StringComparison.OrdinalIgnoreCase)
                           || rest.Contains("beta", StringComparison.OrdinalIgnoreCase)
                           || rest.Contains("-rc", StringComparison.OrdinalIgnoreCase)
                           || rest.Contains(".rc", StringComparison.OrdinalIgnoreCase)
                           || rest.Contains("preview", StringComparison.OrdinalIgnoreCase)
                           || rest.Contains("nightly", StringComparison.OrdinalIgnoreCase)
                           || rest.Contains("dev", StringComparison.OrdinalIgnoreCase);

        parsed = new ParsedVersion(segs, isPrerelease);
        return true;
    }

    /// <summary>
    /// Returns true only when <paramref name="availableVersion"/> is demonstrably newer
    /// than <paramref name="installedVersion"/> with zero false positives on trailing
    /// internal build digits (e.g. installed 2026.3.3.58941 vs catalog 2026.3.3 -> false).
    /// </summary>
    public static bool IsNewer(string? installedVersion, string? availableVersion)
    {
        if (!TryParse(installedVersion, out var cur))
            return false;
        if (!TryParse(availableVersion, out var avail))
            return false;

        // Avoid recommending prerelease over stable
        if (!cur.IsPrerelease && avail.IsPrerelease)
            return false;

        // Guard against incompatible version schemes (e.g. date 20260101 vs semantic 2.4)
        if (cur.Segments.Length > 0 && avail.Segments.Length > 0)
        {
            bool curLooksLikeYyyymmdd = cur.Segments[0] >= 19900101 && cur.Segments[0] <= 21001231;
            bool availLooksLikeYyyymmdd = avail.Segments[0] >= 19900101 && avail.Segments[0] <= 21001231;
            if (curLooksLikeYyyymmdd != availLooksLikeYyyymmdd)
                return false;

            bool curLooksLikeYear = cur.Segments[0] >= 1990 && cur.Segments[0] <= 2100;
            bool availLooksLikeYear = avail.Segments[0] >= 1990 && avail.Segments[0] <= 2100;
            if (curLooksLikeYear && !availLooksLikeYear && avail.Segments[0] < 100)
                return false;
        }

        int commonLen = Math.Min(cur.Segments.Length, avail.Segments.Length);
        for (int i = 0; i < commonLen; i++)
        {
            if (avail.Segments[i] > cur.Segments[i])
                return true;
            if (avail.Segments[i] < cur.Segments[i])
                return false;
        }

        // All shared prefix segments are equal.
        // If available has additional non-zero segments (e.g. installed 3.0 vs available 3.0.1), it's newer.
        if (avail.Segments.Length > cur.Segments.Length)
        {
            for (int i = commonLen; i < avail.Segments.Length; i++)
            {
                if (avail.Segments[i] > 0)
                    return true;
            }
        }

        // If installed has extra trailing build number (e.g. NVDA 2026.3.3.58941 vs 2026.3.3),
        // they represent the same release -> NOT newer.
        if (cur.IsPrerelease && !avail.IsPrerelease)
            return true;

        return false;
    }
}
