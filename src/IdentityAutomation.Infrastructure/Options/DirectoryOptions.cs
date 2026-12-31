namespace IdentityAutomation.Infrastructure.Options;

public sealed class DirectoryOptions
{
    public const string SectionName = "Directory";

    /// <summary>
    /// Mock uses the in-memory seeded directory. Graph calls Microsoft Graph.
    /// </summary>
    public string Mode { get; set; } = "Mock";
}

public sealed class GraphDirectoryOptions
{
    public const string SectionName = "Graph";

    public string TenantId { get; set; } = string.Empty;
    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;
    public string Domain { get; set; } = "contoso.onmicrosoft.com";
}
