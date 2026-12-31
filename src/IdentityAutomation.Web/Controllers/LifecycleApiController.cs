using IdentityAutomation.Application.Abstractions;
using IdentityAutomation.Application.Audit;
using IdentityAutomation.Application.Lifecycle;
using IdentityAutomation.Domain.Lifecycle;
using IdentityAutomation.Domain.Users;
using IdentityAutomation.Web.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IdentityAutomation.Web.Controllers;

[ApiController]
[Route("api")]
[Authorize]
public sealed class LifecycleApiController : ControllerBase
{
    private readonly IIdentityDirectory _directory;
    private readonly LifecycleOrchestrator _orchestrator;
    private readonly IAuditLog _auditLog;

    public LifecycleApiController(
        IIdentityDirectory directory,
        LifecycleOrchestrator orchestrator,
        IAuditLog auditLog)
    {
        _directory = directory;
        _orchestrator = orchestrator;
        _auditLog = auditLog;
    }

    [HttpGet("users")]
    public async Task<ActionResult<IReadOnlyList<DirectoryUser>>> ListUsers(CancellationToken cancellationToken)
    {
        return Ok(await _directory.ListUsersAsync(cancellationToken));
    }

    [HttpGet("users/{id}")]
    public async Task<ActionResult<DirectoryUser>> GetUser(string id, CancellationToken cancellationToken)
    {
        var user = await _directory.GetUserAsync(id, cancellationToken);
        return user is null ? NotFound() : Ok(user);
    }

    [HttpPost("lifecycle/offboard")]
    [Authorize(Policy = AuthorizationPolicies.CanManageLifecycle)]
    public async Task<IActionResult> Offboard([FromBody] OffboardRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var run = await _orchestrator.OffboardAsync(request.UserId, User.ToActor(), request.Reason, cancellationToken);
            return Ok(run);
        }
        catch (LifecycleException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("lifecycle/onboard")]
    [Authorize(Policy = AuthorizationPolicies.CanManageLifecycle)]
    public async Task<IActionResult> Onboard([FromBody] OnboardRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var run = await _orchestrator.OnboardAsync(
                new JoinerRequest(
                    request.GivenName,
                    request.Surname,
                    request.UserPrincipalName,
                    request.JobTitle,
                    request.Department,
                    request.Function),
                User.ToActor(),
                cancellationToken);
            return Ok(WithoutSecrets(run));
        }
        catch (LifecycleException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("lifecycle/runs/{id:guid}")]
    [Authorize(Policy = AuthorizationPolicies.CanManageLifecycle)]
    public async Task<IActionResult> GetRun(Guid id, CancellationToken cancellationToken)
    {
        var run = await _orchestrator.GetRunAsync(id, cancellationToken);
        return run is null ? NotFound() : Ok(WithoutSecrets(run));
    }

    private static LifecycleRun WithoutSecrets(LifecycleRun run)
    {
        run.TemporaryPassword = null;
        return run;
    }

    [HttpGet("audit")]
    [Authorize(Policy = AuthorizationPolicies.CanViewAudit)]
    public async Task<IActionResult> Audit(
        [FromQuery] string? actor,
        [FromQuery] string? target,
        [FromQuery] string? action,
        [FromQuery] string? result,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        CancellationToken cancellationToken)
    {
        var records = await _auditLog.QueryAsync(BuildAuditQuery(actor, target, action, result, from, to), cancellationToken);
        return Ok(records);
    }

    [HttpGet("audit/export")]
    [Authorize(Policy = AuthorizationPolicies.CanViewAudit)]
    public async Task<IActionResult> ExportAudit(
        [FromQuery] string? actor,
        [FromQuery] string? target,
        [FromQuery] string? action,
        [FromQuery] string? result,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        CancellationToken cancellationToken)
    {
        var records = await _auditLog.QueryAsync(BuildAuditQuery(actor, target, action, result, from, to, take: 500), cancellationToken);
        var csv = AuditCsvFormatter.Format(records);
        return File(System.Text.Encoding.UTF8.GetBytes(csv), "text/csv", "audit-export.csv");
    }

    private static AuditQuery BuildAuditQuery(
        string? actor,
        string? target,
        string? action,
        string? result,
        DateOnly? from,
        DateOnly? to,
        int take = 200) =>
        new(
            Take: take,
            Actor: actor,
            Target: target,
            Action: action,
            Result: result,
            FromUtc: from is DateOnly fromDate ? new DateTimeOffset(fromDate.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) : null,
            ToUtc: to is DateOnly toDate ? new DateTimeOffset(toDate.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero) : null);
}

public sealed record OffboardRequest(string UserId, string? Reason);

public sealed record OnboardRequest(
    string GivenName,
    string Surname,
    string UserPrincipalName,
    string JobTitle,
    string Department,
    JobFunction Function);
