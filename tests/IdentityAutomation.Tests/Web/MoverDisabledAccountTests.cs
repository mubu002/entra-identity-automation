using System.Net;
using FluentAssertions;
using IdentityAutomation.Web.Auth;
using Microsoft.AspNetCore.Mvc.Testing;

namespace IdentityAutomation.Tests.Web;

public sealed class MoverDisabledAccountTests : IClassFixture<IdentityAutomationAppFactory>
{
    private const string DisabledLeaverId = "aaaaaaaa-0001-0001-0001-000000000099";
    private readonly IdentityAutomationAppFactory _factory;

    public MoverDisabledAccountTests(IdentityAutomationAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Move_page_for_disabled_user_hides_the_form()
    {
        var client = _factory.CreateClient();
        await DemoAuthClient.SignInAsync(client, DemoPersonas.HRManager);

        var response = await client.GetAsync($"/Lifecycle/Move/{DisabledLeaverId}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var html = await response.Content.ReadAsStringAsync();

        html.Should().Contain("disabled");
        html.Should().NotContain("Apply mover changes");
    }

    [Fact]
    public async Task Move_post_for_disabled_user_does_not_start_a_run()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await DemoAuthClient.SignInAsync(client, DemoPersonas.HRManager);

        var page = await client.GetAsync($"/Lifecycle/Move/{DisabledLeaverId}");
        var html = await page.Content.ReadAsStringAsync();
        html.Should().NotContain("Apply mover changes");

        var token = DemoAuthClient.ExtractAntiforgery(
            await (await client.GetAsync("/Lifecycle/Onboard")).Content.ReadAsStringAsync());

        var response = await client.PostAsync($"/Lifecycle/Move/{DisabledLeaverId}", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["Input.JobTitle"] = "Finance Controller",
                ["Input.Department"] = "Finance",
                ["Input.Function"] = "Finance",
                ["Input.Reason"] = "Should be blocked",
                ["__RequestVerificationToken"] = token
            }));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("disabled");
        body.Should().NotContain("Apply mover changes");
    }
}
