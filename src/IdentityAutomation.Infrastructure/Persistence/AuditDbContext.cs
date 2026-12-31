using IdentityAutomation.Domain.Audit;
using IdentityAutomation.Domain.Lifecycle;
using Microsoft.EntityFrameworkCore;

namespace IdentityAutomation.Infrastructure.Persistence;

public sealed class AuditDbContext : DbContext
{
    public AuditDbContext(DbContextOptions<AuditDbContext> options) : base(options)
    {
    }

    public DbSet<AuditRecordEntity> AuditRecords => Set<AuditRecordEntity>();
    public DbSet<LifecycleRunEntity> LifecycleRuns => Set<LifecycleRunEntity>();
    public DbSet<LifecycleStepEntity> LifecycleSteps => Set<LifecycleStepEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AuditRecordEntity>(entity =>
        {
            entity.ToTable("AuditRecords");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.ActorId).HasMaxLength(128).IsRequired();
            entity.Property(e => e.ActorName).HasMaxLength(256).IsRequired();
            entity.Property(e => e.ActorRole).HasMaxLength(64).IsRequired();
            entity.Property(e => e.Action).HasMaxLength(128).IsRequired();
            entity.Property(e => e.TargetId).HasMaxLength(128).IsRequired();
            entity.Property(e => e.TargetDisplayName).HasMaxLength(256).IsRequired();
            entity.Property(e => e.Result).HasMaxLength(32).IsRequired();
            entity.Property(e => e.CorrelationId).HasMaxLength(64).IsRequired();
            entity.HasIndex(e => e.OccurredAt);
            entity.HasIndex(e => e.CorrelationId);
        });

        modelBuilder.Entity<LifecycleRunEntity>(entity =>
        {
            entity.ToTable("LifecycleRuns");
            entity.HasKey(e => e.Id);
            entity.HasMany(e => e.Steps)
                .WithOne()
                .HasForeignKey(s => s.RunId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LifecycleStepEntity>(entity =>
        {
            entity.ToTable("LifecycleSteps");
            entity.HasKey(e => e.Id);
        });
    }
}

public sealed class AuditRecordEntity
{
    public Guid Id { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public string ActorId { get; set; } = string.Empty;
    public string ActorName { get; set; } = string.Empty;
    public string ActorRole { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string TargetId { get; set; } = string.Empty;
    public string TargetDisplayName { get; set; } = string.Empty;
    public string Result { get; set; } = string.Empty;
    public string? Detail { get; set; }
    public string CorrelationId { get; set; } = string.Empty;

    public static AuditRecordEntity FromDomain(AuditRecord record) => new()
    {
        Id = record.Id,
        OccurredAt = record.OccurredAt,
        ActorId = record.ActorId,
        ActorName = record.ActorName,
        ActorRole = record.ActorRole,
        Action = record.Action,
        TargetId = record.TargetId,
        TargetDisplayName = record.TargetDisplayName,
        Result = record.Result,
        Detail = record.Detail,
        CorrelationId = record.CorrelationId
    };

    public AuditRecord ToDomain() => new()
    {
        Id = Id,
        OccurredAt = OccurredAt,
        ActorId = ActorId,
        ActorName = ActorName,
        ActorRole = ActorRole,
        Action = Action,
        TargetId = TargetId,
        TargetDisplayName = TargetDisplayName,
        Result = Result,
        Detail = Detail,
        CorrelationId = CorrelationId
    };
}

public sealed class LifecycleRunEntity
{
    public Guid Id { get; set; }
    public LifecycleKind Kind { get; set; }
    public string TargetUserId { get; set; } = string.Empty;
    public string TargetDisplayName { get; set; } = string.Empty;
    public string ActorId { get; set; } = string.Empty;
    public string ActorName { get; set; } = string.Empty;
    public string ActorRole { get; set; } = string.Empty;
    public string? Reason { get; set; }
    public LifecycleStatus Status { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public string? TemporaryPassword { get; set; }
    public List<LifecycleStepEntity> Steps { get; set; } = [];
}

public sealed class LifecycleStepEntity
{
    public int Id { get; set; }
    public Guid RunId { get; set; }
    public int Ordinal { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public StepStatus Status { get; set; }
    public string? Detail { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}
