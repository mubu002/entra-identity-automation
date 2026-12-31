using IdentityAutomation.Application.Abstractions;
using IdentityAutomation.Application.Lifecycle;
using IdentityAutomation.Domain.Identity;
using IdentityAutomation.Domain.Lifecycle;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IdentityAutomation.Web.Pages;

public sealed class IndexModel : PageModel
{
    private readonly IIdentityDirectory _directory;
    private readonly LifecycleOrchestrator _orchestrator;

    public IndexModel(IIdentityDirectory directory, LifecycleOrchestrator orchestrator)
    {
        _directory = directory;
        _orchestrator = orchestrator;
    }

    public int UserCount { get; private set; }
    public int EnabledCount { get; private set; }
    public int DisabledCount { get; private set; }
    public int RunCount { get; private set; }
    public string Role { get; private set; } = AppRoles.Employee;
    public bool CanManage { get; private set; }
    public IReadOnlyList<LifecycleRun> RecentRuns { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var users = await _directory.ListUsersAsync(cancellationToken);
        UserCount = users.Count;
        EnabledCount = users.Count(u => u.AccountEnabled);
        DisabledCount = users.Count(u => !u.AccountEnabled);
        Role = AppRoles.All.FirstOrDefault(User.IsInRole) ?? AppRoles.Employee;
        CanManage = User.IsInRole(AppRoles.HRManager) || User.IsInRole(AppRoles.ITAdmin);

        if (CanManage)
        {
            var runs = await _orchestrator.ListRunsAsync(cancellationToken);
            RunCount = runs.Count;
            RecentRuns = runs.Take(8).ToList();
        }
    }
}
