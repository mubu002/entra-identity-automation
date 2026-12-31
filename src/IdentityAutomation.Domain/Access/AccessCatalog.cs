using IdentityAutomation.Domain.Users;

namespace IdentityAutomation.Domain.Access;

/// <summary>
/// Maps a job function to the security groups and licences a joiner receives.
/// Privileged access is never granted automatically; IT admins assign it separately.
/// </summary>
public static class AccessCatalog
{
    public const string AllEmployeesGroupId = "11111111-1111-1111-1111-111111111101";
    public const string HumanResourcesGroupId = "11111111-1111-1111-1111-111111111102";
    public const string InformationTechnologyGroupId = "11111111-1111-1111-1111-111111111103";
    public const string FinanceGroupId = "11111111-1111-1111-1111-111111111104";
    public const string CommunicationsGroupId = "11111111-1111-1111-1111-111111111105";
    public const string PrivilegedAccessGroupId = "11111111-1111-1111-1111-111111111106";

    public const string Microsoft365E3SkuId = "6fd2c87f-b296-42f0-b197-1e91e994b900";
    public const string Microsoft365E5SkuId = "c7df2760-2c81-4ef7-b578-5b5392b571df";

    public static IReadOnlyList<DirectoryGroup> Groups { get; } =
    [
        new() { Id = AllEmployeesGroupId, DisplayName = "All Employees", Description = "Baseline access for every staff member." },
        new() { Id = HumanResourcesGroupId, DisplayName = "HR", Description = "HR systems and personnel records." },
        new() { Id = InformationTechnologyGroupId, DisplayName = "IT Operations", Description = "Service desk and endpoint administration." },
        new() { Id = FinanceGroupId, DisplayName = "Finance", Description = "Finance applications and reporting." },
        new() { Id = CommunicationsGroupId, DisplayName = "Communications", Description = "Intranet and external communications." },
        new() { Id = PrivilegedAccessGroupId, DisplayName = "Privileged Access", Description = "Standing privileged group. Production tenants should use PIM eligible assignments." }
    ];

    public static IReadOnlyList<LicenseSku> Licenses { get; } =
    [
        new() { SkuId = Microsoft365E3SkuId, SkuPartNumber = "ENTERPRISEPACK", DisplayName = "Microsoft 365 E3" },
        new() { SkuId = Microsoft365E5SkuId, SkuPartNumber = "ENTERPRISEPREMIUM", DisplayName = "Microsoft 365 E5" }
    ];

    public static AccessPackage For(JobFunction function) => function switch
    {
        JobFunction.HumanResources => new(function, [AllEmployeesGroupId, HumanResourcesGroupId], [Microsoft365E3SkuId]),
        JobFunction.InformationTechnology => new(function, [AllEmployeesGroupId, InformationTechnologyGroupId], [Microsoft365E5SkuId]),
        JobFunction.Finance => new(function, [AllEmployeesGroupId, FinanceGroupId], [Microsoft365E3SkuId]),
        JobFunction.Communications => new(function, [AllEmployeesGroupId, CommunicationsGroupId], [Microsoft365E3SkuId]),
        _ => new(function, [AllEmployeesGroupId], [Microsoft365E3SkuId])
    };

    public static string DisplayNameForGroup(string groupId) =>
        Groups.FirstOrDefault(g => string.Equals(g.Id, groupId, StringComparison.OrdinalIgnoreCase))?.DisplayName ?? groupId;

    public static string DisplayNameForLicense(string skuId) =>
        Licenses.FirstOrDefault(l => string.Equals(l.SkuId, skuId, StringComparison.OrdinalIgnoreCase))?.DisplayName ?? skuId;
}
