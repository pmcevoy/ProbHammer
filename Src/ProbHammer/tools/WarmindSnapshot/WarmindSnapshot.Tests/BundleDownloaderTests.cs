using FluentAssertions;

namespace ProbHammer.Tools.WarmindSnapshot.Tests;

public class BundleDownloaderTests
{
    [Fact]
    public void ChunkNames_AreTheModuleScriptAndEveryModulePreload()
    {
        const string page = """
            <link rel="icon" type="image/png" href="/favicon.png" />
            <script type="module" crossorigin src="/builder/assets/index-CXqzowQm.js"></script>
            <link rel="modulepreload" crossorigin href="/builder/assets/data-11e-GgHaKPoy.js">
            <link rel="stylesheet" crossorigin href="/builder/assets/index-DxNxY3TF.css">
            <script>if (matchMedia("(pointer: coarse)").matches) location.replace("/app/");</script>
            """;

        BundleDownloader.ChunkNames(page).Should().Equal("index-CXqzowQm.js", "data-11e-GgHaKPoy.js");
    }

    [Fact]
    public void ChunkNames_AreEmptyForAPageWithNoModuleScripts() =>
        BundleDownloader.ChunkNames("<html></html>").Should().BeEmpty();
}
