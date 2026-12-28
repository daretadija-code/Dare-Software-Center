namespace DareSoftwareCenter.Models;

public sealed class PackageDetails
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string Publisher { get; set; } = string.Empty;
    public string PublisherUrl { get; set; } = string.Empty;
    public string Homepage { get; set; } = string.Empty;
    public string License { get; set; } = string.Empty;
    public string LicenseUrl { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string ShortDescription { get; set; } = string.Empty;
    public string Tags { get; set; } = string.Empty;
    public string InstallerType { get; set; } = string.Empty;
    public string InstallerUrl { get; set; } = string.Empty;
    public string InstallerSha256 { get; set; } = string.Empty;
    public string SilentSwitches { get; set; } = string.Empty;
    public string ReleaseNotes { get; set; } = string.Empty;
    public string SourceNote { get; set; } = string.Empty;
}
