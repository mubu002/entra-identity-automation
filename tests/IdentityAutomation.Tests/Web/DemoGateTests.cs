using System.Net;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace IdentityAutomation.Tests.Web;

public sealed class DemoGateTests
{
    private const string Password = "test-gate-password";

    [Fact]
    public async Task Pages_redirect_to_the_gate_until_the_password_is_accepted()
    {
        await using var factory = new GatedAppFactory();
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var locked = await client.GetAsync("/Account/Login");
        locked.StatusCode.Should().Be(HttpStatusCode.Redirect);
        locked.Headers.Location!.ToString().Should().Contain("/Gate");

        var api = await client.GetAsync("/api/users");
        api.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var gate = await client.GetAsync("/Gate");
        gate.StatusCode.Should().Be(HttpStatusCode.OK);
        var html = await gate.Content.ReadAsStringAsync();
        html.Should().Contain("Portfolio demo");

        var token = DemoAuthClient.ExtractAntiforgery(html);
        var failed = await client.PostAsync("/Gate", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Password"] = "wrong",
            ["__RequestVerificationToken"] = token
        }));
        failed.StatusCode.Should().Be(HttpStatusCode.OK);

        var opened = await client.PostAsync("/Gate", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Password"] = Password,
            ["__RequestVerificationToken"] = token
        }));
        opened.StatusCode.Should().Be(HttpStatusCode.Redirect);

        var login = await client.GetAsync("/Account/Login");
        login.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Production_stays_locked_when_the_password_is_missing()
    {
        await using var factory = new ProductionAppFactory();
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var locked = await client.GetAsync("/Account/Login");
        locked.StatusCode.Should().Be(HttpStatusCode.Redirect);
        locked.Headers.Location!.ToString().Should().Contain("/Gate");

        var gate = await client.GetAsync("/Gate");
        var html = await gate.Content.ReadAsStringAsync();
        html.Should().Contain("not configured");
    }

    [Fact]
    public async Task Gate_blocks_after_repeated_failures()
    {
        await using var factory = new GatedAppFactory();
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var html = await (await client.GetAsync("/Gate")).Content.ReadAsStringAsync();
        var token = DemoAuthClient.ExtractAntiforgery(html);

        for (var i = 0; i < 5; i++)
        {
            await client.PostAsync("/Gate", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Password"] = "wrong",
                ["__RequestVerificationToken"] = token
            }));
        }

        var blocked = await client.PostAsync("/Gate", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Password"] = Password,
            ["__RequestVerificationToken"] = token
        }));
        var body = await blocked.Content.ReadAsStringAsync();
        body.Should().Contain("Too many attempts");
    }

    private sealed class GatedAppFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("Auth:Mode", "Demo");
            builder.UseSetting("Directory:Mode", "Mock");
            builder.UseSetting("DEMO_GATE_PASSWORD", Password);
        }
    }

    private sealed class ProductionAppFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("Auth:Mode", "Demo");
            builder.UseSetting("Directory:Mode", "Mock");
        }
    }
}
