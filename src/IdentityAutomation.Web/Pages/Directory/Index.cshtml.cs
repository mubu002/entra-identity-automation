using IdentityAutomation.Application.Abstractions;
using IdentityAutomation.Domain.Users;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IdentityAutomation.Web.Pages.Directory;

public sealed class IndexModel : PageModel
{
    private readonly IIdentityDirectory _directory;

    public IndexModel(IIdentityDirectory directory)
    {
        _directory = directory;
    }

    public IReadOnlyList<DirectoryUser> Users { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Users = await _directory.ListUsersAsync(cancellationToken);
    }
}
