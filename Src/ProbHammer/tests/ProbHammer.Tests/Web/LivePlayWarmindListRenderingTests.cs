using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using ProbHammer.Core.Domain.Catalogue;
using ProbHammer.Tests.Domain.Fixtures;
using ProbHammer.Tests.Domain.Import.Warmind;
using static ProbHammer.Tests.Web.ImportTestHelper;

namespace ProbHammer.Tests.Web;

public class LivePlayWarmindListRenderingTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private const string ShieldDomeText = "This unit has 5+ InSv.";

    private static readonly AbilityClassificationCatalogue ShieldDome = ClassificationFixtures.Catalogue(
    [
        ClassificationFixtures.Entry(ShieldDomeText, new SelfRuleTarget(),
            [new InvulnerableSaveCharacteristicEffect(new InvulnerableSave(5, 5))])
    ]);

    private static string ImpulsorList(bool withShieldDome) =>
        new WarmindListBuilder("black-templars")
            .Unit("impulsor", u =>
            {
                if (withShieldDome)
                    u.Option("Impulsor", "shield dome");
            })
            .Encode();

    private async Task<string> LivePlayHtml(WebApplicationFactory<Program> app, string code)
    {
        var client = app.CreateClient();
        var response = await ImportAsync(client, code);
        response.RequestMessage!.RequestUri!.AbsolutePath.Should().Be("/LivePlay");
        return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task AChosenShieldDome_WithASeededClassification_GivesTheImpulsorA5PlusInSv()
    {
        var html = await LivePlayHtml(factory.WithClassifications(ShieldDome), ImpulsorList(withShieldDome: true));

        html.Should().MatchRegex("class=\"stat-cell insv-cell provenance-tile\" data-sheet-target=\"[^\"]+\"><span class=\"stat-label\">InSv</span><span class=\"stat-value\">5\\+</span>")
            .And.Contain(">Shield Dome<");
    }

    [Fact]
    public async Task AnUnchosenShieldDome_GivesNoInSv_ShownAsADash()
    {
        var html = await LivePlayHtml(factory.WithClassifications(ShieldDome), ImpulsorList(withShieldDome: false));

        html.Should().Contain("<span class=\"stat-cell insv-cell\"><span class=\"stat-label\">InSv</span><span class=\"stat-value\">–</span></span>")
            .And.NotContain(">Shield Dome<");
    }
}
