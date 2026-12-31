namespace IdentityAutomation.Domain.Users;

public sealed class LicenseSku
{
    public required string SkuId { get; init; }
    public required string SkuPartNumber { get; init; }
    public required string DisplayName { get; init; }
}
