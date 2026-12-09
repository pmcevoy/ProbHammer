using FluentAssertions;
using ProbHammer.Core.Domain.Import.Warmind;

namespace ProbHammer.Tests.Domain.Import.Warmind;

public class WarmindShareCodeTests
{
    [Fact]
    public void TheDecemberTemplarsCode_Decodes()
    {
        var list = WarmindShareCode.Decode(WarmindTestData.DecemberTemplarsCode);

        list.Faction.Should().Be("black-templars");
        list.Edition.Should().Be("11e");
        list.PointsLimit.Should().Be(2000);
        list.Detachments.Should().Equal("Assault Brethren", "Fist of the God-Emperor", "Marshal's Household");
        list.Units.Should().HaveCount(11);
        list.Units[0].DatasheetId.Should().Be("chaplain-grimaldus");
        list.Units[0].AttachedTo.Should().Be(1);
        list.Units[0].Warlord.Should().Be(1);
        list.Units[5].Composition.Instances["Sword Brothers"].Should().HaveCount(4);
        list.Units[10].Upgrade.Should().Be("Furious Assault");
    }

    [Fact]
    public void ATruncatedCode_IsReportedAsUnreadable()
    {
        var code = WarmindTestData.DecemberTemplarsCode;

        var act = () => WarmindShareCode.Decode(code[..(code.Length / 2)]);

        act.Should().Throw<WarmindImportException>().WithMessage(WarmindShareCode.UnreadableMessage);
    }

    [Theory]
    [InlineData("""{"f":"black-templars"}""")]
    [InlineData("""{"u":[]}""")]
    [InlineData("not json")]
    public void ACodeMissingTheFactionOrUnits_IsReportedAsUnreadable(string json)
    {
        var act = () => WarmindShareCode.Decode(WarmindTestData.Encode(json));

        act.Should().Throw<WarmindImportException>().WithMessage(WarmindShareCode.UnreadableMessage);
    }

    [Fact]
    public void ACodeDecompressingPastTheCap_IsReportedAsUnreadable()
    {
        var padding = new string(' ', WarmindShareCode.MaxDecodedBytes);
        var act = () =>
            WarmindShareCode.Decode(WarmindTestData.Encode($$"""{"f":"black-templars","u":[]}{{padding}}"""));

        act.Should().Throw<WarmindImportException>().WithMessage(WarmindShareCode.UnreadableMessage);
    }

    [Fact]
    public void ATenthEditionList_IsReported()
    {
        var act = () => WarmindShareCode.Decode(WarmindTestData.Encode("""{"f":"black-templars","e":"10e","u":[]}"""));

        act.Should().Throw<WarmindImportException>().WithMessage("Only 11th edition lists are supported*10th edition*");
    }

    [Fact]
    public void AListWithNoEdition_IsTreatedAsEleventhEdition()
    {
        WarmindShareCode.Decode(WarmindTestData.Encode("""{"f":"black-templars","u":[]}""")).Faction
            .Should().Be("black-templars");
    }

    [Theory]
    [InlineData("cp")]
    [InlineData("kotc")]
    public void ASpecialGameTypeList_IsReported(string gameType)
    {
        var act = () => WarmindShareCode.Decode(
            WarmindTestData.Encode($$"""{"f":"black-templars","e":"11e","g":"{{gameType}}","u":[]}"""));

        act.Should().Throw<WarmindImportException>().WithMessage(WarmindShareCode.NotStandardListMessage);
    }
}