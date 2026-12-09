using System.Net.Http.Headers;
using System.Text.Json;
using ProbHammer.Core.Domain.Import.Warmind;

namespace ProbHammer.Web.Services;

/// <summary>The <c>Warmind</c> configuration section. The anon key is Warmind's public browser key, not a secret.</summary>
public sealed class WarmindOptions
{
    public const string SectionName = "Warmind";

    public string ListLinkUrl { get; set; } = "";
    public string AnonKey { get; set; } = "";
}

public interface IWarmindListLinkClient
{
    /// <summary>The share code a list link points at; failures throw <see cref="WarmindImportException"/>.</summary>
    Task<string> ResolveAsync(string linkCode, CancellationToken cancellationToken = default);
}

/// <summary>Resolves a share link through Warmind's public <c>list_link</c> RPC, in one request.</summary>
public sealed class WarmindListLinkClient(HttpClient httpClient, WarmindOptions options) : IWarmindListLinkClient
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    public const string NotFoundMessage = "That Warmind link was not found. Check the link, or paste the list's share code instead.";

    public const string UnreachableMessage =
        "Warmind could not be reached. Try again, or paste the list's share code (it starts with WMR1) instead.";

    public const string UnexpectedReplyMessage =
        "Warmind sent an unexpected reply for that link. Paste the list's share code (it starts with WMR1) instead.";

    public async Task<string> ResolveAsync(string linkCode, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, options.ListLinkUrl);
        request.Content = JsonContent.Create(new { p_code = linkCode });
        request.Headers.Add("apikey", options.AnonKey);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.AnonKey);

        string body;
        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
                throw new WarmindImportException(UnreachableMessage);
            body = await response.Content.ReadAsStringAsync(cancellationToken);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            throw new WarmindImportException(UnreachableMessage);
        }

        JsonElement reply;
        try
        {
            reply = JsonSerializer.Deserialize<JsonElement>(body);
        }
        catch (JsonException)
        {
            throw new WarmindImportException(UnexpectedReplyMessage);
        }

        return reply.ValueKind switch
        {
            JsonValueKind.Null => throw new WarmindImportException(NotFoundMessage),
            JsonValueKind.String when reply.GetString() is { Length: 0 } => throw new WarmindImportException(NotFoundMessage),
            JsonValueKind.String when reply.GetString()!.StartsWith(WarmindShareInput.CodePrefix, StringComparison.Ordinal) =>
                reply.GetString()!,
            _ => throw new WarmindImportException(UnexpectedReplyMessage)
        };
    }
}
