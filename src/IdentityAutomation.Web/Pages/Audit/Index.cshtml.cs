using IdentityAutomation.Application.Abstractions;
using IdentityAutomation.Domain.Audit;
using IdentityAutomation.Web.Auth;
using Microsoft.AspNetCore.Authorization;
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

    public IReadOnlyList<AuditRecord> Records { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Records = await _auditLog.QueryAsync(new AuditQuery(Take: 300), cancellationToken);
    }
}
