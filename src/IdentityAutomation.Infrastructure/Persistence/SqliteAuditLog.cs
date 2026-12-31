using IdentityAutomation.Application.Abstractions;
using IdentityAutomation.Domain.Audit;
using Microsoft.EntityFrameworkCore;

namespace IdentityAutomation.Infrastructure.Persistence;

/// <summary>
/// Append-only audit store. Records are inserted and never updated or deleted by the application.
/// </summary>
public sealed class SqliteAuditLog : IAuditLog
{
    private readonly IDbContextFactory<AuditDbContext> _factory;

    public SqliteAuditLog(IDbContextFactory<AuditDbContext> factory)
    {
        _factory = factory;
    }

    public async Task AppendAsync(AuditRecord record, CancellationToken cancellationToken = default)
    {
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        db.AuditRecords.Add(AuditRecordEntity.FromDomain(record));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AuditRecord>> QueryAsync(AuditQuery query, CancellationToken cancellationToken = default)
    {
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var records = db.AuditRecords.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.CorrelationId))
        {
            records = records.Where(r => r.CorrelationId == query.CorrelationId);
        }

        if (!string.IsNullOrWhiteSpace(query.Action))
        {
            records = records.Where(r => r.Action == query.Action);
        }

        if (!string.IsNullOrWhiteSpace(query.Result))
        {
            records = records.Where(r => r.Result == query.Result);
        }

        var take = query.Take <= 0 ? 200 : Math.Min(query.Take, 500);
        var list = await records.ToListAsync(cancellationToken);

        IEnumerable<AuditRecordEntity> filtered = list;

        if (!string.IsNullOrWhiteSpace(query.Actor))
        {
            filtered = filtered.Where(r =>
                r.ActorName.Contains(query.Actor, StringComparison.OrdinalIgnoreCase) ||
                r.ActorId.Contains(query.Actor, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(query.Target))
        {
            filtered = filtered.Where(r =>
                r.TargetDisplayName.Contains(query.Target, StringComparison.OrdinalIgnoreCase) ||
                r.TargetId.Contains(query.Target, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(query.TargetId))
        {
            filtered = filtered.Where(r => r.TargetId == query.TargetId);
        }

        if (query.FromUtc is DateTimeOffset fromUtc)
        {
            filtered = filtered.Where(r => r.OccurredAt >= fromUtc);
        }

        if (query.ToUtc is DateTimeOffset toUtc)
        {
            filtered = filtered.Where(r => r.OccurredAt <= toUtc);
        }

        return filtered
            .OrderByDescending(r => r.OccurredAt)
            .Take(take)
            .Select(r => r.ToDomain())
            .ToList();
    }
}
