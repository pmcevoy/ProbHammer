using FluentAssertions;
using ProbHammer.Core.Domain.Catalogue;
using ProbHammer.Core.Domain.Import.Warmind;
using ProbHammer.Core.Domain.Roster;
using ProbHammer.Tests.Domain.Catalogue.Warmind;
using ProbHammer.Tests.Domain.Fixtures;
using ProbHammer.Tests.Domain.Import.Warmind;

namespace ProbHammer.Tests.Domain.Roster;

/// <summary>`roster-model`'s Detachment Rule Keyword Target Resolution, on the December Templars list built from Warmind.</summary>
public class DetachmentRuleInboundAbilityResolverTests
{
    private static ArmyRoster DecemberTemplars() =>
        WarmindRosterMapper.Map(WarmindShareCode.Decode(WarmindTestData.DecemberTemplarsCode),
            CheckedInSnapshot.Catalogue);

    private static DetachmentRule FaithFuelledResolve(ArmyRoster roster) =>
        roster.Detachments.Single(d => d.Name == "Marshal's Household").Rules.Single();

    private static AbilityClassificationCatalogue Classify(string text, RuleTarget target) =>
        ClassificationFixtures.Catalogue([ClassificationFixtures.Entry(text: text, target: target, effects: [])]);

    private static ICombatUnit Single(ArmyRoster roster, string name) => roster.Units.Single(u => u.Name == name);

    [Fact]
    public void AKeywordMatchedRule_AttachesToEveryUnitCarryingThatKeyword()
    {
        var roster = DecemberTemplars();
        var rule = FaithFuelledResolve(roster);

        DetachmentRuleInboundAbilityResolver.Apply(roster.Units, roster.Detachments,
            Classify(rule.Text, new KeywordRuleTarget(["SWORD BRETHREN SQUAD"])));

        Single(roster, "Sword Brethren Squad").InboundAbilities.Should().ContainSingle(a =>
            a.Name == "Faith-Fuelled Resolve" &&
            a.Text == rule.Text &&
            a.Scope == AbilityScope.Unit &&
            a.Origin == AbilityOrigin.DetachmentRule);
        Single(roster, "Sword Brethren Squad with High Marshal Helbrecht").InboundAbilities.Should().ContainSingle();
    }

    [Fact]
    public void AMultiKeywordTarget_RequiresEveryKeyword()
    {
        var roster = DecemberTemplars();
        var rule = FaithFuelledResolve(roster);

        DetachmentRuleInboundAbilityResolver.Apply(roster.Units, roster.Detachments,
            Classify(rule.Text, new KeywordRuleTarget(["ADEPTUS ASTARTES", "infantry"])));

        Single(roster, "Scout Squad").InboundAbilities.Should().ContainSingle();
        Single(roster, "Impulsor").InboundAbilities.Should().BeEmpty();
    }

    [Fact]
    public void ANonMatchingUnit_IsUnaffected()
    {
        var roster = DecemberTemplars();

        DetachmentRuleInboundAbilityResolver.Apply(roster.Units, roster.Detachments,
            Classify(FaithFuelledResolve(roster).Text, new KeywordRuleTarget(["SWORD BRETHREN SQUAD"])));

        Single(roster, "Scout Squad").InboundAbilities.Should().BeEmpty();
        Single(roster, "Impulsor").InboundAbilities.Should().BeEmpty();
    }

    [Fact]
    public void AnAttachedUnit_GainsAKeywordMatchedRule_ViaAnyPresentComponent()
    {
        var roster = DecemberTemplars();

        DetachmentRuleInboundAbilityResolver.Apply(roster.Units, roster.Detachments,
            Classify(FaithFuelledResolve(roster).Text, new KeywordRuleTarget(["CHAPLAIN GRIMALDUS"])));

        var attached = Single(roster, "Crusader Squad with Chaplain Grimaldus");
        attached.InboundAbilities.Should().ContainSingle(a => a.Name == "Faith-Fuelled Resolve");
        Single(roster, "Crusader Squad with Marshal").InboundAbilities.Should().BeEmpty();
    }

    [Fact]
    public void ADetachmentRuleWithNoClassification_AttachesNothing()
    {
        var roster = DecemberTemplars();

        DetachmentRuleInboundAbilityResolver.Apply(roster.Units, roster.Detachments,
            ClassificationFixtures.Catalogue([]));

        roster.Units.Should().OnlyContain(u => u.InboundAbilities.Count == 0);
    }

    [Theory]
    [InlineData(typeof(SelfRuleTarget))]
    [InlineData(typeof(UnconditionalRuleTarget))]
    public void ADetachmentRuleClassifiedWithANonKeywordTarget_AttachesNothing(Type targetType)
    {
        var roster = DecemberTemplars();

        DetachmentRuleInboundAbilityResolver.Apply(roster.Units, roster.Detachments,
            Classify(FaithFuelledResolve(roster).Text, (RuleTarget)Activator.CreateInstance(targetType)!));

        roster.Units.Should().OnlyContain(u => u.InboundAbilities.Count == 0);
    }
}