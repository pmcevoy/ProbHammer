using System.Text.Json.Nodes;
using FluentAssertions;

namespace ProbHammer.Tools.WarmindSnapshot.Tests;

public class BundleTablesTests
{
    [Fact]
    public void Locate_FindsThe11eCatalogueAndTheGlossary()
    {
        var tables = BundleTables.Locate(BundleFixture.Source);

        tables.Factions.Select(f => f["id"]!.GetValue<string>()).Should().Equal("black-templars", "space-marines");
        tables.WeaponKeywords.Select(kv => kv.Key).Should().Equal("anti", "sustained hits", "fly");
    }

    [Fact]
    public void Locate_ConvertsTemplateLiteralsAndMinifiedBooleans()
    {
        var tables = BundleTables.Locate(BundleFixture.Source);

        tables.WeaponKeywords["sustained hits"]!["text"]!.GetValue<string>()
            .Should().Be("On a critical hit, the attack scores {X} more hits.");
        tables.Factions[0]["hasDatasheets"]!.GetValue<bool>().Should().BeTrue();
    }

    [Fact]
    public void StaticInitializers_SkipsInitializersThatAreNotPurelyLiteral()
    {
        var tables = StaticLiteralWalker.StaticInitializers(BundleFixture.Source);

        tables.Should().NotContain(t => t is JsonArray && t.ToJsonString().Contains("kt-team"));
    }

    [Fact]
    public void Locate_IgnoresMinifiedVariableNames()
    {
        var renamed = BundleFixture.Source.Replace("Wq", "Zz9").Replace("Kp", "Mm1");

        Render(renamed).Should().Be(Render(BundleFixture.Source));
    }

    [Fact]
    public void Locate_FailsWhenTwoTablesMatchTheCatalogueShape()
    {
        var source = BundleFixture.Source.Replace("const Wq=",
            "const Wq2=[{id:\"x\",edition:\"11e\",units:[],armyRules:[],detachments:[]}],Wq=");

        var act = () => BundleTables.Locate(source);

        act.Should().Throw<SnapshotRefreshException>().WithMessage("*2 tables*catalogue*");
    }

    [Fact]
    public void Locate_FindsTheCatalogueAndGlossaryInSeparateChunks()
    {
        var catalogueChunk = BundleFixture.Source.Replace("kind:\"keyword\"", "kind:\"other\"");
        const string glossaryChunk =
            "const g={fly:{title:\"Fly\",kind:\"keyword\",text:\"This unit can fly.\"}};export{g};";

        var tables = BundleTables.Locate(catalogueChunk, glossaryChunk);

        tables.Factions.Select(f => f["id"]!.GetValue<string>()).Should().Equal("black-templars", "space-marines");
        tables.WeaponKeywords.Select(kv => kv.Key).Should().Equal("fly");
    }

    [Fact]
    public void Locate_FailsWhenTwoChunksEachHoldACatalogue()
    {
        const string otherChunk =
            "const c=[{id:\"x\",edition:\"11e\",units:[],armyRules:[],detachments:[]}];export{c};";

        var act = () => BundleTables.Locate(BundleFixture.Source, otherChunk);

        act.Should().Throw<SnapshotRefreshException>().WithMessage("*2 tables*catalogue*");
    }

    [Fact]
    public void Locate_FailsWhenNoGlossaryIsFound()
    {
        var source = BundleFixture.Source.Replace("kind:\"keyword\"", "kind:\"other\"");

        var act = () => BundleTables.Locate(source);

        act.Should().Throw<SnapshotRefreshException>().WithMessage("*weapon-keyword glossary*");
    }

    private static string Render(string source) =>
        new JsonArray(SnapshotNormalizer.Normalize(BundleTables.Locate(source), StatlineResolver.NoOverrides)
            .Factions.Select(f => (JsonNode?)f).ToArray()).ToJsonString();
}