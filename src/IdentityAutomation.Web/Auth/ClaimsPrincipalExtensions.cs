using System.Security.Claims;
using IdentityAutomation.Application.Lifecycle;
using IdentityAutomation.Domain.Identity;

namespace IdentityAutomation.Web.Auth;

public static class ClaimsPrincipalExtensions
{
    public static Actor ToActor(this ClaimsPrincipal user)
    {
        var id = user.FindFirstValue(ClaimTypes.NameIdentifier)
                 ?? user.FindFirstValue("oid")
                 ?? user.Identity?.Name
                 ?? "unknown";
        var name = user.Identity?.Name ?? user.FindFirstValue("name") ?? id;
        var role = AppRoles.All.FirstOrDefault(user.IsInRole) ?? AppRoles.Employee;
        return new Actor(id, name, role);
    }
}
