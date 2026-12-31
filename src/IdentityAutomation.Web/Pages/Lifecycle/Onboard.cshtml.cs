using System.ComponentModel.DataAnnotations;
using IdentityAutomation.Application.Lifecycle;
using IdentityAutomation.Domain.Users;
using IdentityAutomation.Web.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IdentityAutomation.Web.Pages.Lifecycle;

[Authorize(Policy = AuthorizationPolicies.CanManageLifecycle)]
public sealed class OnboardModel : PageModel
{
    private readonly LifecycleOrchestrator _orchestrator;

    public OnboardModel(LifecycleOrchestrator orchestrator)
    {
        _orchestrator = orchestrator;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string? Error { get; private set; }

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        try
        {
            var run = await _orchestrator.OnboardAsync(
                new JoinerRequest(
                    Input.GivenName,
                    Input.Surname,
                    Input.UserPrincipalName,
                    Input.JobTitle,
                    Input.Department,
                    Input.Function),
                User.ToActor(),
                cancellationToken);
            if (!string.IsNullOrWhiteSpace(run.TemporaryPassword))
            {
                TempData["JoinerTemporaryPassword"] = run.TemporaryPassword;
            }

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
        public string GivenName { get; set; } = string.Empty;

        [Required]
        public string Surname { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        public string UserPrincipalName { get; set; } = string.Empty;

        [Required]
        public string JobTitle { get; set; } = string.Empty;

        [Required]
        public string Department { get; set; } = string.Empty;

        public JobFunction Function { get; set; } = JobFunction.Employee;
    }
}
