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

if (string.Equals(authMode, AuthModes.Demo, StringComparison.OrdinalIgnoreCase))
{
    builder.Configuration["Directory:Mode"] = "Mock";
}

builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<DemoVisitorAccessor>();
builder.Services.AddSingleton<IDemoVisitorAccessor>(sp => sp.GetRequiredService<DemoVisitorAccessor>());
builder.Services.AddIdentityAutomationInfrastructure(builder.Configuration, sqlite);
builder.Services.AddSingleton<IdentityAutomation.Infrastructure.Demo.IDemoVisitorIdAccessor>(sp =>
    sp.GetRequiredService<DemoVisitorAccessor>());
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

builder.Services.AddSingleton<DemoGateRateLimiter>();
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

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers["Content-Security-Policy"] = "default-src 'self'; style-src 'self'; img-src 'self'; frame-ancestors 'none'";
    context.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    await next();
});

app.Use(async (context, next) =>
{
    if (!context.Request.Cookies.TryGetValue(DemoVisitor.CookieName, out var visitorId) ||
        string.IsNullOrWhiteSpace(visitorId) ||
        visitorId.Length > 64)
    {
        visitorId = Guid.NewGuid().ToString("N");
        context.Response.Cookies.Append(DemoVisitor.CookieName, visitorId, new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            SameSite = SameSiteMode.Lax,
            Secure = context.Request.IsHttps
        });
    }

    context.Items[DemoVisitor.ItemKey] = visitorId;
    await next();
});

app.UseStaticFiles();
app.Use(async (context, next) =>
{
    var configuration = context.RequestServices.GetRequiredService<IConfiguration>();
    var environment = context.RequestServices.GetRequiredService<IHostEnvironment>();
    var password = DemoGate.ReadPassword(configuration);
    if (!DemoGate.IsRequired(environment, configuration) || IsGateExempt(context.Request.Path))
    {
        await next();
        return;
    }

    if (!string.IsNullOrWhiteSpace(password) &&
        DemoGate.ValidateTicket(password, context.Request.Cookies[DemoGate.CookieName]))
    {
        await next();
        return;
    }

    if (context.Request.Path.StartsWithSegments("/api"))
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return;
    }

    context.Response.Redirect("/Gate");
});
app.Use(async (context, next) =>
{
    if (HttpMethods.IsPost(context.Request.Method) &&
        (context.Request.Path.StartsWithSegments("/api/lifecycle") ||
         context.Request.Path.StartsWithSegments("/Lifecycle")))
    {
        var limiter = context.RequestServices.GetRequiredService<DemoGateRateLimiter>();
        var key = "lifecycle:" + (context.Connection.RemoteIpAddress?.ToString() ?? "unknown");
        if (limiter.IsBlocked(key))
        {
            context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            return;
        }

        limiter.RecordFailure(key);
    }

    await next();
});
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

    private static bool IsGateExempt(PathString path) =>
        path.StartsWithSegments("/Gate") ||
        path.StartsWithSegments("/health") ||
        path.StartsWithSegments("/css") ||
        path.StartsWithSegments("/favicon.ico");
}
