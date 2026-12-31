using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using IdentityAutomation.Web.Auth;
using Microsoft.AspNetCore.Mvc.Testing;

namespace IdentityAutomation.Tests.Web;

public sealed class JoinerPasswordTests : IClassFixture<IdentityAutomationAppFactory>
{
    private readonly IdentityAutomationAppFactory _factory;

    public JoinerPasswordTests(IdentityAutomationAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Onboard_api_does_not_return_the_temporary_password()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await DemoAuthClient.SignInAsync(client, DemoPersonas.HRManager);

        var response = await client.PostAsJsonAsync("/api/lifecycle/onboard", new
        {
            givenName = "Ada",
            surname = "Lovelace",
            userPrincipalName = "ada.lovelace.audit@nordlys.example",
            jobTitle = "Advisor",
            department = "Innovation Services",
            function = 0
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadAsStringAsync();
        AssertPasswordOmittedOrNull(json);

        var run = await response.Content.ReadFromJsonAsync<RunDto>();
        var fetched = await client.GetAsync($"/api/lifecycle/runs/{run!.Id}");
        AssertPasswordOmittedOrNull(await fetched.Content.ReadAsStringAsync());
    }

    private static void AssertPasswordOmittedOrNull(string json)
    {
        using var document = System.Text.Json.JsonDocument.Parse(json);
        if (document.RootElement.TryGetProperty("temporaryPassword", out var password))
        {
            password.ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
        }
    }

    private sealed record RunDto(Guid Id);
}
