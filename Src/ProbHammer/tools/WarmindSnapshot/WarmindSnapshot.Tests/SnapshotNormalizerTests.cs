using System.Text.Json.Nodes;
using FluentAssertions;

namespace ProbHammer.Tools.WarmindSnapshot.Tests;

public class SnapshotNormalizerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Normalize_FailsNamingAMissingCompositionField()
    {
        var source = BundleFixture.Source.Replace("composition:", "kompozition:");

        var act = () => SnapshotNormalizer.Normalize(BundleTables.Locate(source), StatlineResolver.NoOverrides);

        act.Should().Throw<SnapshotRefreshException>().WithMessage("*crusader-squad*missing field 'composition'*");
    }

    [Fact]
    public void Normalize_KeepsADatasheetsStatlinesWeaponsAbilitiesAndModelTypes()
    {
        var squad = CrusaderSquad();

        squad["statlines"]!.AsArray().Select(s => s!["label"]!.GetValue<string>())
            .Should().Equal("Neophytes", "Initiate", "Sword Brother");
        squad["abilities"]!.AsArray().Select(a => a!["name"]!.GetValue<string>())
            .Should().Equal("Righteous Zeal", "Combat Doctrines");
        squad["composition"]!["models"]!.AsArray().Select(m => m!["name"]!.GetValue<string>())
            .Should().Equal("Sword Brother", "Initiates", "Initiate with Special Weapon", "Neophytes");
        squad["composition"]!["models"]![0]!["weaponGroups"]![0]!["options"]![0]!["weapons"]![0]!["name"]!
            .GetValue<string>().Should().Be("Heavy Bolt Pistol");
        squad.ContainsKey("ruleRefs").Should().BeFalse();
    }

    [Fact]
    public void Normalize_KeepsFactionKeywords_AndDefaultsThemToEmpty()
    {
        var snapshot = SnapshotNormalizer.Normalize(BundleTables.Locate(BundleFixture.Source),
            StatlineResolver.NoOverrides);
        var units = snapshot.Factions[0]["units"]!.AsArray();

        units[0]!["factionKeywords"]!.AsArray().Select(k => k!.GetValue<string>())
            .Should().Equal("Adeptus Astartes", "Black Templars");
        units[1]!["factionKeywords"]!.AsArray().Should().BeEmpty();
    }

    [Fact]
    public void Normalize_MarksLegendsUnits_Only()
    {
        var snapshot = SnapshotNormalizer.Normalize(BundleTables.Locate(BundleFixture.Source),
            StatlineResolver.NoOverrides);
        var units = snapshot.Factions[0]["units"]!.AsArray();

        units.Single(u => u!["id"]!.GetValue<string>() == "scout-squad")!["legends"]!.GetValue<bool>().Should()
            .BeTrue();
        units.Where(u => u!["id"]!.GetValue<string>() != "scout-squad").Should()
            .OnlyContain(u => u!["legends"] == null);
    }

    [Fact]
    public void Normalize_KeepsRetiredOptionNames()
    {
        var migration = CrusaderSquad()["composition"]!["optionMigrations"]![0]!;

        migration["model"]!.GetValue<string>().Should().Be("Initiates");
        migration["from"]![0]!.GetValue<string>().Should().Be("heavy bolt pistol and Astartes chainsword");
        migration["to"]![0]!.GetValue<string>().Should().Be("heavy bolt pistol and Initiate chainsword");
    }

    [Fact]
    public void Normalize_KeepsAWargearOptionsTextAndGrantedAbilities()
    {
        var option = CrusaderSquad()["composition"]!["models"]![0]!["weaponGroups"]![0]!["options"]![1]!;

        option["text"]!.GetValue<string>().Should().Be("The equipped model has a 4+ invulnerable save.");
        option["grantsAbility"]!.AsArray().Select(a => a!.GetValue<string>()).Should().Equal("Storm Shield");
        option["weapons"]!.AsArray().Should().BeEmpty();
    }

    [Fact]
    public void Normalize_WritesASingleRetiredOptionNameAsAList()
    {
        var migration = CrusaderSquad()["composition"]!["optionMigrations"]![1]!;

        migration["to"]!.AsArray().Select(t => t!.GetValue<string>()).Should().Equal("shotgun");
    }

    [Fact]
    public void Normalize_KeepsADetachmentsRulesStratagemsAndEnhancements()
    {
        var snapshot = SnapshotNormalizer.Normalize(BundleTables.Locate(BundleFixture.Source),
            StatlineResolver.NoOverrides);
        var detachment = snapshot.Factions[0]["detachments"]![0]!;

        detachment["rules"]![0]!["name"]!.GetValue<string>().Should().Be("Assault Mastery");
        detachment["stratagems"]![0]!["target"]!.GetValue<string>().Should().Be("That unit.");
        detachment["enhancements"]![0]!["grantsWeapon"]![0]!["a"]!.GetValue<string>().Should().Be("6");
        detachment["upgrades"]![0]!["name"]!.GetValue<string>().Should().Be("Furious Assault");
    }

    [Fact]
    public void Write_TwiceFromTheSameBundle_ProducesByteIdenticalFiles()
    {
        var directory = BundleFixture.TempDirectory();

        SnapshotRefresh.Run(BundleFixture.Chunk("index-a.js", BundleFixture.Source), directory,
            BundleFixture.RawDirectory(directory),
            StatlineResolver.NoOverrides, Now);
        var first = BundleFixture.ReadAllFiles(directory);
        var report = SnapshotRefresh.Run(BundleFixture.Chunk("index-a.js", BundleFixture.Source), directory,
            BundleFixture.RawDirectory(directory),
            StatlineResolver.NoOverrides,
            Now.AddDays(1));
        var second = BundleFixture.ReadAllFiles(directory);

        second.Keys.Should().BeEquivalentTo(first.Keys);
        foreach (var (path, bytes) in first)
            second[path].Should().Equal(bytes, because: path);
        report.Should().Be("No changes.");
    }

    [Fact]
    public void Write_ProducesTheSnapshotLayout()
    {
        var directory = BundleFixture.TempDirectory();

        SnapshotRefresh.Run(BundleFixture.Chunk("index-a.js", BundleFixture.Source), directory,
            BundleFixture.RawDirectory(directory),
            StatlineResolver.NoOverrides, Now);

        BundleFixture.ReadAllFiles(directory).Keys.Should().BeEquivalentTo(
            Path.Combine("factions", "black-templars.json"), Path.Combine("factions", "space-marines.json"),
            "weapon-keywords.json", "manifest.json");
        var manifest = Manifest(directory);
        manifest["chunks"]![0]!["name"]!.GetValue<string>().Should().Be("index-a.js");
        manifest["factions"]!["black-templars"]!.GetValue<string>().Should().Be("2026-12-07");
    }

    [Fact]
    public void Write_RecordsEveryChunkByNameWithItsHash()
    {
        var directory = BundleFixture.TempDirectory();
        BundleChunk[] chunks = [new("index-a.js", BundleFixture.Source), new("data-11e-a.js", "const x=1;")];

        SnapshotRefresh.Run(chunks, directory, BundleFixture.RawDirectory(directory),
            StatlineResolver.NoOverrides, Now);

        var recorded = Manifest(directory)["chunks"]!.AsArray();
        recorded.Select(c => c!["name"]!.GetValue<string>()).Should().Equal("data-11e-a.js", "index-a.js");
        recorded[0]!["sha256"]!.GetValue<string>()
            .Should().Be("9455369ccc7ee8a0fa87b3a86153aeeeb94f3c3b8cdb2388211f10481863e1da");
        Manifest(directory).AsObject().Select(kv => kv.Key).Should().NotContain(["bundle", "bundleSha256"]);
    }

    [Fact]
    public void Write_KeepsTheRefreshTimeOnlyWhileTheChunksAreUnchanged()
    {
        var directory = BundleFixture.TempDirectory();
        BundleChunk[] chunks = [new("index-a.js", BundleFixture.Source), new("data-11e-a.js", "const x=1;")];

        SnapshotRefresh.Run(chunks, directory, BundleFixture.RawDirectory(directory),
            StatlineResolver.NoOverrides, Now);
        SnapshotRefresh.Run(chunks.Reverse().ToList(), directory, BundleFixture.RawDirectory(directory),
            StatlineResolver.NoOverrides, Now.AddDays(1));
        var afterRerun = Manifest(directory)["refreshedAt"]!.GetValue<string>();
        SnapshotRefresh.Run([chunks[0], new("data-11e-a.js", "const x=2;")], directory,
            BundleFixture.RawDirectory(directory),
            StatlineResolver.NoOverrides,
            Now.AddDays(2));
        var afterChange = Manifest(directory)["refreshedAt"]!.GetValue<string>();

        afterRerun.Should().Be("2026-12-08T12:00:00Z");
        afterChange.Should().Be("2026-12-10T12:00:00Z");
    }

    private static JsonNode Manifest(string directory) =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(directory, "manifest.json")))!;

    private static JsonObject CrusaderSquad() =>
        SnapshotNormalizer.Normalize(BundleTables.Locate(BundleFixture.Source), StatlineResolver.NoOverrides)
            .Factions[0]["units"]!.AsArray().Single(u => u!["id"]!.GetValue<string>() == "crusader-squad")!
            .AsObject();
}