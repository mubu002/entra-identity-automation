using IdentityAutomation.Domain.Users;

namespace IdentityAutomation.Domain.Access;

public sealed record AccessPackage(
    JobFunction Function,
    IReadOnlyList<string> GroupIds,
    IReadOnlyList<string> LicenseSkuIds);
