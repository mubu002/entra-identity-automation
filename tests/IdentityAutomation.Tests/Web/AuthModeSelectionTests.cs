using System.Net;
using FluentAssertions;
using IdentityAutomation.Web.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace IdentityAutomation.Tests.Web;

public sealed class AuthModeSelectionTests
{
    [Fact]
    public void Auth_mode_prefers_AUTH_MODE_over_Auth_Mode()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AUTH_MODE"] = "EntraId",
                ["Auth:Mode"] = "Demo"
            })
            .Build();

        Program.ResolveAuthMode(config).Should().Be(AuthModes.EntraId);
    }

    [Fact]
    public async Task Demo_mode_serves_the_persona_picker()
    {
        await using var factory = new ConfiguredAppFactory("Demo");
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = true });
        var html = await client.GetStringAsync("/Account/Login");
        html.Should().Contain("Sigrid Haugen");
        html.Should().Contain("Demo sign-in");
    }

    [Fact]
    public async Task EntraId_mode_does_not_serve_the_persona_picker()
    {
        await using var factory = new ConfiguredAppFactory("EntraId");
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var response = await client.GetAsync("/Account/Login");

        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        var location = response.Headers.Location!.ToString();
        location.Should().NotContain("persona");
        location.Should().Match(value =>
            value.Contains("MicrosoftIdentity", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("login.microsoftonline.com", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("signin-oidc", StringComparison.OrdinalIgnoreCase));
    }

    private sealed class ConfiguredAppFactory : WebApplicationFactory<Program>
    {
        private readonly string _authMode;
        private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"auth-mode-{Guid.NewGuid():N}.db");

        public ConfiguredAppFactory(string authMode) => _authMode = authMode;

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("Auth:Mode", _authMode);
            builder.UseSetting("Directory:Mode", "Mock");
            builder.UseSetting("ConnectionStrings:Audit", $"Data Source={_dbPath}");
            builder.UseSetting("AzureAd:Instance", "https://login.microsoftonline.com/");
            builder.UseSetting("AzureAd:TenantId", "common");
            builder.UseSetting("AzureAd:ClientId", "00000000-0000-0000-0000-000000000001");
            builder.UseSetting("AzureAd:CallbackPath", "/signin-oidc");
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing && File.Exists(_dbPath))
            {
                File.Delete(_dbPath);
            }
        }
    }
}
