using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;

namespace IdentityAutomation.Web.Auth;

/// <summary>
/// Normalises Entra ID app role claims onto <see cref="ClaimTypes.Role"/> so
/// demo cookies and OIDC tokens share the same authorization policies.
/// </summary>
public sealed class AppRoleClaimsTransformation : IClaimsTransformation
{
    public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity is not ClaimsIdentity identity)
        {
            return Task.FromResult(principal);
        }

        foreach (var claim in principal.FindAll("roles").ToList())
        {
            if (!identity.HasClaim(ClaimTypes.Role, claim.Value))
            {
                identity.AddClaim(new Claim(ClaimTypes.Role, claim.Value));
            }
        }

        return Task.FromResult(principal);
    }
}
