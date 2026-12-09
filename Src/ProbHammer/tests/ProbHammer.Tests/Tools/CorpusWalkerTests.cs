using FluentAssertions;
using System.Runtime.CompilerServices;
using ProbHammer.Tools.AbilityPipeline.Extractor;

namespace ProbHammer.Tests.Tools;

public class CorpusWalkerTests
{
    private static readonly string Snapshot = SnapshotPath();
    private static readonly CorpusVocabulary Vocabulary = new();

    private static readonly IReadOnlyList<RawOccurrence> BlackTemplars = CorpusWalker
        .Walk(Snapshot, TextWriter.Null, Vocabulary, ["black-templars"])
        .ToList();

    [Fact]
    public void FuriousAssault_IsAnEnhancement()
    {
        BlackTemplars.Should().Contain(o => o.Name == "Furious Assault" && o.SourceKind == SourceKinds.Enhancement);
    }

    [Fact]
    public void InheritorsOfSigismund_GrantedFightsFirst_IsExtracted()
    {
        BlackTemplars.Should().Contain(o => o.Name == "Fights First" && o.SourceKind == SourceKinds.Enhancement
                                            && o.Location.Contains("Inheritors of Sigismund"));
    }

    [Fact]
    public void ArmyAndDetachmentRules_CarryTheirKinds()
    {
        BlackTemplars.Should().Contain(o => o.Name == "Combat Doctrines" && o.SourceKind == SourceKinds.ArmyRule);
        BlackTemplars.Should().Contain(o => o.Name == "Templar Vows" && o.SourceKind == SourceKinds.DetachmentRule);
    }

    [Fact]
    public void AWargearGrantedAbility_IsAnOptionalGrant()
    {
        BlackTemplars.Should().Contain(o => o.Location.StartsWith("black-templars :: 'Impulsor'")
                                            && o.SourceKind == SourceKinds.OptionalGrant);
    }

    [Fact]
    public void WeaponKeywords_AreRawSharedRules_NamedWithoutPlaceholders()
    {
        BlackTemplars.Should().Contain(o => o.Name == "Sustained Hits" && o.SourceKind == SourceKinds.RawSharedRule);
    }

    [Fact]
    public void LegendsDatasheets_AreSkipped()
    {
        var orks = CorpusWalker.Walk(Snapshot, TextWriter.Null,
            new CorpusVocabulary(), ["orks"]).ToList();

        orks.Should().NotContain(o => o.Location.StartsWith("orks :: 'Big Gunz'"));
    }

    [Fact]
    public void Vocabulary_CountsUnitKeywordsAndWeapons()
    {
        Vocabulary.UnitKeywords.Should().ContainKey("Impulsor");
        Vocabulary.WeaponNames.Should().ContainKey("Storm Bolters");
    }

    private static string SnapshotPath([CallerFilePath] string here = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "..", "src", "ProbHammer.Web", "Warmind"));
}
