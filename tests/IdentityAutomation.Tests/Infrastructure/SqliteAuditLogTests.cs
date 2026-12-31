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
    public async Task Query_filters_by_actor_target_action_result_and_date()
    {
        var morning = new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero);
        var evening = new DateTimeOffset(2026, 4, 2, 18, 0, 0, TimeSpan.Zero);

        await _audit.AppendAsync(Record(Guid.NewGuid(), "DisableAccount", "Lars Berg", morning, "Henrik Dahl", AuditResults.Success));
        await _audit.AppendAsync(Record(Guid.NewGuid(), "RevokeSessions", "Lars Berg", morning.AddMinutes(1), "Henrik Dahl", AuditResults.Failure));
        await _audit.AppendAsync(Record(Guid.NewGuid(), "DisableAccount", "Nora Vik", evening, "Sigrid Haugen", AuditResults.Success));

        var byAction = await _audit.QueryAsync(new AuditQuery(Action: "DisableAccount"));
        byAction.Should().HaveCount(2);

        var byActor = await _audit.QueryAsync(new AuditQuery(Actor: "Sigrid"));
        byActor.Should().ContainSingle(r => r.TargetDisplayName == "Nora Vik");

        var byTarget = await _audit.QueryAsync(new AuditQuery(Target: "Lars"));
        byTarget.Should().HaveCount(2);

        var failures = await _audit.QueryAsync(new AuditQuery(Result: AuditResults.Failure));
        failures.Should().ContainSingle(r => r.Action == "RevokeSessions");

        var firstDay = await _audit.QueryAsync(new AuditQuery(
            FromUtc: morning.AddHours(-1),
            ToUtc: morning.AddHours(2)));
        firstDay.Should().HaveCount(2);
        firstDay.Should().OnlyContain(r => r.TargetDisplayName == "Lars Berg");
    }

    [Fact]
    public void Audit_log_exposes_no_update_or_delete_operations()
    {
        typeof(IAuditLog).GetMethods().Select(m => m.Name)
            .Should().BeEquivalentTo(["AppendAsync", "QueryAsync"]);
    }

    private static AuditRecord Record(
        Guid id,
        string action,
        string target,
        DateTimeOffset? occurredAt = null,
        string actorName = "Henrik Dahl",
        string result = AuditResults.Success) => new()
        {
            Id = id,
            OccurredAt = occurredAt ?? DateTimeOffset.UtcNow,
            ActorId = actorName,
            ActorName = actorName,
            ActorRole = "HRManager",
            Action = action,
            TargetId = target,
            TargetDisplayName = target,
            Result = result,
            CorrelationId = "run-1"
        };

    private sealed class TestDbContextFactory : IDbContextFactory<AuditDbContext>
    {
        private readonly DbContextOptions<AuditDbContext> _options;

        public TestDbContextFactory(DbContextOptions<AuditDbContext> options) => _options = options;

        public AuditDbContext CreateDbContext() => new(_options);
    }
}
