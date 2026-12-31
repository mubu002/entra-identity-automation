namespace IdentityAutomation.Web.Auth;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>
    /// Demo issues a local cookie after a labelled persona picker.
    /// EntraId uses OpenID Connect against Microsoft Entra ID.
    /// </summary>
    public string Mode { get; set; } = "Demo";
}

public static class AuthModes
{
    public const string Demo = "Demo";
    public const string EntraId = "EntraId";
}

public static class AuthorizationPolicies
{
    public const string CanManageLifecycle = "CanManageLifecycle";
    public const string CanViewAudit = "CanViewAudit";
}
