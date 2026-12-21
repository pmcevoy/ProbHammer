using FluentAssertions;

namespace ProbHammer.Tools.WarmindSnapshot.Tests;

public class StatlineResolverTests
{
    private static readonly string[] CrusaderLabels = ["Neophytes", "Initiate", "Sword Brother"];

    [Theory]
    [InlineData("Initiates", "Initiate")]
    [InlineData("Initiate with Special Weapon", "Initiate")]
    [InlineData("Sword Brother", "Sword Brother")]
    [InlineData("Neophytes", "Neophytes")]
    public void CrusaderSquadModelTypes_Resolve(string modelType, string expected) =>
        StatlineResolver.NoOverrides.Resolve("black-templars", "crusader-squad", modelType, CrusaderLabels)
            .Should().Be(expected);

    [Theory]
    [InlineData("Chaplain Grimaldus", "Grimaldus")]
    [InlineData("Cenobyte Servitors*", "Cenobyte Servitor")]
    public void FootnoteMarkersAndContainment_Resolve(string modelType, string expected) =>
        StatlineResolver.NoOverrides.Resolve("black-templars", "chaplain-grimaldus", modelType,
            ["Grimaldus", "Cenobyte Servitor"]).Should().Be(expected);

    [Theory]
    [InlineData("Scout Sergeant")]
    [InlineData("Scouts")]
    [InlineData("Scout with Heavy Weapon")]
    [InlineData("Scout with Sniper Rifle")]
    public void ASingleStatline_ServesEveryModelType(string modelType) =>
        StatlineResolver.NoOverrides.Resolve("space-marines", "scout-squad", modelType, ["Scout Squad"])
            .Should().Be("Scout Squad");

    [Fact]
    public void ApostropheStyle_IsIgnored() =>
        StatlineResolver.NoOverrides.Resolve("f", "d", "Lesk’s Veterans", ["Minka Lesk", "Lesk's Veterans"])
            .Should().Be("Lesk's Veterans");

    [Fact]
    public void AnUnmatchedModelType_ResolvesToNothing() =>
        StatlineResolver.NoOverrides.Resolve("astra-militarum", "gaunt-s-ghosts", "Colm Corbec",
            ["Ibram Gaunt", "Tanith Ghost"]).Should().BeNull();

    [Fact]
    public void WarmindsOwnStatMatch_ResolvesAModelTypeTheLadderCannot() =>
        StatlineResolver.NoOverrides.Resolve("astra-militarum", "gaunt-s-ghosts", "Colm Corbec",
            ["Ibram Gaunt", "Tanith Ghost"], statMatch: "Tanith Ghost").Should().Be("Tanith Ghost");

    [Fact]
    public void AnOverride_WinsOverTheLadder()
    {
        var resolver = new StatlineResolver(new Dictionary<string, string>
        {
            [StatlineResolver.OverrideKey("astra-militarum", "gaunt-s-ghosts", "Colm Corbec")] = "Tanith Ghost",
        });

        resolver.Resolve("astra-militarum", "gaunt-s-ghosts", "Colm Corbec", ["Ibram Gaunt", "Tanith Ghost"])
            .Should().Be("Tanith Ghost");
    }

    [Fact]
    public void AnUnmatchedModelType_FailsTheRefreshNamingIt_AndLeavesTheSnapshotUnchanged()
    {
        var directory = BundleFixture.TempDirectory();
        var now = new DateTimeOffset(2026, 12, 8, 0, 0, 0, TimeSpan.Zero);
        SnapshotRefresh.Run(BundleFixture.Chunk("index-a.js", BundleFixture.Source), directory, BundleFixture.RawDirectory(directory),
            StatlineResolver.NoOverrides, now);
        var before = BundleFixture.ReadAllFiles(directory);
        var source = BundleFixture.Source.Replace("{name:\"Neophytes\",min:4", "{name:\"Novices\",min:4");

        var act = () => SnapshotRefresh.Run(BundleFixture.Chunk("index-b.js", source), directory, BundleFixture.RawDirectory(directory),
            StatlineResolver.NoOverrides, now);

        act.Should().Throw<SnapshotRefreshException>().WithMessage("*black-templars / crusader-squad / Novices*");
        var after = BundleFixture.ReadAllFiles(directory);
        foreach (var (path, bytes) in before)
            after[path].Should().Equal(bytes);
    }
}