using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;

namespace DareSoftwareCenter.Localization;

public sealed class LocalizationService : INotifyPropertyChanged
{
    private static readonly Lazy<LocalizationService> _instance = new(() => new LocalizationService());
    public static LocalizationService Instance => _instance.Value;

    /// <summary>
    /// Exact 27 languages supported by Dare World Radio (kept in strict 1:1 parity).
    /// </summary>
    public static readonly IReadOnlyList<LanguageOption> SupportedLanguages =
    [
        new("en", "English"),
        new("sr-Latn", "Srpski (latinica)"),
        new("sr-Cyrl", "Српски (ћирилица)"),
        new("de", "Deutsch"),
        new("fr", "Français"),
        new("es", "Español"),
        new("it", "Italiano"),
        new("ru", "Русский"),
        new("hr", "Hrvatski"),
        new("bs", "Bosanski"),
        new("sl", "Slovenščina"),
        new("mk", "Македонски"),
        new("sv", "Svenska"),
        new("nl", "Nederlands"),
        new("cs", "Čeština"),
        new("hu", "Magyar"),
        new("uk", "Українська"),
        new("zh-CN", "中文"),
        new("ar", "العربية", IsRightToLeft: true),
        new("ja", "日本語"),
        new("pt", "Português"),
        new("pl", "Polski"),
        new("tr", "Türkçe"),
        new("bg", "Български"),
        new("ro", "Română"),
        new("el", "Ελληνικά"),
        new("sq", "Shqip")
    ];

    /// <summary>
    /// PERMANENT RULE: ENGLISH IS THE DEFAULT LANGUAGE OF DARE SOFTWARE CENTER.
    /// </summary>
    public const string DefaultLanguageCode = "en";

    private Dictionary<string, string> _strings = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string> _englishFallbackStrings = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string> _serbianFallbackStrings = new(StringComparer.OrdinalIgnoreCase);

    public string CurrentLanguage { get; private set; } = DefaultLanguageCode;
    public bool IsRightToLeft => IsRightToLeftLanguage(CurrentLanguage);
    public FlowDirection CurrentFlowDirection =>
        IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
    public string CurrentFontFamilyName => GetPreferredFontFamilyName(CurrentLanguage);
    public FontFamily CurrentFontFamily => new(CurrentFontFamilyName);
    public XmlLanguage CurrentXmlLanguage => ResolveXmlLanguage(CurrentLanguage);

    public IReadOnlyList<LanguageOption> AvailableLanguages { get; private set; } = Array.Empty<LanguageOption>();

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler? LanguageChanged;

    private LocalizationService()
    {
        DiscoverLanguages();
        LoadLanguage(DefaultLanguageCode);
    }

    public static bool IsRightToLeftLanguage(string? languageCode)
    {
        if (string.IsNullOrWhiteSpace(languageCode)) return false;
        var norm = languageCode.Trim().ToLowerInvariant();
        return norm == "ar" || norm.StartsWith("ar-", StringComparison.Ordinal);
    }

    public static string GetPreferredFontFamilyName(string? languageCode)
    {
        var norm = (languageCode ?? "en").Trim().ToLowerInvariant();
        if (norm.StartsWith("zh", StringComparison.Ordinal))
            return "Microsoft YaHei UI, Microsoft YaHei, SimHei, Segoe UI";
        if (norm.StartsWith("ja", StringComparison.Ordinal))
            return "Yu Gothic UI, Meiryo UI, Meiryo, MS UI Gothic, Segoe UI";
        return "Segoe UI, Tahoma, Arial";
    }

    public static XmlLanguage ResolveXmlLanguage(string? languageCode)
    {
        try
        {
            return XmlLanguage.GetLanguage(string.IsNullOrWhiteSpace(languageCode) ? "en" : languageCode);
        }
        catch
        {
            return XmlLanguage.GetLanguage("en");
        }
    }

    /// <summary>
    /// Detects the best matching supported UI language from the Windows OS UI culture,
    /// handling regional variants (e.g. sr-Cyrl-RS, sr-Latn-BA, zh-Hans-CN, ar-SA, pt-BR, es-MX).
    /// Falls back to English ("en") when Windows uses an unsupported language.
    /// </summary>
    public static string DetectSystemLanguageCode(CultureInfo? uiCulture = null)
    {
        var culture = uiCulture ?? CultureInfo.CurrentUICulture;
        if (culture is null) return "en";

        var name = culture.Name.Trim().ToLowerInvariant();
        var twoLetter = culture.TwoLetterISOLanguageName.Trim().ToLowerInvariant();

        if (twoLetter == "sr" || name.StartsWith("sr-", StringComparison.Ordinal))
        {
            if (name.Contains("cyrl", StringComparison.Ordinal))
                return "sr-Cyrl";
            return "sr-Latn";
        }

        if (twoLetter == "zh" || name.StartsWith("zh-", StringComparison.Ordinal))
            return "zh-CN";

        return twoLetter switch
        {
            "en" => "en",
            "de" => "de",
            "fr" => "fr",
            "es" => "es",
            "it" => "it",
            "ru" => "ru",
            "hr" => "hr",
            "bs" => "bs",
            "sl" => "sl",
            "mk" => "mk",
            "sv" => "sv",
            "nl" => "nl",
            "cs" => "cs",
            "hu" => "hu",
            "uk" => "uk",
            "ar" => "ar",
            "ja" => "ja",
            "pt" => "pt",
            "pl" => "pl",
            "tr" => "tr",
            "bg" => "bg",
            "ro" => "ro",
            "el" => "el",
            "sq" => "sq",
            _ => "en"
        };
    }

    public static string NormalizeLanguageCode(string? languageCode)
    {
        if (string.IsNullOrWhiteSpace(languageCode)) return DefaultLanguageCode;
        var trimmed = languageCode.Trim();
        var exact = SupportedLanguages.FirstOrDefault(l => l.Code.Equals(trimmed, StringComparison.OrdinalIgnoreCase));
        if (exact is not null) return exact.Code;

        try
        {
            return DetectSystemLanguageCode(CultureInfo.GetCultureInfo(trimmed));
        }
        catch
        {
            return DefaultLanguageCode;
        }
    }

    public string GetLanguageDisplayName(string? languageCode)
    {
        var normalized = NormalizeLanguageCode(languageCode);
        var match = AvailableLanguages.FirstOrDefault(l => l.Code.Equals(normalized, StringComparison.OrdinalIgnoreCase))
                    ?? SupportedLanguages.FirstOrDefault(l => l.Code.Equals(normalized, StringComparison.OrdinalIgnoreCase));
        return match?.DisplayName ?? normalized;
    }

    public string this[string key]
    {
        get
        {
            if (_strings.TryGetValue(key, out var val) && !string.IsNullOrWhiteSpace(val))
                return val;
            if (_englishFallbackStrings.TryGetValue(key, out var enFb) && !string.IsNullOrWhiteSpace(enFb))
                return enFb;
            if (_serbianFallbackStrings.TryGetValue(key, out var srFb) && !string.IsNullOrWhiteSpace(srFb))
                return srFb;
            return key;
        }
    }

    public string Format(string key, params object[] args)
    {
        var template = this[key];
        try
        {
            return string.Format(template, args);
        }
        catch
        {
            return template;
        }
    }

    public void DiscoverLanguages()
    {
        var list = new List<LanguageOption>();
        var locDir = GetLocalizationDirectory();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Preserve canonical Dare World Radio order for all 27 built-in languages
        foreach (var builtIn in SupportedLanguages)
        {
            var file = Path.Combine(locDir, $"Strings.{builtIn.Code}.json");
            var display = builtIn.DisplayName;
            if (File.Exists(file))
            {
                try
                {
                    var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file));
                    if (dict != null && dict.TryGetValue("Language.DisplayName", out var customName) && !string.IsNullOrWhiteSpace(customName))
                        display = customName;
                }
                catch { }
            }
            list.Add(new LanguageOption(builtIn.Code, display, builtIn.IsRightToLeft));
            seen.Add(builtIn.Code);
        }

        // Also discover any extra user-supplied Strings.<code >.json files
        if (Directory.Exists(locDir))
        {
            foreach (var file in Directory.GetFiles(locDir, "Strings.*.json").OrderBy(f => f))
            {
                var fileName = Path.GetFileNameWithoutExtension(file);
                if (!fileName.StartsWith("Strings.", StringComparison.OrdinalIgnoreCase)) continue;
                var code = fileName.Substring("Strings.".Length);
                if (string.IsNullOrWhiteSpace(code) || !seen.Add(code)) continue;

                var display = code;
                try
                {
                    var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file));
                    if (dict != null && dict.TryGetValue("Language.DisplayName", out var customName) && !string.IsNullOrWhiteSpace(customName))
                        display = customName;
                }
                catch { }

                list.Add(new LanguageOption(code, display, IsRightToLeftLanguage(code)));
            }
        }

        AvailableLanguages = list;
    }

    public bool LoadLanguage(string languageCode)
    {
        var locDir = GetLocalizationDirectory();
        var normalized = NormalizeLanguageCode(languageCode);

        _englishFallbackStrings = LoadDictionary(Path.Combine(locDir, "Strings.en.json"));
        _serbianFallbackStrings = LoadDictionary(Path.Combine(locDir, "Strings.sr-Latn.json"));

        var path = Path.Combine(locDir, $"Strings.{normalized}.json");
        var loaded = LoadDictionary(path);

        if (loaded.Count > 0)
        {
            _strings = loaded;
            CurrentLanguage = normalized;
            NotifyLanguageChanged();
            return true;
        }

        // Fallback gracefully if target file is missing
        if (_englishFallbackStrings.Count > 0)
        {
            _strings = new Dictionary<string, string>(_englishFallbackStrings, StringComparer.OrdinalIgnoreCase);
            CurrentLanguage = "en";
            NotifyLanguageChanged();
            return false;
        }

        if (_serbianFallbackStrings.Count > 0)
        {
            _strings = new Dictionary<string, string>(_serbianFallbackStrings, StringComparer.OrdinalIgnoreCase);
            CurrentLanguage = "sr-Latn";
            NotifyLanguageChanged();
            return false;
        }

        CurrentLanguage = normalized;
        NotifyLanguageChanged();
        return false;
    }

    private void NotifyLanguageChanged()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentLanguage)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsRightToLeft)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentFlowDirection)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentFontFamilyName)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentFontFamily)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentXmlLanguage)));
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    private static Dictionary<string, string> LoadDictionary(string path)
    {
        if (!File.Exists(path))
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path));
            if (dict != null)
                return new Dictionary<string, string>(dict, StringComparer.OrdinalIgnoreCase);
        }
        catch { }

        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    public static string GetLocalizationDirectory()
    {
        var baseDir = AppContext.BaseDirectory;
        return Path.Combine(baseDir, "Localization");
    }
}

public sealed record LanguageOption(string Code, string DisplayName, bool IsRightToLeft = false)
{
    public override string ToString() => DisplayName;
}
