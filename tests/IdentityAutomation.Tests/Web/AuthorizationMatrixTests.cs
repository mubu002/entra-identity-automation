using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using IdentityAutomation.Web.Auth;
using Microsoft.AspNetCore.Mvc.Testing;

namespace IdentityAutomation.Tests.Web;

public sealed class AuthorizationMatrixTests : IClassFixture<IdentityAutomationAppFactory>
{
    private readonly IdentityAutomationAppFactory _factory;

    public AuthorizationMatrixTests(IdentityAutomationAppFactory factory)
    {
        _factory = factory;
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/Directory")]
    [InlineData("/Lifecycle/Onboard")]
    [InlineData("/Lifecycle/Offboard")]
    [InlineData("/Lifecycle/Runs")]
    [InlineData("/Audit")]
    public async Task Anonymous_page_requests_redirect_to_login(string path)
    {
        var client = Client();
        var response = await client.GetAsync(path);
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location!.ToString().Should().Contain("/Account/Login");
    }

    [Theory]
    [InlineData("/api/users")]
    [InlineData("/api/audit")]
    [InlineData("/api/lifecycle/runs/00000000-0000-0000-0000-000000000001")]
    public async Task Anonymous_api_requests_return_401(string path)
    {
        var client = Client();
        var response = await client.GetAsync(path);
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("/Lifecycle/Onboard")]
    [InlineData("/Lifecycle/Offboard")]
    [InlineData("/Lifecycle/Runs")]
    [InlineData("/Audit")]
    public async Task Employee_cannot_open_protected_pages(string path)
    {
        var client = Client();
        await DemoAuthClient.SignInAsync(client, DemoPersonas.Employee);
        var response = await client.GetAsync(path);
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location!.ToString().Should().Contain("AccessDenied");
    }

    [Fact]
    public async Task Employee_can_read_the_directory()
    {
        var client = Client(followRedirects: true);
        await DemoAuthClient.SignInAsync(client, DemoPersonas.Employee);
        var page = await client.GetAsync("/Directory");
        page.StatusCode.Should().Be(HttpStatusCode.OK);
        var api = await client.GetAsync("/api/users");
        api.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("/Lifecycle/Onboard")]
    [InlineData("/Lifecycle/Offboard")]
    [InlineData("/Lifecycle/Runs")]
    public async Task Hr_manager_can_open_lifecycle_pages(string path)
    {
        var client = Client(followRedirects: true);
        await DemoAuthClient.SignInAsync(client, DemoPersonas.HRManager);
        var response = await client.GetAsync(path);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Hr_manager_cannot_open_the_audit_page()
    {
        var client = Client();
        await DemoAuthClient.SignInAsync(client, DemoPersonas.HRManager);
        var response = await client.GetAsync("/Audit");
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location!.ToString().Should().Contain("AccessDenied");
    }

    [Fact]
    public async Task Employee_cannot_onboard_via_api()
    {
        var client = Client();
        await DemoAuthClient.SignInAsync(client, DemoPersonas.Employee);
        var response = await client.PostAsJsonAsync("/api/lifecycle/onboard", new
        {
            givenName = "Ada",
            surname = "Lovelace",
            userPrincipalName = "ada.lovelace@nordlys.example",
            jobTitle = "Advisor",
            department = "Innovation Services",
            function = 0
        });
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task It_admin_can_open_lifecycle_and_audit_pages()
    {
        var client = Client(followRedirects: true);
        await DemoAuthClient.SignInAsync(client, DemoPersonas.ITAdmin);
        (await client.GetAsync("/Lifecycle/Offboard")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/Audit")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Demo_login_page_states_that_no_real_directory_is_touched()
    {
        var client = Client(followRedirects: true);
        var html = await client.GetStringAsync("/Account/Login");
        html.Should().Contain("DEMO MODE");
        html.Should().Contain("Mock data only");
        html.Should().Contain("No real directory is touched");
    }

    private HttpClient Client(bool followRedirects = false) =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = followRedirects });
}
