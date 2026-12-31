using IdentityAutomation.Application.Lifecycle;
using IdentityAutomation.Domain.Lifecycle;
using IdentityAutomation.Web.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IdentityAutomation.Web.Pages.Lifecycle;

[Authorize(Policy = AuthorizationPolicies.CanManageLifecycle)]
public sealed class RunModel : PageModel
{
    private readonly LifecycleOrchestrator _orchestrator;

    public RunModel(LifecycleOrchestrator orchestrator)
    {
        _orchestrator = orchestrator;
    }

    public LifecycleRun? Run { get; private set; }
    public string? OneTimeTemporaryPassword { get; private set; }

    public async Task OnGetAsync(Guid id, CancellationToken cancellationToken)
    {
        Run = await _orchestrator.GetRunAsync(id, cancellationToken);
        OneTimeTemporaryPassword = TempData["JoinerTemporaryPassword"] as string;
    }
}
