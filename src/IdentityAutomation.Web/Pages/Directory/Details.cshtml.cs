using IdentityAutomation.Application.Abstractions;
using IdentityAutomation.Domain.Identity;
using IdentityAutomation.Domain.Users;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IdentityAutomation.Web.Pages.Directory;

public sealed class DetailsModel : PageModel
{
    private readonly IIdentityDirectory _directory;

    public DetailsModel(IIdentityDirectory directory)
    {
        _directory = directory;
    }

    public DirectoryUser? DirectoryUser { get; private set; }
    public bool CanManage { get; private set; }

    public async Task OnGetAsync(string id, CancellationToken cancellationToken)
    {
        DirectoryUser = await _directory.GetUserAsync(id, cancellationToken);
        CanManage = User.IsInRole(AppRoles.HRManager) || User.IsInRole(AppRoles.ITAdmin);
    }
}
