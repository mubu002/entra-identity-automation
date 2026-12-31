using IdentityAutomation.Application.Abstractions;
using IdentityAutomation.Application.Lifecycle;
using IdentityAutomation.Domain.Users;
using IdentityAutomation.Web.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IdentityAutomation.Web.Pages.Lifecycle;

[Authorize(Policy = AuthorizationPolicies.CanManageLifecycle)]
public sealed class OffboardModel : PageModel
{
    private readonly IIdentityDirectory _directory;
    private readonly LifecycleOrchestrator _orchestrator;

    public OffboardModel(IIdentityDirectory directory, LifecycleOrchestrator orchestrator)
    {
        _directory = directory;
        _orchestrator = orchestrator;
    }

    [BindProperty]
    public string UserId { get; set; } = string.Empty;

    [BindProperty]
    public string? Reason { get; set; }

    public IReadOnlyList<DirectoryUser> Users { get; private set; } = [];
    public string? Error { get; private set; }

    public async Task OnGetAsync(string? userId, CancellationToken cancellationToken)
    {
        await LoadUsersAsync(cancellationToken);
        if (!string.IsNullOrWhiteSpace(userId))
        {
            UserId = userId;
        }
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        await LoadUsersAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(UserId))
        {
            Error = "Select a user to offboard.";
            return Page();
        }

        try
        {
            var run = await _orchestrator.OffboardAsync(UserId, User.ToActor(), Reason, cancellationToken);
            return RedirectToPage("/Lifecycle/Run", new { id = run.Id });
        }
        catch (LifecycleException ex)
        {
            Error = ex.Message;
            return Page();
        }
    }

    private async Task LoadUsersAsync(CancellationToken cancellationToken)
    {
        var users = await _directory.ListUsersAsync(cancellationToken);
        Users = users.Where(u => u.AccountEnabled).ToList();
    }
}
