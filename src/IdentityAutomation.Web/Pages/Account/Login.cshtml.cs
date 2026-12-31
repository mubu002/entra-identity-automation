using System.Security.Claims;
using IdentityAutomation.Web.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;

namespace IdentityAutomation.Web.Pages.Account;

[AllowAnonymous]
public sealed class LoginModel : PageModel
{
    private readonly AuthOptions _auth;

    public LoginModel(IOptions<AuthOptions> auth)
    {
        _auth = auth.Value;
    }

    public IReadOnlyList<DemoPersona> Personas { get; } = DemoPersonas.All;
    public string? Error { get; private set; }

    public IActionResult OnGet()
    {
        if (!IsDemo())
        {
            return Redirect("/MicrosoftIdentity/Account/SignIn");
        }

        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToPage("/Index");
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string personaId)
    {
        if (!IsDemo())
        {
            return Redirect("/MicrosoftIdentity/Account/SignIn");
        }

        var persona = DemoPersonas.Find(personaId);
        if (persona is null)
        {
            Error = "Unknown persona.";
            return Page();
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, persona.Id),
            new(ClaimTypes.Name, persona.DisplayName),
            new(ClaimTypes.Email, persona.Email),
            new(ClaimTypes.Role, persona.Role),
            new("preferred_username", persona.Email)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity));

        return RedirectToPage("/Index");
    }

    private bool IsDemo() =>
        string.Equals(_auth.Mode, AuthModes.Demo, StringComparison.OrdinalIgnoreCase);
}
