using System.Net;
using System.Text;
using FluentAssertions;
using ProbHammer.Core.Domain.Import.Warmind;
using ProbHammer.Web.Services;

namespace ProbHammer.Tests.Web;

public class WarmindListLinkClientTests
{
    private static readonly WarmindOptions Options = new() { ListLinkUrl = "https://warmind.test/rpc/list_link", AnonKey = "anon" };

    [Fact]
    public async Task AKnownCode_ResolvesToItsShareCode()
    {
        HttpRequestMessage? sent = null;
        string? sentBody = null;
        var client = Client(async request =>
        {
            sent = request;
            sentBody = await request.Content!.ReadAsStringAsync(TestContext.Current.CancellationToken);
            return Reply("\"WMR1abc\"");
        });

        var code = await client.ResolveAsync("YV99UC46Y2", TestContext.Current.CancellationToken);

        code.Should().Be("WMR1abc");
        sent!.Method.Should().Be(HttpMethod.Post);
        sent.RequestUri.Should().Be(new Uri(Options.ListLinkUrl));
        sent.Headers.GetValues("apikey").Should().Equal("anon");
        sent.Headers.Authorization!.ToString().Should().Be("Bearer anon");
        sentBody.Should().Be("""{"p_code":"YV99UC46Y2"}""");
    }

    [Fact]
    public async Task AnUnknownCode_IsReportedAsNotFound()
    {
        var act = () => Client(_ => Task.FromResult(Reply("null"))).ResolveAsync("AAAAAAAAAA", TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<WarmindImportException>().WithMessage(WarmindListLinkClient.NotFoundMessage);
    }

    [Fact]
    public async Task ATimeout_IsReportedAsUnreachable()
    {
        var handler = new StubHandler(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return Reply("null");
        });
        var client = new WarmindListLinkClient(new HttpClient(handler) { Timeout = TimeSpan.FromMilliseconds(50) }, Options);

        var act = () => client.ResolveAsync("YV99UC46Y2", TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<WarmindImportException>().WithMessage(WarmindListLinkClient.UnreachableMessage);
    }

    [Fact]
    public async Task AFailedRequest_IsReportedAsUnreachable()
    {
        var act = () => Client(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)))
            .ResolveAsync("YV99UC46Y2", TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<WarmindImportException>().WithMessage(WarmindListLinkClient.UnreachableMessage);
    }

    [Theory]
    [InlineData("<html>maintenance</html>")]
    [InlineData("{\"code\":\"WMR1abc\"}")]
    [InlineData("\"not a share code\"")]
    public async Task AMalformedReply_IsReportedAsUnexpected(string body)
    {
        var act = () => Client(_ => Task.FromResult(Reply(body))).ResolveAsync("YV99UC46Y2", TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<WarmindImportException>().WithMessage(WarmindListLinkClient.UnexpectedReplyMessage);
    }

    private static WarmindListLinkClient Client(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) =>
        new(new HttpClient(new StubHandler((request, _) => respond(request))), Options);

    private static HttpResponseMessage Reply(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            respond(request, cancellationToken);
    }
}
