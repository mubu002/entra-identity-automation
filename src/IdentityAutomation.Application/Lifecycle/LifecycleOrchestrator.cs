using IdentityAutomation.Application.Abstractions;
using IdentityAutomation.Domain.Access;
using IdentityAutomation.Domain.Audit;
using IdentityAutomation.Domain.Lifecycle;
using IdentityAutomation.Domain.Users;
using Microsoft.Extensions.Logging;

namespace IdentityAutomation.Application.Lifecycle;

public sealed class LifecycleOrchestrator
{
    private readonly IIdentityDirectory _directory;
    private readonly IAuditLog _auditLog;
    private readonly ILifecycleStore _store;
    private readonly IClock _clock;
    private readonly ILogger<LifecycleOrchestrator> _logger;

    public LifecycleOrchestrator(
        IIdentityDirectory directory,
        IAuditLog auditLog,
        ILifecycleStore store,
        IClock clock,
        ILogger<LifecycleOrchestrator> logger)
    {
        _directory = directory;
        _auditLog = auditLog;
        _store = store;
        _clock = clock;
        _logger = logger;
    }

    public Task<LifecycleRun?> GetRunAsync(Guid id, CancellationToken cancellationToken = default) =>
        _store.GetAsync(id, cancellationToken);

    public Task<IReadOnlyList<LifecycleRun>> ListRunsAsync(CancellationToken cancellationToken = default) =>
        _store.ListRecentAsync(50, cancellationToken);

    public async Task<LifecycleRun> OnboardAsync(JoinerRequest request, Actor actor, CancellationToken cancellationToken = default)
    {
        ValidateJoiner(request);

        var existing = await _directory.ListUsersAsync(cancellationToken);
        if (existing.Any(u => string.Equals(u.UserPrincipalName, request.UserPrincipalName, StringComparison.OrdinalIgnoreCase)))
        {
            throw new LifecycleException($"A user with UPN '{request.UserPrincipalName}' already exists.");
        }

        var displayName = $"{request.GivenName.Trim()} {request.Surname.Trim()}";
        var run = CreateRun(LifecycleKind.Joiner, pendingTargetId: "pending", displayName, actor, reason: "Joiner onboarding");
        run.Steps.AddRange(
        [
            Step("CreateUser", "Create the Entra ID user account"),
            Step("AssignGroups", "Assign security groups for the job function"),
            Step("AssignLicenses", "Assign Microsoft 365 licences")
        ]);

        await PersistRunningAsync(run, cancellationToken);

        var password = TemporaryPassword.Create();
        DirectoryUser? created = null;

        await ExecuteStepAsync(run, run.Steps[0], actor, displayName, async () =>
        {
            created = await _directory.CreateUserAsync(
                new CreateDirectoryUserRequest(
                    request.GivenName.Trim(),
                    request.Surname.Trim(),
                    request.UserPrincipalName.Trim(),
                    request.JobTitle.Trim(),
                    request.Department.Trim(),
                    request.Function,
                    password),
                cancellationToken);
            run.TargetUserId = created.Id;
            run.TargetDisplayName = created.DisplayName;
            run.TemporaryPassword = password;
            return $"Created {created.UserPrincipalName}";
        }, cancellationToken, continueOnFailure: false);

        if (created is null)
        {
            await CompleteAsync(run, cancellationToken);
            return run;
        }

        var package = AccessCatalog.For(request.Function);

        await ExecuteStepAsync(run, run.Steps[1], actor, created.DisplayName, async () =>
        {
            foreach (var groupId in package.GroupIds)
            {
                await _directory.AddGroupMemberAsync(created.Id, groupId, cancellationToken);
            }

            return $"Assigned {package.GroupIds.Count} group(s)";
        }, cancellationToken, continueOnFailure: true);

        await ExecuteStepAsync(run, run.Steps[2], actor, created.DisplayName, async () =>
        {
            foreach (var skuId in package.LicenseSkuIds)
            {
                await _directory.AssignLicenseAsync(created.Id, skuId, cancellationToken);
            }

            return $"Assigned {package.LicenseSkuIds.Count} licence(s)";
        }, cancellationToken, continueOnFailure: true);

        await CompleteAsync(run, cancellationToken);
        return run;
    }

    public async Task<LifecycleRun> MoveAsync(MoverRequest request, Actor actor, CancellationToken cancellationToken = default)
    {
        var user = await RequireUserAsync(request.UserId, cancellationToken);
        if (!user.AccountEnabled)
        {
            throw new LifecycleException("Cannot move a disabled account. Re-enable or onboard a new identity instead.");
        }

        var run = CreateRun(LifecycleKind.Mover, user.Id, user.DisplayName, actor, request.Reason);
        run.Steps.AddRange(
        [
            Step("UpdateProfile", "Update job title, department and function"),
            Step("ReconcileGroups", "Remove groups that no longer apply and add the new package"),
            Step("ReconcileLicenses", "Align licences with the new job function")
        ]);

        await PersistRunningAsync(run, cancellationToken);

        var previousPackage = AccessCatalog.For(user.Function);
        var nextPackage = AccessCatalog.For(request.Function);

        await ExecuteStepAsync(run, run.Steps[0], actor, user.DisplayName, async () =>
        {
            await _directory.UpdateUserAsync(
                new UpdateDirectoryUserRequest(user.Id, request.JobTitle.Trim(), request.Department.Trim(), request.Function),
                cancellationToken);
            return $"Moved to {request.JobTitle} / {request.Department}";
        }, cancellationToken, continueOnFailure: false);

        if (run.Steps[0].Status == StepStatus.Failed)
        {
            SkipRemaining(run, fromIndex: 1);
            await CompleteAsync(run, cancellationToken);
            return run;
        }

        await ExecuteStepAsync(run, run.Steps[1], actor, user.DisplayName, async () =>
        {
            var current = await RequireUserAsync(user.Id, cancellationToken);
            var desired = nextPackage.GroupIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var managed = previousPackage.GroupIds.Concat(nextPackage.GroupIds).ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var groupId in current.GroupIds.Where(id => managed.Contains(id) && !desired.Contains(id)).ToList())
            {
                await _directory.RemoveGroupMemberAsync(user.Id, groupId, cancellationToken);
            }

            foreach (var groupId in desired.Where(id => !current.GroupIds.Contains(id)))
            {
                await _directory.AddGroupMemberAsync(user.Id, groupId, cancellationToken);
            }

            return "Group membership reconciled";
        }, cancellationToken, continueOnFailure: true);

        await ExecuteStepAsync(run, run.Steps[2], actor, user.DisplayName, async () =>
        {
            var current = await RequireUserAsync(user.Id, cancellationToken);
            var desired = nextPackage.LicenseSkuIds.ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var sku in current.LicenseSkuIds.Where(id => !desired.Contains(id)).ToList())
            {
                await _directory.RemoveLicenseAsync(user.Id, sku, cancellationToken);
            }

            foreach (var sku in desired.Where(id => !current.LicenseSkuIds.Contains(id)))
            {
                await _directory.AssignLicenseAsync(user.Id, sku, cancellationToken);
            }

            return "Licences reconciled";
        }, cancellationToken, continueOnFailure: true);

        await CompleteAsync(run, cancellationToken);
        return run;
    }

    public async Task<LifecycleRun> OffboardAsync(string userId, Actor actor, string? reason, CancellationToken cancellationToken = default)
    {
        var user = await RequireUserAsync(userId, cancellationToken);
        if (string.Equals(user.UserPrincipalName, actor.Id, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(user.Id, actor.Id, StringComparison.OrdinalIgnoreCase))
        {
            throw new LifecycleException("You cannot offboard your own account.");
        }

        var run = CreateRun(LifecycleKind.Leaver, user.Id, user.DisplayName, actor, reason);
        run.Steps.AddRange(
        [
            Step("DisableAccount", "Block sign-in by disabling the account"),
            Step("RevokeSessions", "Revoke refresh tokens and active sign-in sessions"),
            Step("RemoveGroups", "Remove all security group memberships"),
            Step("RemoveLicenses", "Remove Microsoft 365 licences")
        ]);

        await PersistRunningAsync(run, cancellationToken);

        await ExecuteStepAsync(run, run.Steps[0], actor, user.DisplayName, async () =>
        {
            await _directory.DisableAccountAsync(user.Id, cancellationToken);
            return "Account disabled";
        }, cancellationToken, continueOnFailure: true);

        await ExecuteStepAsync(run, run.Steps[1], actor, user.DisplayName, async () =>
        {
            await _directory.RevokeSignInSessionsAsync(user.Id, cancellationToken);
            return "Sign-in sessions revoked";
        }, cancellationToken, continueOnFailure: true);

        await ExecuteStepAsync(run, run.Steps[2], actor, user.DisplayName, async () =>
        {
            var current = await RequireUserAsync(user.Id, cancellationToken);
            var groups = current.GroupIds.ToList();
            foreach (var groupId in groups)
            {
                await _directory.RemoveGroupMemberAsync(user.Id, groupId, cancellationToken);
            }

            return groups.Count == 0 ? "No group memberships to remove" : $"Removed {groups.Count} group membership(s)";
        }, cancellationToken, continueOnFailure: true);

        await ExecuteStepAsync(run, run.Steps[3], actor, user.DisplayName, async () =>
        {
            var current = await RequireUserAsync(user.Id, cancellationToken);
            var licenses = current.LicenseSkuIds.ToList();
            foreach (var sku in licenses)
            {
                await _directory.RemoveLicenseAsync(user.Id, sku, cancellationToken);
            }

            return licenses.Count == 0 ? "No licences to remove" : $"Removed {licenses.Count} licence(s)";
        }, cancellationToken, continueOnFailure: true);

        await CompleteAsync(run, cancellationToken);
        return run;
    }

    private async Task ExecuteStepAsync(
        LifecycleRun run,
        LifecycleStep step,
        Actor actor,
        string targetDisplayName,
        Func<Task<string>> action,
        CancellationToken cancellationToken,
        bool continueOnFailure)
    {
        if (step.Status == StepStatus.Skipped)
        {
            return;
        }

        step.Status = StepStatus.Running;
        await _store.SaveAsync(run, cancellationToken);

        try
        {
            var detail = await action();
            step.Status = StepStatus.Succeeded;
            step.Detail = detail;
            step.CompletedAt = _clock.UtcNow;
            await WriteAuditAsync(run, actor, step.Name, run.TargetUserId, targetDisplayName, AuditResults.Success, detail, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lifecycle step {Step} failed for {Target}", step.Name, run.TargetUserId);
            step.Status = StepStatus.Failed;
            step.Detail = ex.Message;
            step.CompletedAt = _clock.UtcNow;
            await WriteAuditAsync(run, actor, step.Name, run.TargetUserId, targetDisplayName, AuditResults.Failure, ex.Message, cancellationToken);

            if (!continueOnFailure)
            {
                SkipRemaining(run, run.Steps.IndexOf(step) + 1);
            }
        }

        await _store.SaveAsync(run, cancellationToken);
    }

    private async Task PersistRunningAsync(LifecycleRun run, CancellationToken cancellationToken)
    {
        run.Status = LifecycleStatus.Running;
        await _store.SaveAsync(run, cancellationToken);
        await WriteAuditAsync(
            run,
            new Actor(run.ActorId, run.ActorName, run.ActorRole),
            $"{run.Kind}Started",
            run.TargetUserId,
            run.TargetDisplayName,
            AuditResults.Success,
            run.Reason,
            cancellationToken);
    }

    private async Task CompleteAsync(LifecycleRun run, CancellationToken cancellationToken)
    {
        var failed = run.Steps.Count(s => s.Status == StepStatus.Failed);
        var succeeded = run.Steps.Count(s => s.Status == StepStatus.Succeeded);
        run.Status = failed == 0
            ? LifecycleStatus.Succeeded
            : succeeded == 0
                ? LifecycleStatus.Failed
                : LifecycleStatus.Partial;
        run.CompletedAt = _clock.UtcNow;
        await _store.SaveAsync(run, cancellationToken);
        await WriteAuditAsync(
            run,
            new Actor(run.ActorId, run.ActorName, run.ActorRole),
            $"{run.Kind}Completed",
            run.TargetUserId,
            run.TargetDisplayName,
            run.Status == LifecycleStatus.Succeeded ? AuditResults.Success : AuditResults.Failure,
            $"Status {run.Status}",
            cancellationToken);
    }

    private Task WriteAuditAsync(
        LifecycleRun run,
        Actor actor,
        string action,
        string targetId,
        string targetDisplayName,
        string result,
        string? detail,
        CancellationToken cancellationToken) =>
        _auditLog.AppendAsync(
            new AuditRecord
            {
                OccurredAt = _clock.UtcNow,
                ActorId = actor.Id,
                ActorName = actor.DisplayName,
                ActorRole = actor.Role,
                Action = action,
                TargetId = targetId,
                TargetDisplayName = targetDisplayName,
                Result = result,
                Detail = detail,
                CorrelationId = run.Id.ToString("N")
            },
            cancellationToken);

    private LifecycleRun CreateRun(LifecycleKind kind, string pendingTargetId, string displayName, Actor actor, string? reason) =>
        new()
        {
            Kind = kind,
            TargetUserId = pendingTargetId,
            TargetDisplayName = displayName,
            ActorId = actor.Id,
            ActorName = actor.DisplayName,
            ActorRole = actor.Role,
            Reason = reason,
            StartedAt = _clock.UtcNow
        };

    private async Task<DirectoryUser> RequireUserAsync(string userId, CancellationToken cancellationToken)
    {
        var user = await _directory.GetUserAsync(userId, cancellationToken);
        return user ?? throw new LifecycleException($"User '{userId}' was not found in the directory.");
    }

    private static void SkipRemaining(LifecycleRun run, int fromIndex)
    {
        for (var i = fromIndex; i < run.Steps.Count; i++)
        {
            if (run.Steps[i].Status == StepStatus.Pending)
            {
                run.Steps[i].Status = StepStatus.Skipped;
                run.Steps[i].Detail = "Skipped because a previous step failed.";
            }
        }
    }

    private static LifecycleStep Step(string name, string description) =>
        new() { Name = name, Description = description };

    private static void ValidateJoiner(JoinerRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.GivenName) ||
            string.IsNullOrWhiteSpace(request.Surname) ||
            string.IsNullOrWhiteSpace(request.UserPrincipalName) ||
            string.IsNullOrWhiteSpace(request.JobTitle) ||
            string.IsNullOrWhiteSpace(request.Department))
        {
            throw new LifecycleException("Given name, surname, UPN, job title and department are required.");
        }

        if (!request.UserPrincipalName.Contains('@', StringComparison.Ordinal))
        {
            throw new LifecycleException("User principal name must be an email-style UPN.");
        }
    }
}
