using IdentityAutomation.Application.Abstractions;
using IdentityAutomation.Domain.Lifecycle;
using Microsoft.EntityFrameworkCore;

namespace IdentityAutomation.Infrastructure.Persistence;

public sealed class SqliteLifecycleStore : ILifecycleStore
{
    private readonly IDbContextFactory<AuditDbContext> _factory;

    public SqliteLifecycleStore(IDbContextFactory<AuditDbContext> factory)
    {
        _factory = factory;
    }

    public async Task SaveAsync(LifecycleRun run, CancellationToken cancellationToken = default)
    {
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var existing = await db.LifecycleRuns
            .Include(r => r.Steps)
            .FirstOrDefaultAsync(r => r.Id == run.Id, cancellationToken);

        if (existing is null)
        {
            db.LifecycleRuns.Add(ToEntity(run));
        }
        else
        {
            existing.TargetUserId = run.TargetUserId;
            existing.TargetDisplayName = run.TargetDisplayName;
            existing.Status = run.Status;
            existing.CompletedAt = run.CompletedAt;
            existing.TemporaryPassword = run.TemporaryPassword;
            existing.Reason = run.Reason;

            db.LifecycleSteps.RemoveRange(existing.Steps);
            existing.Steps = ToSteps(run);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<LifecycleRun?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var entity = await db.LifecycleRuns
            .AsNoTracking()
            .Include(r => r.Steps)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        return entity is null ? null : ToDomain(entity);
    }

    public async Task<IReadOnlyList<LifecycleRun>> ListRecentAsync(int take = 50, CancellationToken cancellationToken = default)
    {
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var entities = await db.LifecycleRuns
            .AsNoTracking()
            .Include(r => r.Steps)
            .ToListAsync(cancellationToken);

        return entities
            .OrderByDescending(r => r.StartedAt)
            .Take(take)
            .Select(ToDomain)
            .ToList();
    }

    private static LifecycleRunEntity ToEntity(LifecycleRun run) => new()
    {
        Id = run.Id,
        Kind = run.Kind,
        TargetUserId = run.TargetUserId,
        TargetDisplayName = run.TargetDisplayName,
        ActorId = run.ActorId,
        ActorName = run.ActorName,
        ActorRole = run.ActorRole,
        Reason = run.Reason,
        Status = run.Status,
        StartedAt = run.StartedAt,
        CompletedAt = run.CompletedAt,
        TemporaryPassword = run.TemporaryPassword,
        Steps = ToSteps(run)
    };

    private static List<LifecycleStepEntity> ToSteps(LifecycleRun run) =>
        run.Steps.Select((step, index) => new LifecycleStepEntity
        {
            RunId = run.Id,
            Ordinal = index,
            Name = step.Name,
            Description = step.Description,
            Status = step.Status,
            Detail = step.Detail,
            CompletedAt = step.CompletedAt
        }).ToList();

    private static LifecycleRun ToDomain(LifecycleRunEntity entity) => new()
    {
        Id = entity.Id,
        Kind = entity.Kind,
        TargetUserId = entity.TargetUserId,
        TargetDisplayName = entity.TargetDisplayName,
        ActorId = entity.ActorId,
        ActorName = entity.ActorName,
        ActorRole = entity.ActorRole,
        Reason = entity.Reason,
        Status = entity.Status,
        StartedAt = entity.StartedAt,
        CompletedAt = entity.CompletedAt,
        TemporaryPassword = entity.TemporaryPassword,
        Steps = entity.Steps
            .OrderBy(s => s.Ordinal)
            .Select(s => new LifecycleStep
            {
                Name = s.Name,
                Description = s.Description,
                Status = s.Status,
                Detail = s.Detail,
                CompletedAt = s.CompletedAt
            })
            .ToList()
    };
}
