using FluentAssertions;
using ProbHammer.Core.Domain.Catalogue.Rules;
using ProbHammer.Core.Domain.Catalogue.Warmind;

namespace ProbHammer.Tests.Domain.Catalogue.Warmind;

public class WarmindRuleGlossaryBuilderTests
{
    private static readonly WarmindFaction BlackTemplars = CheckedInSnapshot.Catalogue.FindFaction("black-templars")!;

    private static readonly RuleGlossary Glossary = WarmindRuleGlossaryBuilder.Build(BlackTemplars,
        ["Marshal's Household"], CheckedInSnapshot.Catalogue.WeaponKeywords);

    [Fact]
    public void AParameterizedKeyword_ResolvesFromItsReferencedForm()
    {
        var definition = Glossary.TryResolve("SUSTAINED HITS 1");

        definition!.Name.Should().Be("Sustained Hits");
        definition.Text.Should().Be("On a critical hit, the attack scores {X} more hits.");
    }

    [Fact]
    public void Anti_ResolvesFromItsReferencedForm()
    {
        Glossary.TryResolve("ANTI-VEHICLE 3+")!.Name.Should().Be("Anti");
    }

    [Fact]
    public void ACoreAbilityReferencedInBrackets_Resolves()
    {
        Glossary.TryResolve("DEEP STRIKE")!.Text.Should().StartWith("You may hold this unit in Reserves");
    }

    [Fact]
    public void ASelectedDetachmentsRule_ResolvesByName()
    {
        var expected = BlackTemplars.Detachments.Single(d => d.Name == "Marshal's Household").Rules.Single();

        Glossary.TryResolve("Faith-Fuelled Resolve")!.Text.Should().Be(expected.Description);
    }

    [Fact]
    public void AnUnselectedDetachmentsRule_IsNotIncluded()
    {
        Glossary.TryResolve("Assault Mastery").Should().BeNull();
    }

    [Fact]
    public void AnArmyRule_WinsOverADatasheetAbilityOfTheSameName()
    {
        var armyRule = BlackTemplars.ArmyRules.Single(r => r.Name == "Combat Doctrines");

        Glossary.TryResolve("Combat Doctrines")!.Text.Should().Be(armyRule.Description);
    }

    [Theory]
    [InlineData("Anti-{KW} {Y}", "Anti")]
    [InlineData("Sustained Hits {X}", "Sustained Hits")]
    [InlineData("Twin-linked", "Twin-linked")]
    public void AKeywordTitle_LosesItsPlaceholders(string title, string expected)
    {
        WarmindRuleGlossaryBuilder.KeywordName(title).Should().Be(expected);
    }
}
