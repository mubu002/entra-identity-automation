using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using IdentityAutomation.Web.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace IdentityAutomation.Tests.Web;

public sealed class DemoIsolationTests : IClassFixture<IdentityAutomationAppFactory>
{
    private readonly IdentityAutomationAppFactory _factory;

    public DemoIsolationTests(IdentityAutomationAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Two_visitors_do_not_share_offboarding_or_audit_state()
    {
        var first = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var second = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        await DemoAuthClient.SignInAsync(first, DemoPersonas.HRManager);
        await DemoAuthClient.SignInAsync(second, DemoPersonas.ITAdmin);

        var users = await first.GetFromJsonAsync<List<UserDto>>("/api/users");
        var target = users!.First(u => u.DisplayName == "Lars Berg");
        var offboard = await first.PostAsJsonAsync("/api/lifecycle/offboard", new { userId = target.Id, reason = "Visitor one" });
        offboard.StatusCode.Should().Be(HttpStatusCode.OK);

        var firstUser = await first.GetFromJsonAsync<UserDto>($"/api/users/{target.Id}");
        firstUser!.AccountEnabled.Should().BeFalse();

        var secondUser = await second.GetFromJsonAsync<UserDto>($"/api/users/{target.Id}");
        secondUser!.AccountEnabled.Should().BeTrue();

        var secondAudit = await second.GetFromJsonAsync<List<AuditDto>>("/api/audit");
        secondAudit.Should().NotContain(r => r.TargetDisplayName == "Lars Berg" && r.Action == "DisableAccount");
    }

    [Fact]
    public async Task Demo_responses_include_security_headers()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync("/Account/Login");
        response.Headers.GetValues("X-Content-Type-Options").Should().Contain("nosniff");
        response.Headers.GetValues("X-Frame-Options").Should().Contain("DENY");
        response.Headers.GetValues("Content-Security-Policy").Should().NotBeEmpty();
    }

    [Fact]
    public async Task Demo_auth_ignores_graph_directory_mode_and_does_not_require_graph_secrets()
    {
        await using var factory = new GraphRequestedDemoFactory();
        var client = factory.CreateClient();
        await DemoAuthClient.SignInAsync(client, DemoPersonas.Employee);
        var users = await client.GetFromJsonAsync<List<UserDto>>("/api/users");
        users.Should().Contain(u => u.DisplayName == "Lars Berg" && u.AccountEnabled);
    }

    private sealed record UserDto(string Id, string DisplayName, bool AccountEnabled);

    private sealed record AuditDto(string Action, string TargetDisplayName);

    private sealed class GraphRequestedDemoFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("Auth:Mode", "Demo");
            builder.UseSetting("Directory:Mode", "Graph");
        }
    }
}
