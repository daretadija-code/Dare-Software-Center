namespace DareSoftwareCenter.Models;

public sealed class AppSettings
{
    // PERMANENT RULE: ENGLISH IS THE DEFAULT LANGUAGE OF DARE SOFTWARE CENTER.
    // On first launch (when no existing settings.json specifies another language),
    // Dare Software Center always starts in English regardless of OS locale or country.
    public string Language { get; set; } = "en";
    public bool SilentInstall { get; set; } = true;
    public string InstallScope { get; set; } = "default"; // default | user | machine
    public double FontScale { get; set; } = 1.0; // 1.0 | 1.15 | 1.3
    public bool HighContrastOverride { get; set; }
    public bool AnnounceProgressUpdates { get; set; } = true;
    public bool AutoCheckUpdatesOnStartup { get; set; } = true;
    public bool AutoCheckAppUpdatesOnStartup { get; set; } = true;
    public bool UseSystemLanguageForInstalledApps { get; set; } = true;
    public int MaxSearchResults { get; set; } = 500;

    // 30-tab Settings system (modeled after Dare World Radio)
    public bool RememberLastSettingsTab { get; set; } = true;
    public int LastSettingsTabIndex { get; set; }
    public List<string> DisabledSettingsTabs { get; set; } = new();

    // App Updates, What's New & Statistics options
    public string UpdateCheckInterval { get; set; } = "Startup"; // Startup | Daily | Weekly
    public bool VerifyUpdateSha256Strict { get; set; } = true;
    public bool KeepPreUpdateBackup { get; set; } = true;
    public bool ShowWhatsNewAfterUpdate { get; set; } = true;
    public bool AutoLoadDownloadStats { get; set; } = true;
    public bool IncludePrereleasesInStats { get; set; }

    // Accessibility, Safety, Layout & Diagnostics options
    public bool ShowAccessibilityInfoInLists { get; set; } = true;
    public bool ConfirmBeforeInstall { get; set; } = true;
    public bool ConfirmBeforeUninstall { get; set; } = true;
    public bool ConfirmBeforeExternalLinks { get; set; }
    public bool AutoCleanOldUpdateArtifacts { get; set; } = true;
    public bool VerboseDiagnosticLogging { get; set; }
    public string DefaultStartupPage { get; set; } = "Home";
    public bool RememberLastPage { get; set; }
    public bool CompactMode { get; set; }
    public bool EnhancedFocusIndicator { get; set; } = true;
    public int NetworkTimeoutSeconds { get; set; } = 18;
    public string PreferredCatalogSort { get; set; } = "relevance";
    public string PreferredCategorySort { get; set; } = "default";
    public bool PreferQuietRegistryUninstall { get; set; } = true;
    public bool AutoClearCompletedTasks { get; set; }
}
