using System.Net;
using System.Text.RegularExpressions;
using IdentityAutomation.Web.Auth;

namespace IdentityAutomation.Tests.Web;

internal static class DemoAuthClient
{
    public static async Task SignInAsync(HttpClient client, DemoPersona persona)
    {
        var loginPage = await client.GetAsync("/Account/Login");
        loginPage.EnsureSuccessStatusCode();
        var html = await loginPage.Content.ReadAsStringAsync();
        var token = ExtractAntiforgery(html);

        var response = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["personaId"] = persona.Id,
            ["__RequestVerificationToken"] = token
        }));

        if (response.StatusCode is HttpStatusCode.OK)
        {
            return;
        }

        response.StatusCode.ShouldBeRedirect();
    }

    public static string ExtractAntiforgery(string html)
    {
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"|value=\"([^\"]+)\"[^>]*name=\"__RequestVerificationToken\"");
        if (!match.Success)
        {
            throw new InvalidOperationException("Antiforgery token was not found on the login page.");
        }

        return match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
    }

    private static void ShouldBeRedirect(this HttpStatusCode statusCode)
    {
        if (statusCode is not HttpStatusCode.Redirect and not HttpStatusCode.Found and not HttpStatusCode.RedirectKeepVerb)
        {
            throw new InvalidOperationException($"Expected redirect after demo sign-in, got {statusCode}.");
        }
    }
}
