using IdentityAutomation.Web.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IdentityAutomation.Web.Pages;

[AllowAnonymous]
public sealed class GateModel : PageModel
{
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _environment;
    private readonly DemoGateRateLimiter _rateLimiter;

    public GateModel(IConfiguration configuration, IHostEnvironment environment, DemoGateRateLimiter rateLimiter)
    {
        _configuration = configuration;
        _environment = environment;
        _rateLimiter = rateLimiter;
    }

    [BindProperty]
    public string Password { get; set; } = string.Empty;

    public string? Error { get; private set; }
    public bool GateEnabled { get; private set; }

    public IActionResult OnGet()
    {
        GateEnabled = DemoGate.IsEnabled(_configuration);
        if (!DemoGate.IsRequired(_environment, _configuration))
        {
            return RedirectToPage("/Account/Login");
        }

        if (GateEnabled && HasValidCookie())
        {
            return RedirectToPage("/Account/Login");
        }

        return Page();
    }

    public IActionResult OnPost()
    {
        GateEnabled = DemoGate.IsEnabled(_configuration);
        var password = DemoGate.ReadPassword(_configuration);
        if (!GateEnabled || string.IsNullOrWhiteSpace(password))
        {
            Error = "The demo password is not configured yet.";
            return Page();
        }

        var key = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        if (_rateLimiter.IsBlocked(key))
        {
            Error = "Too many attempts. Try again later.";
            return Page();
        }

        if (!DemoGate.PasswordsMatch(password, Password ?? string.Empty))
        {
            _rateLimiter.RecordFailure(key);
            Error = "That password is not correct.";
            return Page();
        }

        _rateLimiter.Reset(key);
        Response.Cookies.Append(DemoGate.CookieName, DemoGate.CreateTicket(password), new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            SameSite = SameSiteMode.Lax,
            Secure = Request.IsHttps,
            MaxAge = TimeSpan.FromHours(12)
        });

        return RedirectToPage("/Account/Login");
    }

    private bool HasValidCookie()
    {
        var password = DemoGate.ReadPassword(_configuration);
        return !string.IsNullOrWhiteSpace(password) &&
               DemoGate.ValidateTicket(password, Request.Cookies[DemoGate.CookieName]);
    }
}
