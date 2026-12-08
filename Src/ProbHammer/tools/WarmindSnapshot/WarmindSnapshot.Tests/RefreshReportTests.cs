using FluentAssertions;

namespace ProbHammer.Tools.WarmindSnapshot.Tests;

public class RefreshReportTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void AChangedFaction_IsReportedWithItsAddedAndRemovedEntries()
    {
        var directory = BundleFixture.TempDirectory();
        SnapshotRefresh.Run("index-a.js", BundleFixture.Source, directory, StatlineResolver.NoOverrides, Now);
        var updated = BundleFixture.Source
            .Replace("generatedAt:\"2026-12-07\"", "generatedAt:\"2026-12-20\"")
            .Replace("id:\"scout-squad\"", "id:\"scout-squad-2\"")
            .Replace("name:\"Assault Brethren\"", "name:\"Assault Brotherhood\"")
            .Replace("name:\"Furious Assault\"", "name:\"Furious Charge\"");

        var report = SnapshotRefresh.Run("index-b.js", updated, directory, StatlineResolver.NoOverrides, Now);

        report.Should().Contain("black-templars: catalogue date 2026-12-07 -> 2026-12-20")
            .And.Contain("added datasheets: scout-squad-2")
            .And.Contain("removed datasheets: scout-squad")
            .And.Contain("added Detachments: Assault Brotherhood")
            .And.Contain("removed Detachments: Assault Brethren")
            .And.Contain("Assault Brotherhood / Furious Charge")
            .And.Contain("Assault Brethren / Furious Assault");
    }

    [Fact]
    public void AnUnchangedCatalogueDate_IsNotReported()
    {
        var directory = BundleFixture.TempDirectory();
        SnapshotRefresh.Run("index-a.js", BundleFixture.Source, directory, StatlineResolver.NoOverrides, Now);

        var report = SnapshotRefresh.Run("index-b.js", BundleFixture.Source.Replace("A surge move.", "A surge."),
            directory, StatlineResolver.NoOverrides, Now);

        report.Should().Be("No changes.");
    }

    [Theory]
    [InlineData("<script type=\"module\" crossorigin src=\"/builder/assets/index-DjmEfMxh.js\"></script>", "index-DjmEfMxh.js")]
    [InlineData("<html></html>", null)]
    public void BundleName_IsReadFromTheBuilderPage(string page, string? expected) =>
        BundleDownloader.BundleName(page).Should().Be(expected);
}
