using System.Text.RegularExpressions;

namespace ProbHammer.Tests.Web;

/// <summary>Drives the real `/Import` -> `/LivePlay` flow over HTTP, session cookie included.</summary>
internal static partial class ImportTestHelper
{
    public static async Task<HttpResponseMessage> ImportAsync(HttpClient client, string exportText)
    {
        var html = await client.GetStringAsync("/Import", TestContext.Current.CancellationToken);
        return await PostImportAsync(client, exportText, ExtractAntiForgeryToken(html));
    }

    public static async Task<HttpResponseMessage> PostImportAsync(HttpClient client, string exportText, string token)
    {
        var formData = new Dictionary<string, string>
        {
            ["ExportText"] = exportText,
            ["__RequestVerificationToken"] = token
        };

        return await client.PostAsync("/Import", new FormUrlEncodedContent(formData), TestContext.Current.CancellationToken);
    }

    public static string ExtractAntiForgeryToken(string html)
    {
        var match = AntiForgeryTokenRegex().Match(html);
        if (!match.Success)
            throw new InvalidOperationException("Antiforgery token not found in /Import page response.");

        return match.Groups[1].Value;
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex AntiForgeryTokenRegex();
}
