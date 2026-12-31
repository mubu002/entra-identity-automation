using System.ComponentModel.DataAnnotations;
using IdentityAutomation.Application.Abstractions;
using IdentityAutomation.Application.Lifecycle;
using IdentityAutomation.Domain.Users;
using IdentityAutomation.Web.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IdentityAutomation.Web.Pages.Lifecycle;

[Authorize(Policy = AuthorizationPolicies.CanManageLifecycle)]
public sealed class MoveModel : PageModel
{
    private readonly IIdentityDirectory _directory;
    private readonly LifecycleOrchestrator _orchestrator;

    public MoveModel(IIdentityDirectory directory, LifecycleOrchestrator orchestrator)
    {
        _directory = directory;
        _orchestrator = orchestrator;
    }

    public DirectoryUser? DirectoryUser { get; private set; }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string? Error { get; private set; }

    public async Task<IActionResult> OnGetAsync(string id, CancellationToken cancellationToken)
    {
        DirectoryUser = await _directory.GetUserAsync(id, cancellationToken);
        if (DirectoryUser is null)
        {
            return Page();
        }

        Input = new InputModel
        {
            JobTitle = DirectoryUser.JobTitle,
            Department = DirectoryUser.Department,
            Function = DirectoryUser.Function
        };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string id, CancellationToken cancellationToken)
    {
        DirectoryUser = await _directory.GetUserAsync(id, cancellationToken);
        if (DirectoryUser is { AccountEnabled: false })
        {
            Error = "Cannot move a disabled account. Re-enable or onboard a new identity instead.";
            return Page();
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        try
        {
            var run = await _orchestrator.MoveAsync(
                new MoverRequest(id, Input.JobTitle, Input.Department, Input.Function, Input.Reason),
                User.ToActor(),
                cancellationToken);
            return RedirectToPage("/Lifecycle/Run", new { id = run.Id });
        }
        catch (LifecycleException ex)
        {
            Error = ex.Message;
            return Page();
        }
    }

    public sealed class InputModel
    {
        [Required]
        public string JobTitle { get; set; } = string.Empty;

        [Required]
        public string Department { get; set; } = string.Empty;

        public JobFunction Function { get; set; }

        public string? Reason { get; set; }
    }
}
