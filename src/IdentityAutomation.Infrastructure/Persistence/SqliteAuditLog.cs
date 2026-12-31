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

        if (!string.IsNullOrWhiteSpace(query.TargetId))
        {
            records = records.Where(r => r.TargetId == query.TargetId);
        }

        if (!string.IsNullOrWhiteSpace(query.CorrelationId))
        {
            records = records.Where(r => r.CorrelationId == query.CorrelationId);
        }

        var take = query.Take <= 0 ? 200 : Math.Min(query.Take, 500);
        var list = await records.ToListAsync(cancellationToken);

        return list
            .OrderByDescending(r => r.OccurredAt)
            .Take(take)
            .Select(r => r.ToDomain())
            .ToList();
    }
}
