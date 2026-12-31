using IdentityAutomation.Application.Lifecycle;
using IdentityAutomation.Domain.Lifecycle;
using IdentityAutomation.Web.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IdentityAutomation.Web.Pages.Lifecycle;

[Authorize(Policy = AuthorizationPolicies.CanManageLifecycle)]
public sealed class RunsModel : PageModel
{
    private readonly LifecycleOrchestrator _orchestrator;

    public RunsModel(LifecycleOrchestrator orchestrator)
    {
        _orchestrator = orchestrator;
    }

    public IReadOnlyList<LifecycleRun> Runs { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Runs = await _orchestrator.ListRunsAsync(cancellationToken);
    }
}
