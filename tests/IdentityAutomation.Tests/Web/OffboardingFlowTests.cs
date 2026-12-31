using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using IdentityAutomation.Domain.Lifecycle;
using IdentityAutomation.Web.Auth;
using Microsoft.AspNetCore.Mvc.Testing;

namespace IdentityAutomation.Tests.Web;

public sealed class OffboardingFlowTests : IClassFixture<IdentityAutomationAppFactory>
{
    private readonly IdentityAutomationAppFactory _factory;

    public OffboardingFlowTests(IdentityAutomationAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Hr_manager_can_offboard_user_end_to_end()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await DemoAuthClient.SignInAsync(client, DemoPersonas.HRManager);

        var users = await client.GetFromJsonAsync<List<UserDto>>("/api/users");
        var target = users!.First(u => u.DisplayName == "Jonas Aas");

        var response = await client.PostAsJsonAsync("/api/lifecycle/offboard", new { userId = target.Id, reason = "Contract ended" });
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var run = await response.Content.ReadFromJsonAsync<RunDto>();
        run.Should().NotBeNull();
        run!.Status.Should().Be(LifecycleStatus.Succeeded);
        run.Steps.Should().HaveCount(4);
        run.Steps.Should().OnlyContain(s => s.Status == StepStatus.Succeeded);

        var updated = await client.GetFromJsonAsync<UserDto>($"/api/users/{target.Id}");
        updated!.AccountEnabled.Should().BeFalse();
        updated.GroupIds.Should().BeEmpty();
        updated.LicenseSkuIds.Should().BeEmpty();
        updated.SessionRevocationCount.Should().BeGreaterThan(0);

        var runPage = await client.GetAsync($"/Lifecycle/Run/{run.Id}");
        runPage.StatusCode.Should().Be(HttpStatusCode.OK);
        var runHtml = await runPage.Content.ReadAsStringAsync();
        runHtml.Should().Contain("DisableAccount");
        runHtml.Should().Contain("Succeeded");
    }

    [Fact]
    public async Task Hr_manager_can_open_offboard_page_and_run_details()
    {
        var client = _factory.CreateClient();
        await DemoAuthClient.SignInAsync(client, DemoPersonas.HRManager);

        var offboard = await client.GetAsync("/Lifecycle/Offboard");
        offboard.StatusCode.Should().Be(HttpStatusCode.OK);
        var html = await offboard.Content.ReadAsStringAsync();
        html.Should().Contain("Leaver offboarding");
    }

    private sealed record UserDto(
        string Id,
        string DisplayName,
        bool AccountEnabled,
        int SessionRevocationCount,
        HashSet<string> GroupIds,
        HashSet<string> LicenseSkuIds);

    private sealed record RunDto(Guid Id, LifecycleStatus Status, List<StepDto> Steps);

    private sealed record StepDto(string Name, StepStatus Status);
}
