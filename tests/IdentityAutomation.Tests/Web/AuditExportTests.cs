using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using IdentityAutomation.Domain.Audit;
using IdentityAutomation.Web.Auth;
using Microsoft.AspNetCore.Mvc.Testing;

namespace IdentityAutomation.Tests.Web;

public sealed class AuditExportTests : IClassFixture<IdentityAutomationAppFactory>
{
    private readonly IdentityAutomationAppFactory _factory;

    public AuditExportTests(IdentityAutomationAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Employee_and_hr_cannot_export_audit_csv()
    {
        foreach (var persona in new[] { DemoPersonas.Employee, DemoPersonas.HRManager })
        {
            var client = Client();
            await DemoAuthClient.SignInAsync(client, persona);
            var response = await client.GetAsync("/api/audit/export");
            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
    }

    [Fact]
    public async Task Anonymous_export_returns_401()
    {
        var response = await Client().GetAsync("/api/audit/export");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task It_admin_can_filter_and_export_csv()
    {
        var hr = Client();
        await DemoAuthClient.SignInAsync(hr, DemoPersonas.HRManager);
        var users = await hr.GetFromJsonAsync<List<UserDto>>("/api/users");
        var target = users!.First(u => u.DisplayName == "Kari Moen");
        var offboard = await hr.PostAsJsonAsync("/api/lifecycle/offboard", new { userId = target.Id, reason = "Access review sample" });
        offboard.StatusCode.Should().Be(HttpStatusCode.OK);

        var admin = Client(followRedirects: true);
        await DemoAuthClient.SignInAsync(admin, DemoPersonas.ITAdmin);

        var filtered = await admin.GetFromJsonAsync<List<AuditDto>>("/api/audit?action=DisableAccount&target=Kari");
        filtered.Should().NotBeNull();
        filtered!.Should().OnlyContain(r => r.Action == "DisableAccount" && r.TargetDisplayName.Contains("Kari"));

        var export = await admin.GetAsync("/api/audit/export?action=DisableAccount&target=Kari");
        export.StatusCode.Should().Be(HttpStatusCode.OK);
        export.Content.Headers.ContentType!.MediaType.Should().Be("text/csv");
        var csv = await export.Content.ReadAsStringAsync();
        csv.Should().StartWith("OccurredAtUtc,ActorName,ActorRole,Action,TargetId,TargetDisplayName,Result,Detail,CorrelationId");
        csv.Should().Contain("DisableAccount");
        csv.Should().Contain("Kari Moen");
        csv.Should().Contain("Henrik Dahl");

        var page = await admin.GetAsync("/Audit?AuditAction=DisableAccount&Target=Kari");
        page.StatusCode.Should().Be(HttpStatusCode.OK);
        var html = await page.Content.ReadAsStringAsync();
        html.Should().Contain("Export CSV");
        html.Should().Contain("Kari Moen");
    }

    private HttpClient Client(bool followRedirects = false) =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = followRedirects });

    private sealed record UserDto(string Id, string DisplayName);

    private sealed record AuditDto(string Action, string TargetDisplayName, string Result);
}
