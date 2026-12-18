using System.Text.RegularExpressions;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using ProbHammer.Tests.Domain.Import.Warmind;
using static ProbHammer.Tests.Web.ImportTestHelper;

namespace ProbHammer.Tests.Web;

/// <summary>/LivePlay's page shell after importing the December Templars list (eight units): the unit
/// bar, the phase tracker, the Army Sheet and the rule sheet.</summary>
public class LivePlayPageLayoutTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private async Task<string> LivePlayHtml()
    {
        var response = await ImportAsync(factory.CreateClient(), WarmindTestData.DecemberTemplarsCode);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    private static string Between(string html, string start, string end)
    {
        var from = html.IndexOf(start, StringComparison.Ordinal);
        from.Should().BeGreaterThan(-1);
        return html[from..html.IndexOf(end, from, StringComparison.Ordinal)];
    }

    private static List<string> UnitBlockNames(string html) =>
        Regex.Matches(html, "<section class=\"unit-block\" data-unit-index=\"(\\d+)\" data-unit-name=\"([^\"]+)\"")
            .Select(m => m.Groups[2].Value).ToList();

    [Fact]
    public async Task TheUnitBar_NamesTheFirstUnit_AsOneOfEight_WithPreviousInert()
    {
        var html = await LivePlayHtml();
        var bar = Between(html, "<header class=\"unit-bar\">", "</header>");

        bar.Should().Contain($"<span class=\"unit-bar-name\">{UnitBlockNames(html)[0]}</span>")
            .And.Contain("<span class=\"unit-bar-position\">1 of 8</span>")
            .And.MatchRegex("class=\"unit-bar-step unit-bar-prev\"[^>]*disabled")
            .And.NotMatchRegex("class=\"unit-bar-step unit-bar-next\"[^>]*disabled");
    }

    [Fact]
    public async Task EveryUnitIsRenderedAsAPage_InOrder_WithNoUnitLevelCollapse()
    {
        var html = await LivePlayHtml();

        UnitBlockNames(html).Should().HaveCount(8);
        Regex.Matches(html, "data-unit-index=\"(\\d+)\" data-unit-name").Select(m => m.Groups[1].Value)
            .Should().Equal("0", "1", "2", "3", "4", "5", "6", "7");
        html.Should().NotContain("<details class=\"unit-block").And.NotContain("class=\"unit-name\"");
    }

    [Fact]
    public async Task ThePhaseTracker_SitsInTheUnitBar_AsATurnToggleAndFivePhases_DefaultingToMyCommand()
    {
        var html = await LivePlayHtml();
        var bar = Between(html, "<header class=\"unit-bar\">", "</header>");

        bar.Should().Contain("<button type=\"button\" class=\"phase-turn-toggle\" data-turn=\"mine\"")
            .And.Contain("class=\"phase-turn-cell is-active\" data-phase=\"command\"")
            .And.NotContain("phase-turn-row-label");
        Regex.Matches(bar, "class=\"phase-turn-cell").Count.Should().Be(5);
    }

    [Fact]
    public async Task TheArmySheet_OpensWithTheImportLink_ThenTheHeader_ThenKeywords_ThenEveryUnitRow()
    {
        var html = await LivePlayHtml();
        var sheet = Between(html, "<dialog class=\"army-sheet\"", "</dialog>");

        var link = sheet.IndexOf("<a href=\"/Import\">Import a new list</a>", StringComparison.Ordinal);
        var header = sheet.IndexOf("<div class=\"army-header\">", StringComparison.Ordinal);
        var keywords = sheet.IndexOf("data-section=\"army-keywords\"", StringComparison.Ordinal);
        var units = sheet.IndexOf("<ol class=\"army-unit-list\">", StringComparison.Ordinal);
        link.Should().BeGreaterThan(-1);
        header.Should().BeGreaterThan(link);
        keywords.Should().BeGreaterThan(header);
        units.Should().BeGreaterThan(keywords);
        sheet.Should().Contain("class=\"army-sheet-close\"").And.NotContain("<details class=\"army-header");
    }

    [Fact]
    public async Task ArmySheetUnitRows_FollowPagingOrder_WithCountsAndHiddenKeywords()
    {
        var html = await LivePlayHtml();
        var sheet = Between(html, "<dialog class=\"army-sheet\"", "</dialog>");

        var rows = Regex.Matches(sheet,
                "class=\"army-unit-row\" data-unit-index=\"(\\d+)\">\\s*<span class=\"army-unit-name\">([^<]+)</span>\\s*<span class=\"army-unit-count\">(\\d+)/(\\d+)</span>")
            .ToList();
        rows.Select(m => m.Groups[2].Value).Should().Equal(UnitBlockNames(html));
        rows[0].Groups[3].Value.Should().Be(rows[0].Groups[4].Value);
        Regex.Matches(sheet, "<span class=\"weapon-tags army-unit-keywords\" hidden>").Count.Should().Be(8);
    }

    [Fact]
    public async Task EveryRuleTrigger_TargetsTheOneRuleSheet_NotANativePopover()
    {
        var html = await LivePlayHtml();

        html.Should().Contain("<dialog class=\"rule-sheet\"")
            .And.Contain("class=\"rule-sheet-back\" aria-label=\"Back\" hidden")
            .And.Contain("data-sheet-target=")
            .And.NotContain("popovertarget")
            .And.NotContain("popover=\"auto\"");
        foreach (Match trigger in Regex.Matches(html, "data-sheet-target=\"([^\"]+)\""))
            html.Should().Contain($"<div id=\"{trigger.Groups[1].Value}\" class=\"rule-popover");
    }
}