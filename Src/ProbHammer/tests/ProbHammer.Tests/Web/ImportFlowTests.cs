using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ProbHammer.Core.Domain.Catalogue;
using ProbHammer.Core.Domain.Import.Warmind;
using ProbHammer.Tests.Domain.Import.Warmind;
using ProbHammer.Web.Pages;
using ProbHammer.Web.Services;
using static ProbHammer.Tests.Web.ImportTestHelper;

namespace ProbHammer.Tests.Web;

/// <summary>The real `/Import` -> `/LivePlay` flow over HTTP, with Warmind's list-link service replaced by a stub.</summary>
public class ImportFlowTests : IClassFixture<WebApplicationFactory<Program>>
{
    private const string DecemberLink = "https://warmind.online/l/YV99UC46Y2";
    private const string UnknownLink = "https://warmind.online/l/AAAAAAAAAA";
    private const string UnreachableLink = "https://warmind.online/l/ZZZZZZZZZZ";

    private static readonly string Templars = WarmindTestData.DecemberTemplarsCode;

    private static readonly string Custodes = WarmindTestData.Encode(
        """{"n":"Custodes","f":"adeptus-custodes","e":"11e","l":1000,"d":["Shadowkeepers"],"u":[{"i":"custodian-guard","c":{"counts":{"Custodian Guard":4}}}]}""");

    private readonly WebApplicationFactory<Program> _factory;
    private readonly StubLinkClient _links = new();

    public ImportFlowTests(WebApplicationFactory<Program> factory) =>
        _factory = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.Replace(ServiceDescriptor.Singleton<IWarmindListLinkClient>(_links))));

    private sealed class StubLinkClient : IWarmindListLinkClient
    {
        public int Calls;

        public Task<string> ResolveAsync(string linkCode, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Calls);
            return linkCode switch
            {
                "YV99UC46Y2" => Task.FromResult(WarmindTestData.DecemberTemplarsCode),
                "ZZZZZZZZZZ" => throw new WarmindImportException(WarmindListLinkClient.UnreachableMessage),
                _ => throw new WarmindImportException(WarmindListLinkClient.NotFoundMessage)
            };
        }
    }

    private static async Task<string> HtmlOf(HttpResponseMessage response) =>
        await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

    private static async Task<string> ImportPageErrorFor(HttpClient client, string pasted)
    {
        var response = await ImportAsync(client, pasted);
        response.EnsureSuccessStatusCode();
        response.RequestMessage!.RequestUri!.AbsolutePath.Should().Be("/Import");
        var html = await HtmlOf(response);
        html.Should().Contain("import-error");
        return html;
    }

    [Fact]
    public async Task ASuccessfulShareLinkImport_RedirectsToLivePlay_WhichRendersTheImportedArmy()
    {
        var client = _factory.CreateClient();

        var response = await ImportAsync(client, DecemberLink);

        response.EnsureSuccessStatusCode();
        response.RequestMessage!.RequestUri!.AbsolutePath.Should().Be("/LivePlay");
        (await HtmlOf(response)).Should().Contain("Crusader Squad with Chaplain Grimaldus")
            .And.Contain("Crusader Squad with Marshal")
            .And.Contain("Sword Brethren Squad with High Marshal Helbrecht")
            .And.Contain("Repulsor Executioner");
    }

    [Fact]
    public async Task ASuccessfulShareCodeImport_RedirectsToLivePlay_WithoutContactingWarmind()
    {
        var client = _factory.CreateClient();

        var response = await ImportAsync(client, Templars);

        response.RequestMessage!.RequestUri!.AbsolutePath.Should().Be("/LivePlay");
        (await HtmlOf(response)).Should().Contain("Impulsor");
        _links.Calls.Should().Be(0);
    }

    [Theory]
    [InlineData("this is not a Warmind share link or code at all")]
    [InlineData("WMR1this-is-not-base64")]
    public async Task UnparseableText_IsReportedOnTheImportPage_WithoutCrashing(string pasted)
    {
        await ImportPageErrorFor(_factory.CreateClient(), pasted);
    }

    [Fact]
    public async Task AnUnresolvableDatasheet_IsReportedOnTheImportPage_WithoutCrashing()
    {
        var code = WarmindTestData.Encode(
            """{"f":"black-templars","e":"11e","l":1000,"d":[],"u":[{"i":"nonexistent-warboss-xyz","c":{"counts":{}}}]}""");

        (await ImportPageErrorFor(_factory.CreateClient(), code)).Should().Contain("nonexistent-warboss-xyz");
    }

    [Fact]
    public async Task AnUnknownLink_IsReportedAsNotFound()
    {
        (await ImportPageErrorFor(_factory.CreateClient(), UnknownLink)).Should().Contain("was not found");
    }

    [Fact]
    public async Task AnUnreachableWarmind_IsReported_SuggestingTheShareCode()
    {
        (await ImportPageErrorFor(_factory.CreateClient(), UnreachableLink))
            .Should().Contain("could not be reached").And.Contain("share code");
    }

    [Fact]
    public async Task FailedImport_LeavesAPreviouslySuccessfulSessionImportUntouched()
    {
        var client = _factory.CreateClient();
        await ImportAsync(client, Templars);

        await ImportPageErrorFor(client, UnknownLink);

        var liveResponse = await client.GetAsync("/LivePlay", TestContext.Current.CancellationToken);
        liveResponse.RequestMessage!.RequestUri!.AbsolutePath.Should().Be("/LivePlay");
        (await HtmlOf(liveResponse)).Should().Contain("Impulsor");
    }

    [Fact]
    public async Task TwoConcurrentSessions_EachSeeOnlyTheirOwnImportedArmyList()
    {
        var clientA = _factory.CreateClient();
        var clientB = _factory.CreateClient();

        await ImportAsync(clientA, Templars);
        await ImportAsync(clientB, Custodes);

        var htmlA = await clientA.GetStringAsync("/LivePlay", TestContext.Current.CancellationToken);
        var htmlB = await clientB.GetStringAsync("/LivePlay", TestContext.Current.CancellationToken);

        htmlA.Should().Contain("Impulsor").And.NotContain("Custodian Guard");
        htmlB.Should().Contain("Custodian Guard").And.NotContain("Impulsor");
    }

    [Fact]
    public async Task LivePlay_WithNoActiveSessionImport_RedirectsToImport()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync("/LivePlay", TestContext.Current.CancellationToken);

        ((int)response.StatusCode).Should().BeInRange(300, 399);
        response.Headers.Location!.OriginalString.Should().Be("/Import");
    }

    [Fact]
    public async Task LivePlay_RebuildsFromTheStoredCode_WithoutContactingWarmindAgain()
    {
        var client = _factory.CreateClient();
        await ImportAsync(client, DecemberLink);

        var first = await client.GetStringAsync("/LivePlay", TestContext.Current.CancellationToken);
        var second = await client.GetStringAsync("/LivePlay", TestContext.Current.CancellationToken);

        first.Should().Contain("Impulsor");
        second.Should().Contain("Impulsor");
        _links.Calls.Should().Be(1);
    }

    [Fact]
    public async Task SiteRoot_WithACurrentList_LandsOnLivePlay()
    {
        var client = _factory.CreateClient();
        await ImportAsync(client, Templars);

        var response = await client.GetAsync("/", TestContext.Current.CancellationToken);

        response.RequestMessage!.RequestUri!.AbsolutePath.Should().Be("/LivePlay");
        (await HtmlOf(response)).Should().Contain("Impulsor");
    }

    [Fact]
    public async Task SiteRoot_WithoutAList_LandsOnImport()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/", TestContext.Current.CancellationToken);

        response.RequestMessage!.RequestUri!.AbsolutePath.Should().Be("/Import");
    }

    [Fact]
    public async Task ImportPage_AsksForAWarmindLinkOrCode_AndCreditsWarmind()
    {
        var html = await _factory.CreateClient().GetStringAsync("/Import", TestContext.Current.CancellationToken);

        html.Should().Contain("<form method=\"post\" action=\"/Import\">")
            .And.Contain("Warmind share link or share code")
            .And.Contain("<a href=\"https://warmind.online\">Warmind</a>");
    }

    [Fact]
    public async Task ExpiredForm_ReRendersImport_WithThePasteKept_AndLeavesTheSessionListUnchanged()
    {
        var client = _factory.CreateClient();
        await ImportAsync(client, Templars);
        var staleToken = ExtractAntiForgeryToken(
            await _factory.CreateClient().GetStringAsync("/Import", TestContext.Current.CancellationToken));

        var response = await PostImportAsync(client, UnknownLink, staleToken);

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        response.RequestMessage!.RequestUri!.AbsolutePath.Should().Be("/Import");
        (await HtmlOf(response)).Should().Contain("This page had expired").And.Contain(UnknownLink);
        (await client.GetStringAsync("/LivePlay", TestContext.Current.CancellationToken)).Should().Contain("Impulsor");
        _links.Calls.Should().Be(0);
    }

    [Fact]
    public async Task ExpiredForm_SubmittedAgainFromTheReRenderedPage_Imports()
    {
        var client = _factory.CreateClient();
        var staleToken = ExtractAntiForgeryToken(
            await _factory.CreateClient().GetStringAsync("/Import", TestContext.Current.CancellationToken));
        var reRendered = await HtmlOf(await PostImportAsync(client, Templars, staleToken));

        var response = await PostImportAsync(client, Templars, ExtractAntiForgeryToken(reRendered));

        response.RequestMessage!.RequestUri!.AbsolutePath.Should().Be("/LivePlay");
    }

    [Fact]
    public async Task ImportWithNoTokenAtAll_ImportsNothing()
    {
        var client = _factory.CreateClient();

        var response = await client.PostAsync("/Import", new FormUrlEncodedContent(
                new Dictionary<string, string> { ["ExportText"] = Templars }),
            TestContext.Current.CancellationToken);

        response.RequestMessage!.RequestUri!.AbsolutePath.Should().Be("/Import");
        (await client.GetAsync("/LivePlay", TestContext.Current.CancellationToken))
            .RequestMessage!.RequestUri!.AbsolutePath.Should().Be("/Import");
    }

    private static string ImportIdOf(string liveHtml) =>
        System.Text.RegularExpressions.Regex.Match(liveHtml, "data-import-id=\"([^\"]+)\"").Groups[1].Value;

    [Fact]
    public async Task EachSuccessfulImport_RendersADifferentImportId_StableAcrossRenders()
    {
        var client = _factory.CreateClient();
        await ImportAsync(client, Templars);
        var first = ImportIdOf(await client.GetStringAsync("/LivePlay", TestContext.Current.CancellationToken));
        var again = ImportIdOf(await client.GetStringAsync("/LivePlay", TestContext.Current.CancellationToken));

        await ImportAsync(client, Templars);
        var second = ImportIdOf(await client.GetStringAsync("/LivePlay", TestContext.Current.CancellationToken));

        first.Should().NotBeEmpty().And.Be(again);
        second.Should().NotBeEmpty().And.NotBe(first);
    }

    private static async Task SelectTheirChargeAsync(HttpClient client) =>
        (await client.PostAsJsonAsync("/api/live-play/casualties",
            new LivePlaySyncRequest([], [], new PhaseTurnAdjustment(GameTurn.Theirs, GamePhase.Charge)),
            TestContext.Current.CancellationToken)).EnsureSuccessStatusCode();

    private static bool TheirChargeIsSelected(string liveHtml) =>
        liveHtml.Contains("class=\"phase-turn-toggle\" data-turn=\"theirs\"")
        && liveHtml.Contains("class=\"phase-turn-cell is-active\" data-phase=\"charge\"");

    [Fact]
    public async Task ASuccessfulImport_ResetsPhaseTurnToDefault()
    {
        var client = _factory.CreateClient();
        await ImportAsync(client, Templars);
        await SelectTheirChargeAsync(client);
        TheirChargeIsSelected(await client.GetStringAsync("/LivePlay", TestContext.Current.CancellationToken))
            .Should().BeTrue();

        await ImportAsync(client, Custodes);

        TheirChargeIsSelected(await client.GetStringAsync("/LivePlay", TestContext.Current.CancellationToken))
            .Should().BeFalse();
    }

    [Fact]
    public async Task AFailedOrExpiredImport_KeepsPhaseTurn()
    {
        var client = _factory.CreateClient();
        await ImportAsync(client, Templars);
        await SelectTheirChargeAsync(client);
        var staleToken = ExtractAntiForgeryToken(
            await _factory.CreateClient().GetStringAsync("/Import", TestContext.Current.CancellationToken));

        await ImportAsync(client, UnknownLink);
        await PostImportAsync(client, Custodes, staleToken);

        TheirChargeIsSelected(await client.GetStringAsync("/LivePlay", TestContext.Current.CancellationToken))
            .Should().BeTrue();
    }

    [Fact]
    public async Task LivePlay_LinksToImport_AboveTheArmyHeader()
    {
        var client = _factory.CreateClient();
        await ImportAsync(client, Templars);

        var html = await client.GetStringAsync("/LivePlay", TestContext.Current.CancellationToken);

        var link = html.IndexOf("<a href=\"/Import\">Import a new list</a>", StringComparison.Ordinal);
        link.Should().BePositive().And.BeLessThan(html.IndexOf("army-header", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Import_LinksBackToTheCurrentList_OnlyWhenThereIsOne()
    {
        var client = _factory.CreateClient();
        const string backLink = "<a href=\"/LivePlay\">Back to current list</a>";

        (await client.GetStringAsync("/Import", TestContext.Current.CancellationToken)).Should().NotContain(backLink);
        await ImportAsync(client, Templars);
        (await client.GetStringAsync("/Import", TestContext.Current.CancellationToken)).Should().Contain(backLink);
    }

    [Fact]
    public async Task VisitingImport_WithoutImporting_ChangesNoState()
    {
        var client = _factory.CreateClient();
        await ImportAsync(client, Templars);
        await SelectTheirChargeAsync(client);
        var before = ImportIdOf(await client.GetStringAsync("/LivePlay", TestContext.Current.CancellationToken));

        await client.GetStringAsync("/Import", TestContext.Current.CancellationToken);

        var after = await client.GetStringAsync("/LivePlay", TestContext.Current.CancellationToken);
        ImportIdOf(after).Should().Be(before);
        TheirChargeIsSelected(after).Should().BeTrue();
    }
}