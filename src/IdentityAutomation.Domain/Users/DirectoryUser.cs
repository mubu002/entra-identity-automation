namespace IdentityAutomation.Domain.Users;

public sealed class DirectoryUser
{
    public required string Id { get; init; }
    public required string UserPrincipalName { get; set; }
    public required string DisplayName { get; set; }
    public string GivenName { get; set; } = string.Empty;
    public string Surname { get; set; } = string.Empty;
    public string JobTitle { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public string Mail { get; set; } = string.Empty;
    public bool AccountEnabled { get; set; } = true;
    public JobFunction Function { get; set; } = JobFunction.Employee;
    public DateTimeOffset? DisabledAt { get; set; }
    public int SessionRevocationCount { get; set; }
    public HashSet<string> GroupIds { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> LicenseSkuIds { get; } = new(StringComparer.OrdinalIgnoreCase);

    public DirectoryUser Clone()
    {
        var copy = new DirectoryUser
        {
            Id = Id,
            UserPrincipalName = UserPrincipalName,
            DisplayName = DisplayName,
            GivenName = GivenName,
            Surname = Surname,
            JobTitle = JobTitle,
            Department = Department,
            Mail = Mail,
            AccountEnabled = AccountEnabled,
            Function = Function,
            DisabledAt = DisabledAt,
            SessionRevocationCount = SessionRevocationCount
        };

        foreach (var groupId in GroupIds)
        {
            copy.GroupIds.Add(groupId);
        }

        foreach (var sku in LicenseSkuIds)
        {
            copy.LicenseSkuIds.Add(sku);
        }

        return copy;
    }
}
