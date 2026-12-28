using System.ComponentModel;
using System.IO;
using System.Text.Json;

namespace DareSoftwareCenter.Localization;

public sealed class LocalizationService : INotifyPropertyChanged
{
    private static readonly Lazy<LocalizationService> _instance = new(() => new LocalizationService());
    public static LocalizationService Instance => _instance.Value;

    private Dictionary<string, string> _strings = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string> _fallbackStrings = new(StringComparer.OrdinalIgnoreCase);

    public string CurrentLanguage { get; private set; } = "sr-Latn";

    public IReadOnlyList<LanguageOption> AvailableLanguages { get; private set; } = Array.Empty<LanguageOption>();

    public event PropertyChangedEventHandler? PropertyChanged;

    private LocalizationService()
    {
        DiscoverLanguages();
        LoadLanguage("sr-Latn");
    }

    public string this[string key]
    {
        get
        {
            if (_strings.TryGetValue(key, out var val) && !string.IsNullOrEmpty(val))
                return val;
            if (_fallbackStrings.TryGetValue(key, out var fb) && !string.IsNullOrEmpty(fb))
                return fb;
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
        if (Directory.Exists(locDir))
        {
            foreach (var file in Directory.GetFiles(locDir, "Strings.*.json").OrderBy(f => f))
            {
                var fileName = Path.GetFileNameWithoutExtension(file); // Strings.sr-Latn
                var code = fileName.Substring("Strings.".Length);
                var display = code switch
                {
                    "sr-Latn" => "Srpski (latinica)",
                    "en" => "English",
                    _ => code
                };
                try
                {
                    var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file));
                    if (dict != null && dict.TryGetValue("Language.DisplayName", out var customName) && !string.IsNullOrWhiteSpace(customName))
                        display = customName;
                }
                catch { }
                list.Add(new LanguageOption(code, display));
            }
        }

        if (list.Count == 0)
        {
            list.Add(new LanguageOption("sr-Latn", "Srpski (latinica)"));
            list.Add(new LanguageOption("en", "English"));
        }

        AvailableLanguages = list;
    }

    public bool LoadLanguage(string languageCode)
    {
        var locDir = GetLocalizationDirectory();
        var fallbackPath = Path.Combine(locDir, "Strings.sr-Latn.json");
        if (File.Exists(fallbackPath))
        {
            try
            {
                _fallbackStrings = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(fallbackPath))
                    ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }
            catch
            {
                _fallbackStrings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }
        }

        var path = Path.Combine(locDir, $"Strings.{languageCode}.json");
        if (!File.Exists(path))
        {
            path = fallbackPath;
            languageCode = "sr-Latn";
        }

        if (File.Exists(path))
        {
            try
            {
                var loaded = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path));
                if (loaded != null)
                {
                    _strings = new Dictionary<string, string>(loaded, StringComparer.OrdinalIgnoreCase);
                    CurrentLanguage = languageCode;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentLanguage)));
                    return true;
                }
            }
            catch { }
        }

        CurrentLanguage = languageCode;
        return false;
    }

    public static string GetLocalizationDirectory()
    {
        var baseDir = AppContext.BaseDirectory;
        var direct = Path.Combine(baseDir, "Localization");
        if (Directory.Exists(direct))
            return direct;
        return direct;
    }
}

public sealed record LanguageOption(string Code, string DisplayName)
{
    public override string ToString() => DisplayName;
}
