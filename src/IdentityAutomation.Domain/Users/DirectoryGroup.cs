namespace IdentityAutomation.Domain.Users;

public sealed class DirectoryGroup
{
    public required string Id { get; init; }
    public required string DisplayName { get; init; }
    public required string Description { get; init; }
}
