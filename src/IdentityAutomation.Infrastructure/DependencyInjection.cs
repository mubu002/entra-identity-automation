using Azure.Identity;
using IdentityAutomation.Application.Abstractions;
using IdentityAutomation.Application.Lifecycle;
using IdentityAutomation.Infrastructure.Directory;
using IdentityAutomation.Infrastructure.Options;
using IdentityAutomation.Infrastructure.Persistence;
using IdentityAutomation.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Graph;

namespace IdentityAutomation.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddIdentityAutomationInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        string sqliteConnectionString)
    {
        services.Configure<DirectoryOptions>(configuration.GetSection(DirectoryOptions.SectionName));
        services.Configure<GraphDirectoryOptions>(configuration.GetSection(GraphDirectoryOptions.SectionName));

        services.AddSingleton<IClock, SystemClock>();
        services.AddDbContextFactory<AuditDbContext>(options => options.UseSqlite(sqliteConnectionString));
        services.AddSingleton<IAuditLog, SqliteAuditLog>();
        services.AddSingleton<ILifecycleStore, SqliteLifecycleStore>();
        services.AddScoped<LifecycleOrchestrator>();

        var directoryMode = configuration.GetSection(DirectoryOptions.SectionName)["Mode"] ?? "Mock";
        if (string.Equals(directoryMode, "Graph", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton(sp =>
            {
                var graph = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<GraphDirectoryOptions>>().Value;
                if (string.IsNullOrWhiteSpace(graph.TenantId) ||
                    string.IsNullOrWhiteSpace(graph.ClientId) ||
                    string.IsNullOrWhiteSpace(graph.ClientSecret))
                {
                    throw new InvalidOperationException(
                        "Directory:Mode is Graph, but Graph:TenantId, Graph:ClientId or Graph:ClientSecret is missing.");
                }

                var credential = new ClientSecretCredential(graph.TenantId, graph.ClientId, graph.ClientSecret);
                return new GraphServiceClient(credential, ["https://graph.microsoft.com/.default"]);
            });
            services.AddSingleton<IIdentityDirectory, GraphDirectory>();
        }
        else
        {
            services.AddSingleton<IIdentityDirectory, MockGraphDirectory>();
        }

        return services;
    }

    public static async Task EnsureIdentityAutomationDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AuditDbContext>>();
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await db.Database.EnsureCreatedAsync(cancellationToken);
    }
}
