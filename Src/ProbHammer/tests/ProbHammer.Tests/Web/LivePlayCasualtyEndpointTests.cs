using System.Net.Http.Json;
using System.Text.RegularExpressions;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using ProbHammer.Core.Domain.Catalogue;
using ProbHammer.Core.Domain.Roster;
using ProbHammer.Tests.Domain.Catalogue.Warmind;
using ProbHammer.Tests.Domain.Fixtures;
using ProbHammer.Tests.Domain.Import.Warmind;
using ProbHammer.Web.Pages;
using static ProbHammer.Tests.Web.ImportTestHelper;

namespace ProbHammer.Tests.Web;

/// <summary>POST /api/live-play/casualties end to end, after importing the December Templars list, whose
/// first unit is Crusader Squad (8 Neophytes) led by Chaplain Grimaldus.</summary>
public class LivePlayCasualtyEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public LivePlayCasualtyEndpointTests(WebApplicationFactory<Program> factory) => _factory = factory;

    private async Task<HttpClient> ClientWithImportedArmyAsync()
    {
        var client = _factory.CreateClient();
        var response = await ImportAsync(client, WarmindTestData.DecemberTemplarsCode);
        response.EnsureSuccessStatusCode();
        return client;
    }

    [Fact]
    public async Task PostingAnAdjustment_ReturnsAFragmentReflectingTheNewRemainingCount()
    {
        var client = await ClientWithImportedArmyAsync();
        var request = new LivePlaySyncRequest(
            CasualtyAdjustments:
            [new CasualtyAdjustment(new CasualtyCoordinate(0, "Crusader Squad", "Neophytes", -1), RemainingCount: 2)],
            StatusAdjustments: []);

        var response = await client.PostAsJsonAsync("/api/live-play/casualties", request,
            TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<LivePlaySyncResponse>(TestContext.Current
            .CancellationToken);
        body!.Fragments.Should().ContainKey(0);
        body.Fragments[0].Should().Contain("Neophytes").And.Contain("(2/8)");
        body.ForcedSections.Should().BeEmpty(); // no PhaseTurnAdjustment in this request
    }

    [Fact]
    public async Task PostingAnEmptyBatch_ReturnsAnEmptyResponse()
    {
        var client = await ClientWithImportedArmyAsync();
        var request = new LivePlaySyncRequest(CasualtyAdjustments: [], StatusAdjustments: []);

        var response = await client.PostAsJsonAsync("/api/live-play/casualties", request,
            TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<LivePlaySyncResponse>(TestContext.Current
            .CancellationToken);
        body!.Fragments.Should().BeEmpty();
        body.ForcedSections.Should().BeEmpty();
    }

    [Fact]
    public async Task PostingAnUnresolvableAdjustment_DoesNotFail_AndStillReturnsThatUnitsFragment()
    {
        var client = await ClientWithImportedArmyAsync();
        var request = new LivePlaySyncRequest(
            CasualtyAdjustments:
            [
                new CasualtyAdjustment(new CasualtyCoordinate(0, "No Such Component", "No Such Statline", -1),
                    RemainingCount: 0)
            ],
            StatusAdjustments: []);

        var response = await client.PostAsJsonAsync("/api/live-play/casualties", request,
            TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<LivePlaySyncResponse>(TestContext.Current
            .CancellationToken);
        body!.Fragments.Should().ContainKey(0); // still rendered, just identical to pristine
    }

    [Fact]
    public async Task PostingAnAdjustment_WithNoActiveSessionImport_ReturnsAnEmptyResponse()
    {
        var client = _factory.CreateClient();
        var request = new LivePlaySyncRequest(
            CasualtyAdjustments:
            [new CasualtyAdjustment(new CasualtyCoordinate(0, "Crusader Squad", "Neophytes", -1), RemainingCount: 2)],
            StatusAdjustments: []);

        var response = await client.PostAsJsonAsync("/api/live-play/casualties", request,
            TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<LivePlaySyncResponse>(TestContext.Current
            .CancellationToken);
        body!.Fragments.Should().BeEmpty();
    }

    [Fact]
    public async Task PostingAStatusAdjustment_ReturnsAFragmentReflectingBattleShockedStatus()
    {
        var client = await ClientWithImportedArmyAsync();
        var request = new LivePlaySyncRequest(
            CasualtyAdjustments: [],
            StatusAdjustments: [new UnitStatusAdjustment(0, IsHalfStrength: false, IsBattleShocked: true)]);

        var response = await client.PostAsJsonAsync("/api/live-play/casualties", request,
            TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<LivePlaySyncResponse>(TestContext.Current
            .CancellationToken);
        body!.Fragments.Should().ContainKey(0);
        body.Fragments[0].Should().Contain("status-glyph-battleshock is-active");
    }

    [Fact]
    public async Task PostingBothBatchesTogether_AppliesBothInOneRebuild()
    {
        var client = await ClientWithImportedArmyAsync();
        var request = new LivePlaySyncRequest(
            CasualtyAdjustments:
            [new CasualtyAdjustment(new CasualtyCoordinate(0, "Crusader Squad", "Neophytes", -1), RemainingCount: 2)],
            StatusAdjustments: [new UnitStatusAdjustment(0, IsHalfStrength: false, IsBattleShocked: true)]);

        var response = await client.PostAsJsonAsync("/api/live-play/casualties", request,
            TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<LivePlaySyncResponse>(TestContext.Current
            .CancellationToken);
        body!.Fragments[0].Should().Contain("(2/8)").And.Contain("status-glyph-battleshock is-active");
    }

    [Fact]
    public async Task PostingAPhaseTurnAdjustment_PersistsSelection_AndReturnsEveryUnitsFragmentPlusForcedSections()
    {
        var client = await ClientWithImportedArmyAsync();
        var request = new LivePlaySyncRequest(
            CasualtyAdjustments: [],
            StatusAdjustments: [],
            PhaseTurnAdjustment: new PhaseTurnAdjustment(GameTurn.Theirs, GamePhase.Fight));

        var response = await client.PostAsJsonAsync("/api/live-play/casualties", request,
            TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<LivePlaySyncResponse>(TestContext.Current
            .CancellationToken);
        body!.Fragments.Should().NotBeEmpty(); // every unit in the roster, not just an adjusted one
        body.ForcedSections.Should().BeEquivalentTo(["statline", "ranged", "melee", "keywords"]);

        // The selection persists across a subsequent request with no adjustment of its own -
        // reflected in the just-rendered fragment's own baked-in disclosure state (Their Turn/Fight
        // expands Statline and Melee).
        var reloadResponse = await client.GetAsync("/LivePlay", TestContext.Current.CancellationToken);
        reloadResponse.EnsureSuccessStatusCode();
        var html = await reloadResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Regex.IsMatch(html, "class=\"phase-turn-cell is-active\"\\s+data-turn=\"theirs\"\\s+data-phase=\"fight\"")
            .Should().BeTrue();
    }

    private async Task<LivePlaySyncResponse> SyncAsync(HttpClient client, LivePlaySyncRequest request)
    {
        var response = await client.PostAsJsonAsync("/api/live-play/casualties", request,
            TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<LivePlaySyncResponse>(TestContext.Current.CancellationToken))!;
    }

    private static string BlackTemplarsAbility(string datasheetId, string name) =>
        CheckedInSnapshot.Catalogue.FindFaction("black-templars")!.Units.Single(u => u.Id == datasheetId)
            .Abilities.Single(a => a.Name == name).Description;

    private static int CountOf(string html, string text) => Regex.Matches(html, Regex.Escape(text)).Count;

    [Fact]
    public async Task PostingAnActivationOnly_RerendersThatUnitWithTheEffectApplied()
    {
        var zeal = BlackTemplarsAbility("crusader-squad", "Righteous Zeal");
        var classifications = ClassificationFixtures.Catalogue(
        [
            ClassificationFixtures.Entry(zeal, new SelfRuleTarget(),
                [new ScalarCharacteristicEffect("Oc", EffectVerb.Improve, 1)], conditional: true)
        ]);
        var client = _factory.WithClassifications(classifications).CreateClient();
        (await ImportAsync(client, WarmindTestData.DecemberTemplarsCode)).EnsureSuccessStatusCode();
        var baseline =
            await SyncAsync(client, new LivePlaySyncRequest([], [new UnitStatusAdjustment(0, false, false)]));

        var body = await SyncAsync(client, new LivePlaySyncRequest([], [],
            ActivationAdjustments: [new ActivationAdjustment(0, "Righteous Zeal", ["Test condition"], null)]));

        body.Fragments.Keys.Should().Equal(0);
        body.Fragments[0].Should().Contain("Crusader Squad");
        CountOf(body.Fragments[0], "provenance-cond").Should()
            .BeLessThan(CountOf(baseline.Fragments[0], "provenance-cond"));
    }

    [Fact]
    public async Task APhaseChangeCarryingRecordedState_RerendersEveryBlockWithThatState()
    {
        var client = await ClientWithImportedArmyAsync();

        var body = await SyncAsync(client, new LivePlaySyncRequest(
            [new CasualtyAdjustment(new CasualtyCoordinate(0, "Crusader Squad", "Neophytes", -1), RemainingCount: 2)],
            [new UnitStatusAdjustment(0, IsHalfStrength: false, IsBattleShocked: true)],
            new PhaseTurnAdjustment(GameTurn.Mine, GamePhase.Shooting)));

        body.Fragments.Count.Should().BeGreaterThan(1);
        body.Fragments[0].Should().Contain("(2/8)").And.Contain("status-glyph-battleshock is-active");
    }

    [Fact]
    public async Task PostingAnActivationForAnOutOfRangeUnit_IsIgnored()
    {
        var client = await ClientWithImportedArmyAsync();

        var body = await SyncAsync(client, new LivePlaySyncRequest([], [],
            ActivationAdjustments: [new ActivationAdjustment(99, "Righteous Zeal", [""], null)]));

        body.Fragments.Should().BeEmpty();
    }
}