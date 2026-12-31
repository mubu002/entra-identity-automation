using IdentityAutomation.Domain.Identity;
using IdentityAutomation.Infrastructure;
using IdentityAutomation.Web.Auth;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Identity.Web;
using Microsoft.Identity.Web.UI;

var builder = WebApplication.CreateBuilder(args);

var authMode = ResolveAuthMode(builder.Configuration);
builder.Services.Configure<AuthOptions>(builder.Configuration.GetSection(AuthOptions.SectionName));
builder.Services.PostConfigure<AuthOptions>(options => options.Mode = authMode);

var dataDirectory = Path.Combine(builder.Environment.ContentRootPath, "App_Data");
Directory.CreateDirectory(dataDirectory);
var sqlite = builder.Configuration.GetConnectionString("Audit")
             ?? $"Data Source={Path.Combine(dataDirectory, "identity-automation.db")}";

builder.Services.AddIdentityAutomationInfrastructure(builder.Configuration, sqlite);
builder.Services.AddTransient<Microsoft.AspNetCore.Authentication.IClaimsTransformation, AppRoleClaimsTransformation>();

if (string.Equals(authMode, AuthModes.EntraId, StringComparison.OrdinalIgnoreCase))
{
    builder.Services
        .AddAuthentication(OpenIdConnectDefaults.AuthenticationScheme)
        .AddMicrosoftIdentityWebApp(builder.Configuration.GetSection("AzureAd"));

    builder.Services.AddRazorPages()
        .AddMicrosoftIdentityUI();
}
else
{
    builder.Services
        .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
        .AddCookie(options =>
        {
            options.LoginPath = "/Account/Login";
            options.LogoutPath = "/Account/Logout";
            options.AccessDeniedPath = "/Account/AccessDenied";
            options.Cookie.Name = "IdentityAutomation.Demo";
            options.SlidingExpiration = true;
            options.Events.OnRedirectToLogin = context =>
            {
                if (context.Request.Path.StartsWithSegments("/api"))
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                }

                context.Response.Redirect(context.RedirectUri);
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = context =>
            {
                if (context.Request.Path.StartsWithSegments("/api"))
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                }

                context.Response.Redirect(context.RedirectUri);
                return Task.CompletedTask;
            };
        });

    builder.Services.AddRazorPages();
}

builder.Services.AddControllersWithViews();
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();

    options.AddPolicy(AuthorizationPolicies.CanManageLifecycle, policy =>
        policy.RequireRole(AppRoles.HRManager, AppRoles.ITAdmin));

    options.AddPolicy(AuthorizationPolicies.CanViewAudit, policy =>
        policy.RequireRole(AppRoles.ITAdmin));
});

var app = builder.Build();

await app.Services.EnsureIdentityAutomationDatabaseAsync();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
}

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
app.MapControllers();
app.MapRazorPages();

app.Run();

public partial class Program
{
    internal static string ResolveAuthMode(IConfiguration configuration)
    {
        var fromEnv = configuration["AUTH_MODE"];
        if (!string.IsNullOrWhiteSpace(fromEnv))
        {
            return fromEnv;
        }

        return configuration.GetSection(AuthOptions.SectionName)["Mode"] ?? AuthModes.Demo;
    }
}
