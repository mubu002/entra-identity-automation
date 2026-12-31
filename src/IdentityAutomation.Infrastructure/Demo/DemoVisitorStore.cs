using System.Collections.Concurrent;
using IdentityAutomation.Application.Abstractions;
using IdentityAutomation.Domain.Audit;
using IdentityAutomation.Domain.Lifecycle;
using IdentityAutomation.Infrastructure.Directory;

namespace IdentityAutomation.Infrastructure.Demo;

/// <summary>
/// Holds a separate mock directory, audit log and run history for each demo visitor.
/// Nothing is written to a shared database.
/// </summary>
public sealed class DemoVisitorStore
{
    private const int MaxVisitors = 500;
    private readonly ConcurrentDictionary<string, DemoVisitorState> _visitors = new(StringComparer.Ordinal);

    public DemoVisitorState GetOrCreate(string visitorId)
    {
        if (_visitors.Count >= MaxVisitors && !_visitors.ContainsKey(visitorId))
        {
            var oldest = _visitors.OrderBy(pair => pair.Value.CreatedAt).FirstOrDefault();
            if (!string.IsNullOrEmpty(oldest.Key))
            {
                _visitors.TryRemove(oldest.Key, out _);
            }
        }

        return _visitors.GetOrAdd(visitorId, _ => new DemoVisitorState());
    }
}

public sealed class DemoVisitorState
{
    public DateTimeOffset CreatedAt { get; } = DateTimeOffset.UtcNow;
    public MockGraphDirectory Directory { get; } = new();
    public InMemoryAuditLog Audit { get; } = new();
    public InMemoryLifecycleStore Runs { get; } = new();
}

public sealed class InMemoryAuditLog : IAuditLog
{
    private readonly List<AuditRecord> _records = [];
    private readonly object _gate = new();

    public Task AppendAsync(AuditRecord record, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (_records.Any(existing => existing.Id == record.Id))
            {
                throw new InvalidOperationException("Audit records are append-only and cannot be replaced.");
            }

            _records.Add(record);
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<AuditRecord>> QueryAsync(AuditQuery query, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            IEnumerable<AuditRecord> records = _records;
            if (!string.IsNullOrWhiteSpace(query.TargetId))
            {
                records = records.Where(r => r.TargetId == query.TargetId);
            }

            if (!string.IsNullOrWhiteSpace(query.CorrelationId))
            {
                records = records.Where(r => r.CorrelationId == query.CorrelationId);
            }

            if (!string.IsNullOrWhiteSpace(query.Actor))
            {
                records = records.Where(r =>
                    r.ActorName.Contains(query.Actor, StringComparison.OrdinalIgnoreCase) ||
                    r.ActorId.Contains(query.Actor, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(query.Target))
            {
                records = records.Where(r =>
                    r.TargetDisplayName.Contains(query.Target, StringComparison.OrdinalIgnoreCase) ||
                    r.TargetId.Contains(query.Target, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(query.Action))
            {
                records = records.Where(r => r.Action == query.Action);
            }

            if (!string.IsNullOrWhiteSpace(query.Result))
            {
                records = records.Where(r => r.Result == query.Result);
            }

            if (query.FromUtc is DateTimeOffset fromUtc)
            {
                records = records.Where(r => r.OccurredAt >= fromUtc);
            }

            if (query.ToUtc is DateTimeOffset toUtc)
            {
                records = records.Where(r => r.OccurredAt <= toUtc);
            }

            var take = query.Take <= 0 ? 200 : Math.Min(query.Take, 500);
            IReadOnlyList<AuditRecord> result = records
                .OrderByDescending(r => r.OccurredAt)
                .Take(take)
                .ToList();
            return Task.FromResult(result);
        }
    }
}

public sealed class InMemoryLifecycleStore : ILifecycleStore
{
    private readonly Dictionary<Guid, LifecycleRun> _runs = [];
    private readonly object _gate = new();

    public Task SaveAsync(LifecycleRun run, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            _runs[run.Id] = run;
        }

        return Task.CompletedTask;
    }

    public Task<LifecycleRun?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            _runs.TryGetValue(id, out var run);
            return Task.FromResult(run);
        }
    }

    public Task<IReadOnlyList<LifecycleRun>> ListRecentAsync(int take = 50, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            IReadOnlyList<LifecycleRun> runs = _runs.Values
                .OrderByDescending(r => r.StartedAt)
                .Take(take)
                .ToList();
            return Task.FromResult(runs);
        }
    }
}
