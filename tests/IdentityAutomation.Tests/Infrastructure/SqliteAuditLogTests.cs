using FluentAssertions;
using IdentityAutomation.Application.Abstractions;
using IdentityAutomation.Domain.Audit;
using IdentityAutomation.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityAutomation.Tests.Infrastructure;

public sealed class SqliteAuditLogTests : IAsyncLifetime
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"audit-{Guid.NewGuid():N}.db");
    private TestDbContextFactory _factory = null!;
    private SqliteAuditLog _audit = null!;

    public async Task InitializeAsync()
    {
        var options = new DbContextOptionsBuilder<AuditDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        _factory = new TestDbContextFactory(options);
        await using var db = _factory.CreateDbContext();
        await db.Database.EnsureCreatedAsync();
        _audit = new SqliteAuditLog(_factory);
    }

    public Task DisposeAsync()
    {
        if (File.Exists(_dbPath))
        {
            File.Delete(_dbPath);
        }

        return Task.CompletedTask;
    }

    [Fact]
    public async Task Append_is_immutable_and_duplicate_id_is_rejected()
    {
        var id = Guid.NewGuid();
        var original = Record(id, "DisableAccount", "Lars Berg");
        await _audit.AppendAsync(original);

        var rewrite = Record(id, "Tampered", "Someone Else");
        var act = async () => await _audit.AppendAsync(rewrite);
        await act.Should().ThrowAsync<DbUpdateException>();

        var stored = await _audit.QueryAsync(new AuditQuery());
        stored.Should().ContainSingle();
        stored[0].Action.Should().Be("DisableAccount");
        stored[0].TargetDisplayName.Should().Be("Lars Berg");
    }

    [Fact]
    public void Audit_log_exposes_no_update_or_delete_operations()
    {
        typeof(IAuditLog).GetMethods().Select(m => m.Name)
            .Should().BeEquivalentTo(["AppendAsync", "QueryAsync"]);
    }

    private static AuditRecord Record(Guid id, string action, string target) => new()
    {
        Id = id,
        OccurredAt = DateTimeOffset.UtcNow,
        ActorId = "hr",
        ActorName = "Henrik Dahl",
        ActorRole = "HRManager",
        Action = action,
        TargetId = "user-1",
        TargetDisplayName = target,
        Result = AuditResults.Success,
        CorrelationId = "run-1"
    };

    private sealed class TestDbContextFactory : IDbContextFactory<AuditDbContext>
    {
        private readonly DbContextOptions<AuditDbContext> _options;

        public TestDbContextFactory(DbContextOptions<AuditDbContext> options) => _options = options;

        public AuditDbContext CreateDbContext() => new(_options);
    }
}
