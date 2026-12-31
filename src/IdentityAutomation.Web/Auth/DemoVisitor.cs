namespace IdentityAutomation.Web.Auth;

public static class DemoVisitor
{
    public const string CookieName = "IdentityAutomation.Visitor";
    public const string ItemKey = "DemoVisitorId";
}

public interface IDemoVisitorAccessor
{
    string VisitorId { get; }
}

public sealed class DemoVisitorAccessor : IDemoVisitorAccessor, IdentityAutomation.Infrastructure.Demo.IDemoVisitorIdAccessor
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public DemoVisitorAccessor(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public string VisitorId
    {
        get
        {
            var context = _httpContextAccessor.HttpContext;
            if (context?.Items[DemoVisitor.ItemKey] is string visitorId && !string.IsNullOrWhiteSpace(visitorId))
            {
                return visitorId;
            }

            return "local";
        }
    }
}
