using FluentAssertions;
using IdentityAutomation.Application.Abstractions;
using IdentityAutomation.Infrastructure;
using IdentityAutomation.Infrastructure.Directory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityAutomation.Tests.Infrastructure;

public sealed class DirectoryModeSelectionTests
{
    [Fact]
    public void Mock_mode_registers_the_in_memory_directory()
    {
        using var provider = BuildProvider("Mock");
        using var scope = provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<IIdentityDirectory>()
            .Should().BeOfType<IdentityAutomation.Infrastructure.Demo.VisitorIdentityDirectory>();
    }

    [Fact]
    public void Graph_mode_registers_the_real_graph_directory()
    {
        using var provider = BuildProvider("Graph", tenantId: "tenant", clientId: "client", clientSecret: "secret");
        provider.GetRequiredService<IIdentityDirectory>().Should().BeOfType<GraphDirectory>();
    }

    [Fact]
    public void Graph_mode_without_credentials_fails_when_the_directory_is_resolved()
    {
        using var provider = BuildProvider("Graph");
        var act = () => provider.GetRequiredService<IIdentityDirectory>();
        act.Should().Throw<InvalidOperationException>().WithMessage("*Graph:TenantId*");
    }

    private static ServiceProvider BuildProvider(
        string mode,
        string tenantId = "",
        string clientId = "",
        string clientSecret = "")
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Auth:Mode"] = string.Equals(mode, "Graph", StringComparison.OrdinalIgnoreCase) ? "EntraId" : "Demo",
                ["Directory:Mode"] = mode,
                ["Graph:TenantId"] = tenantId,
                ["Graph:ClientId"] = clientId,
                ["Graph:ClientSecret"] = clientSecret
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddIdentityAutomationInfrastructure(config, "Data Source=:memory:");
        return services.BuildServiceProvider();
    }
}
