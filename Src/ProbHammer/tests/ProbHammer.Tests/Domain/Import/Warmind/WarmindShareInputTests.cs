using FluentAssertions;
using ProbHammer.Core.Domain.Import.Warmind;

namespace ProbHammer.Tests.Domain.Import.Warmind;

public class WarmindShareInputTests
{
    [Theory]
    [InlineData("https://warmind.online/l/YV99UC46Y2")]
    [InlineData("  Here's my list: warmind.online/l/yv99uc46y2 \n")]
    [InlineData("https://warmind.online/builder/#/pretty?l=YV99UC46Y2")]
    public void APastedShareLink_IsRecognizedWithItsCode(string text)
    {
        WarmindShareInput.Recognize(text).Should().Be(new WarmindShareInput(WarmindShareInputKind.Link, "YV99UC46Y2"));
    }

    [Fact]
    public void AShareCode_IsRecognizedWithoutALink()
    {
        var input = WarmindShareInput.Recognize(WarmindTestData.DecemberTemplarsCode + "\n");

        input.Should().Be(new WarmindShareInput(WarmindShareInputKind.Code, WarmindTestData.DecemberTemplarsCode));
    }

    [Fact]
    public void AnEscapedShareCodeInAPrettyLink_IsRecognized()
    {
        var code = WarmindTestData.DecemberTemplarsCode;
        var input = WarmindShareInput.Recognize(
            "https://warmind.online/builder/#/pretty?c=" + Uri.EscapeDataString(code));

        input.Should().Be(new WarmindShareInput(WarmindShareInputKind.Code, code));
    }

    [Theory]
    [InlineData("https://warmind.online/l/YV99UC46Y1")]
    [InlineData("https://warmind.online/l/YV99UC46Y2X")]
    public void ALinkWithAnInvalidCode_IsNotRecognized(string text)
    {
        WarmindShareInput.TryRecognize(text).Should().BeNull();
    }

    [Fact]
    public void AGwAppTextExport_IsRejectedWithGuidance()
    {
        const string export = """
            Templars November (1550 Points)

            Black Templars
            Strike Force (2000 Points)
            Godhammer Assault Force

            CHARACTERS

            Chaplain Grimaldus (110 Points)
              • 1x Plasma pistol
            """;

        var act = () => WarmindShareInput.Recognize(export);

        act.Should().Throw<WarmindImportException>().WithMessage("*Warmind share link*share code*");
    }
}
