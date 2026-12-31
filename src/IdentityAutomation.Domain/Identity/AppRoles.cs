namespace IdentityAutomation.Domain.Identity;

public static class AppRoles
{
    public const string Employee = "Employee";
    public const string HRManager = "HRManager";
    public const string ITAdmin = "ITAdmin";

    public static readonly IReadOnlyList<string> All = [Employee, HRManager, ITAdmin];
}
