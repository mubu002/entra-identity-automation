using IdentityAutomation.Domain.Identity;

namespace IdentityAutomation.Web.Auth;

public sealed record DemoPersona(
    string Id,
    string DisplayName,
    string Email,
    string Role,
    string Title,
    string Summary);

public static class DemoPersonas
{
    public static readonly DemoPersona ITAdmin = new(
        "aaaaaaaa-0001-0001-0001-000000000001",
        "Sigrid Haugen",
        "sigrid.haugen@nordlys.example",
        AppRoles.ITAdmin,
        "IT Operations Lead",
        "Can onboard, move and offboard users, and read the immutable audit log.");

    public static readonly DemoPersona HRManager = new(
        "aaaaaaaa-0001-0001-0001-000000000002",
        "Henrik Dahl",
        "henrik.dahl@nordlys.example",
        AppRoles.HRManager,
        "HR Business Partner",
        "Can start joiner, mover and leaver flows. Cannot open the audit log.");

    public static readonly DemoPersona Employee = new(
        "aaaaaaaa-0001-0001-0001-000000000003",
        "Nora Vik",
        "nora.vik@nordlys.example",
        AppRoles.Employee,
        "Advisor",
        "Read-only directory access. Lifecycle actions are denied.");

    public static IReadOnlyList<DemoPersona> All { get; } = [ITAdmin, HRManager, Employee];

    public static DemoPersona? Find(string id) =>
        All.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));
}
