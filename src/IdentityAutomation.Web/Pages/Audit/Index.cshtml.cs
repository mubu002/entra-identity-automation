using IdentityAutomation.Application.Abstractions;
using IdentityAutomation.Domain.Audit;
using IdentityAutomation.Web.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IdentityAutomation.Web.Pages.Audit;

[Authorize(Policy = AuthorizationPolicies.CanViewAudit)]
public sealed class IndexModel : PageModel
{
    private readonly IAuditLog _auditLog;

    public IndexModel(IAuditLog auditLog)
    {
        _auditLog = auditLog;
    }

    [BindProperty(SupportsGet = true)]
    public string? Actor { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Target { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? AuditAction { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Result { get; set; }

    [BindProperty(SupportsGet = true)]
    public DateOnly? From { get; set; }

    [BindProperty(SupportsGet = true)]
    public DateOnly? To { get; set; }

    public IReadOnlyList<AuditRecord> Records { get; private set; } = [];

    public string ExportUrl
    {
        get
        {
            var query = new Dictionary<string, string?>();
            if (!string.IsNullOrWhiteSpace(Actor)) query["actor"] = Actor;
            if (!string.IsNullOrWhiteSpace(Target)) query["target"] = Target;
            if (!string.IsNullOrWhiteSpace(AuditAction)) query["action"] = AuditAction;
            if (!string.IsNullOrWhiteSpace(Result)) query["result"] = Result;
            if (From is DateOnly from) query["from"] = from.ToString("yyyy-MM-dd");
            if (To is DateOnly to) query["to"] = to.ToString("yyyy-MM-dd");
            var encoded = string.Join("&", query.Select(pair => $"{pair.Key}={Uri.EscapeDataString(pair.Value!)}"));
            return string.IsNullOrEmpty(encoded) ? "/api/audit/export" : $"/api/audit/export?{encoded}";
        }
    }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Records = await _auditLog.QueryAsync(BuildQuery(), cancellationToken);
    }

    private AuditQuery BuildQuery() => new(
        Take: 300,
        Actor: Actor,
        Target: Target,
        Action: AuditAction,
        Result: Result,
        FromUtc: From is DateOnly from ? new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) : null,
        ToUtc: To is DateOnly to ? new DateTimeOffset(to.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero) : null);
}
