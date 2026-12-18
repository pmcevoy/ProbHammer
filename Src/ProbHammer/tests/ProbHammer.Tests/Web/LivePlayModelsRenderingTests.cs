using System.Text.RegularExpressions;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using ProbHammer.Core.Domain.Catalogue;
using ProbHammer.Core.Domain.Catalogue.Rules;
using ProbHammer.Core.Domain.Roster;
using ProbHammer.Web.Pages;
using ProbHammer.Web.Services;

namespace ProbHammer.Tests.Web;

/// <summary>The Models section's rows, stat boxes, loadout lines and casualty steppers, rendered through
/// the real `_UnitBlock.cshtml`.</summary>
public class LivePlayModelsRenderingTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly Statline Sv3 = new(6, 4, 3, 2, 6, 2);
    private static readonly Statline Sv4 = new(6, 4, 4, 2, 6, 2);

    private static AggregateStatlineEntry Entry(string component, string name, Statline statline,
        int remaining = 1, int initial = 1, IReadOnlyList<ModelLineLoadout>? loadouts = null) =>
        new(component, name, statline, remaining, initial, loadouts ?? []);

    private async Task<string> RenderAsync(params AggregateStatlineEntry[] entries)
    {
        using var scope = factory.Services.CreateScope();
        var httpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        var renderer = scope.ServiceProvider.GetRequiredService<IRazorPartialRenderer>();
        var view = new AttachedUnitAggregateView("Test Unit",
            entries.Select(e => e.ComponentName).Distinct().Count() > 1,
            entries, [], [], new HashSet<string>());
        return await renderer.RenderAsync(httpContext, "/Pages/Shared/_UnitBlock.cshtml",
            new UnitBlockRenderModel(0, LivePlayModel.BuildUnitBlock(view), RuleGlossary.BuildFrom([])));
    }

    private static int IndexOf(string html, string text)
    {
        var index = html.IndexOf(text, StringComparison.Ordinal);
        index.Should().BeGreaterThan(-1, $"\"{text}\" should render");
        return index;
    }

    [Fact]
    public async Task ARunOfSeveralEntries_ShowsItsNames_ThenOneSharedStatsRow()
    {
        var html = await RenderAsync(Entry("Squad", "Sword Brother", Sv3), Entry("Squad", "Initiate", Sv3, 5, 5));

        Regex.Matches(html, "class=\"models-run ").Count.Should().Be(1);
        Regex.Matches(html, "class=\"model-row model-stats-row\"").Count.Should().Be(1);
        IndexOf(html, ">Sword Brother<").Should().BeLessThan(IndexOf(html, ">Initiate<"));
        IndexOf(html, ">Initiate<").Should().BeLessThan(IndexOf(html, "model-stats-row"));
        html.Should().Contain(">1/1</button>").And.Contain(">5/5</button>");
    }

    [Fact]
    public async Task ARunOfOneEntry_ShowsItsStatsInItsOwnRow_UnderItsName()
    {
        var html = await RenderAsync(Entry("Squad", "Initiate", Sv3, 5, 5), Entry("Squad", "Neophyte", Sv4, 4, 4));

        Regex.Matches(html, "class=\"models-run ").Count.Should().Be(2);
        html.Should().NotContain("model-stats-row");
        var neophyteRow = html[IndexOf(html, ">Neophyte<")..];
        neophyteRow[
                ..neophyteRow.IndexOf("</div>", neophyteRow.IndexOf("4/4", StringComparison.Ordinal),
                    StringComparison.Ordinal)]
            .Should().Contain("<span class=\"stat-label\">Sv</span><span class=\"stat-value\">4+</span>");
    }

    [Fact]
    public async Task EveryStat_IsABoxWithItsLabelOverItsValue_AndTheSectionHasNoHeadingRow()
    {
        var html = await RenderAsync(Entry("Squad", "Initiate", Sv3));

        foreach (var (label, value) in new[]
                     { ("M", "6\""), ("T", "4"), ("Sv", "3+"), ("W", "2"), ("Ld", "6+"), ("OC", "2"), ("InSv", "–") })
            html.Should()
                .Contain($"<span class=\"stat-label\">{label}</span><span class=\"stat-value\">{value}</span>");
        html.Should().NotContain("model-head");
    }

    [Fact]
    public async Task AComponentBoundary_BreaksTheRun_AndEachComponentGetsABand()
    {
        var html = await RenderAsync(Entry("Chaplain", "Chaplain", Sv3), Entry("Crusader Squad", "Initiate", Sv3));

        Regex.Matches(html, "class=\"models-run ").Count.Should().Be(2);
        IndexOf(html, "<div class=\"models-band\">Chaplain</div>")
            .Should().BeLessThan(IndexOf(html, "<div class=\"models-band\">Crusader Squad</div>"));
    }

    [Fact]
    public async Task ACountButton_OpensAHiddenStepper_CarryingTheCasualtyCoordinate()
    {
        var html = await RenderAsync(Entry("Squad", "Neophyte", Sv4, 3, 4));

        html.Should()
            .Contain(
                "<button type=\"button\" class=\"count-btn\" data-stepper=\"0::Squad::Neophyte\" aria-expanded=\"false\" aria-label=\"Mark casualties\">3/4</button>")
            .And.Contain("<div class=\"casualty-stepper\" data-stepper-for=\"0::Squad::Neophyte\" hidden>")
            .And.Contain("<span class=\"stepper-count\">3 of 4 alive</span>")
            .And.Contain(
                "class=\"casualty-btn casualty-dec\" data-casualty-key=\"0::Squad::Neophyte\" data-remaining=\"3\" data-initial=\"4\"")
            .And.Contain(
                "class=\"casualty-btn casualty-inc\" data-casualty-key=\"0::Squad::Neophyte\" data-remaining=\"3\" data-initial=\"4\"")
            .And.Contain("<button type=\"button\" class=\"stepper-done\">Done</button>");
    }

    [Fact]
    public async Task AStepperAtItsBounds_DisablesTheControlThatWouldLeaveThem()
    {
        var full = await RenderAsync(Entry("Squad", "Neophyte", Sv4, 4, 4));
        var empty = await RenderAsync(Entry("Squad", "Neophyte", Sv4, 0, 4));

        full.Should().MatchRegex("class=\"casualty-btn casualty-inc\"[^>]*disabled")
            .And.NotMatchRegex("class=\"casualty-btn casualty-dec\"[^>]*disabled");
        empty.Should().MatchRegex("class=\"casualty-btn casualty-dec\"[^>]*disabled")
            .And.NotMatchRegex("class=\"casualty-btn casualty-inc\"[^>]*disabled");
    }

    [Fact]
    public async Task AMultiLoadoutEntry_ListsEachLoadoutAsASelectableLine_WithItsOwnCountAndStepper()
    {
        var loadouts = new[]
        {
            new ModelLineLoadout("", ["Power fist"], 1, 2, [], "Initiate"),
            new ModelLineLoadout("", ["Astartes chainsword"], 3, 3, [], "Initiate")
        };
        var html = await RenderAsync(Entry("Squad", "Initiate", Sv3, 4, 5, loadouts));

        html.Should().MatchRegex("class=\"model-row statline-header statline-toggle-group\\s*\"")
            .And.MatchRegex("<span\\s+class=\"statline-count\">4/5</span>")
            .And.Contain("data-select-key=\"Squad::Initiate::0\"")
            .And.Contain("data-select-key=\"Squad::Initiate::1\"")
            .And.Contain(">Power fist</span>")
            .And.Contain(">Astartes chainsword</span>")
            .And.Contain(
                "data-stepper=\"0::Squad::Initiate::0\" aria-expanded=\"false\" aria-label=\"Mark casualties\">1/2</button>")
            .And.Contain("data-stepper-for=\"0::Squad::Initiate::1\" hidden>");
    }

    [Fact]
    public async Task ASingleLoadoutEntry_IsItselfTheToggle_WithNoLoadoutLines()
    {
        var html = await RenderAsync(Entry("Squad", "Neophyte", Sv4, 4, 4));

        html.Should()
            .MatchRegex("class=\"model-row statline-header statline-toggle\\s*\"\\s+data-select-key=\"Squad::Neophyte\"")
            .And.NotContain("loadout-toggle");
    }

    [Fact]
    public async Task AFullyDeadRun_RendersCollapsed_AndMarkedDead()
    {
        var html = await RenderAsync(Entry("Squad", "Neophyte", Sv4, 0, 4), Entry("Squad", "Initiate", Sv3, 5, 5));

        html.Should().Contain("<div class=\"models-run run-collapsed\" data-run-index=\"0\"")
            .And.MatchRegex("data-run-index=\"0\"\\s+data-dead=\"true\"")
            .And.MatchRegex("<div class=\"models-run \" data-run-index=\"1\"\\s+data-dead=\"false\"");
    }
}