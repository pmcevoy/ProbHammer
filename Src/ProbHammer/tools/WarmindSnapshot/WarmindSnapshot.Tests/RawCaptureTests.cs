using System.Text.Json.Nodes;
using FluentAssertions;

namespace ProbHammer.Tools.WarmindSnapshot.Tests;

public class RawCaptureTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void TheRawCatalogue_KeepsAFieldTheSnapshotDrops()
    {
        var (directory, _) = Refresh(Chunks(BundleFixture.SideTables));

        var raw = JsonNode.Parse(File.ReadAllText(RawPath(directory, "catalogue/black-templars.json")))!;
        raw["units"]![0]!["abilities"]![0]!["simFx"]![0]!["addKeywords"]![0]!.GetValue<string>()
            .Should().Be("Lethal Hits");
        File.ReadAllText(Path.Combine(directory, "factions", "black-templars.json")).Should().NotContain("simFx");
    }

    [Fact]
    public void ARefresh_WritesTheCatalogueAndEveryNamedTableToItsFile()
    {
        var (directory, report) = Refresh(Chunks(BundleFixture.SideTables));

        RawFiles(directory).Keys.Should().BeEquivalentTo(
            "catalogue/black-templars.json", "catalogue/space-marines.json",
            "rule-timing/black-templars.json", "rule-timing/space-marines.json",
            "army-rule-effects.json", "detachment-rule-effects/black-templars.json",
            "cp-gains/units.json", "cp-gains/enhancements.json", "points-changes.json",
            "config/faction-keywords.json", "config/parent-faction-keywords.json", "config/faction-aliases.json",
            "config/faction-codes.json", "config/parent-faction.json", "config/grand-alliance.json",
            "config/detachment-army-keywords.json", "config/detachment-allies.json", "config/allied-units.json",
            "config/allied-factions.json", "config/detachment-unit-copy-limits.json",
            "config/unit-name-groups.json");
        RawLines(report).Should().BeEmpty();
    }

    [Fact]
    public void ATableInAnotherChunk_IsWrittenToTheSameFile()
    {
        var (before, _) = Refresh(Chunks(BundleFixture.SideTables));

        var (after, _) = Refresh([
            new("index-a.js", BundleFixture.Source), new("side-tables.js", BundleFixture.WithoutSideTable("dr")),
            new("data-a.js", BundleFixture.SideTable("dr")),
        ]);

        RawFiles(after).Should().BeEquivalentTo(RawFiles(before));
    }

    [Fact]
    public void IdenticalDuplicateTables_CollapseToOne()
    {
        var duplicate = BundleFixture.SideTable("af").Replace("const af=", "const af2=");

        var (directory, report) = Refresh(Chunks(BundleFixture.SideTables + "\n" + duplicate));

        RawLines(report).Should().BeEmpty();
        RawFiles(directory).Should().ContainKey("config/allied-factions.json");
    }

    [Fact]
    public void DifferentTablesMatchingOneShape_AreReportedAndNotWritten()
    {
        var rival = BundleFixture.SideTable("af").Replace("const af=", "const af2=").Replace("[250]", "[500]");

        var (directory, report) = Refresh(Chunks(BundleFixture.SideTables + "\n" + rival));

        report.Should().Contain("raw table config/allied-factions.json: 2 different tables match its shape");
        RawFiles(directory).Should().NotContainKey("config/allied-factions.json")
            .And.ContainKey("config/allied-units.json");
    }

    [Fact]
    public void ARefresh_ClearsATableThePreviousRefreshCaptured()
    {
        var (directory, _) = Refresh(Chunks(BundleFixture.SideTables));

        Refresh(Chunks(BundleFixture.WithoutSideTable("rt")), directory);

        Directory.Exists(RawPath(directory, "rule-timing")).Should().BeFalse();
    }

    [Fact]
    public void AFailedRefresh_LeavesTheRawCaptureByteIdentical()
    {
        var (directory, _) = Refresh(Chunks(BundleFixture.SideTables));
        var before = RawFiles(directory);
        BundleChunk[] broken =
        [
            new("index-b.js", BundleFixture.Source.Replace("armyRules:", "armyRulez:")),
            new("side-tables.js", BundleFixture.WithoutSideTable("rt")),
        ];

        var act = () => Refresh(broken, directory);

        act.Should().Throw<SnapshotRefreshException>().WithMessage("*catalogue*");
        RawFiles(directory).Should().BeEquivalentTo(before);
    }

    [Fact]
    public void TwoRefreshesOnTheSameChunks_WriteByteIdenticalRawFiles()
    {
        var (directory, _) = Refresh(Chunks(BundleFixture.SideTables));
        var first = RawFiles(directory);

        Refresh(Chunks(BundleFixture.SideTables), directory);

        RawFiles(directory).Should().BeEquivalentTo(first);
    }

    [Fact]
    public void AMissingRuleTimingTable_IsReportedAndTheRestIsWritten()
    {
        var (directory, report) = Refresh(Chunks(BundleFixture.WithoutSideTable("rt")));

        RawLines(report).Should().Equal("raw table not found: rule-timing");
        File.Exists(Path.Combine(directory, "factions", "black-templars.json")).Should().BeTrue();
        RawFiles(directory).Keys.Should().Contain(["catalogue/black-templars.json", "army-rule-effects.json"])
            .And.NotContain(k => k.StartsWith("rule-timing/"));
    }

    [Fact]
    public void AnUnclaimedFactionKeyedTable_IsReportedWithItsShape()
    {
        const string extra = """
                             const nw={"black-templars":{foo:1,bar:[2]},"space-marines":{foo:2,bar:[]}};
                             const ne={"11e":{"space-marines":[{x:1,y:"z"}]}};
                             """;

        var (_, report) = Refresh(Chunks(BundleFixture.SideTables + "\n" + extra));

        report.Should()
            .Contain("unclaimed faction-keyed table: keys black-templars, space-marines; first entry: foo, bar")
            .And.Contain(
                "unclaimed faction-keyed table (under \"11e\"): keys space-marines; first entry: list of { x, y }");
    }

    [Fact]
    public void TheCrucibleTable_IsNeitherReportedNorCaptured()
    {
        var (directory, report) = Refresh(Chunks(BundleFixture.SideTables));

        report.Should().NotContain("unclaimed");
        RawFiles(directory).Values.Should()
            .NotContain(bytes => System.Text.Encoding.UTF8.GetString(bytes).Contains("archetypes"));
    }

    private static IEnumerable<string> RawLines(string report) =>
        report.Split('\n').Where(l => l.StartsWith("raw table") || l.StartsWith("unclaimed"));

    private static IReadOnlyList<BundleChunk> Chunks(string sideTables) =>
        [new("index-a.js", BundleFixture.Source), new("side-tables.js", sideTables)];

    private static (string Directory, string Report) Refresh(IReadOnlyList<BundleChunk> chunks,
        string? directory = null)
    {
        directory ??= BundleFixture.TempDirectory();
        var report = SnapshotRefresh.Run(chunks, directory, BundleFixture.RawDirectory(directory),
            StatlineResolver.NoOverrides, Now);
        return (directory, report);
    }

    private static string RawPath(string directory, string relative) =>
        Path.Combine([BundleFixture.RawDirectory(directory), .. relative.Split('/')]);

    private static Dictionary<string, byte[]> RawFiles(string directory) =>
        BundleFixture.ReadAllFiles(BundleFixture.RawDirectory(directory))
            .ToDictionary(kv => kv.Key.Replace('\\', '/'), kv => kv.Value);
}