using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using IdentityAutomation.Web.Auth;
using Microsoft.AspNetCore.Mvc.Testing;

namespace IdentityAutomation.Tests.Web;

public sealed class AuthorizationTests : IClassFixture<IdentityAutomationAppFactory>
{
    private readonly IdentityAutomationAppFactory _factory;

    public AuthorizationTests(IdentityAutomationAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Anonymous_user_is_redirected_to_demo_login()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var response = await client.GetAsync("/");

        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location!.ToString().Should().Contain("/Account/Login");
    }

    [Fact]
    public async Task Employee_cannot_open_offboarding_page()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await DemoAuthClient.SignInAsync(client, DemoPersonas.Employee);

        var response = await client.GetAsync("/Lifecycle/Offboard");

        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location!.ToString().Should().Contain("AccessDenied");
    }

    [Fact]
    public async Task Employee_cannot_offboard_via_api()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await DemoAuthClient.SignInAsync(client, DemoPersonas.Employee);

        var users = await client.GetFromJsonAsync<List<UserDto>>("/api/users");
        var target = users!.First(u => u.DisplayName == "Lars Berg");

        var response = await client.PostAsJsonAsync("/api/lifecycle/offboard", new { userId = target.Id, reason = "test" });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Employee_cannot_read_audit_log()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await DemoAuthClient.SignInAsync(client, DemoPersonas.Employee);

        var page = await client.GetAsync("/Audit");
        page.StatusCode.Should().Be(HttpStatusCode.Redirect);
        page.Headers.Location!.ToString().Should().Contain("AccessDenied");

        var api = await client.GetAsync("/api/audit");
        api.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Hr_manager_cannot_read_audit_log()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await DemoAuthClient.SignInAsync(client, DemoPersonas.HRManager);

        var api = await client.GetAsync("/api/audit");
        api.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task It_admin_can_read_audit_log()
    {
        var client = _factory.CreateClient();
        await DemoAuthClient.SignInAsync(client, DemoPersonas.ITAdmin);

        var page = await client.GetAsync("/Audit");
        page.StatusCode.Should().Be(HttpStatusCode.OK);

        var api = await client.GetAsync("/api/audit");
        api.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Unauthenticated_api_returns_401()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var response = await client.GetAsync("/api/users");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private sealed record UserDto(string Id, string DisplayName);
}
