using System.Text.Json;
using System.Text.Json.Serialization;
using ProbHammer.Core.Domain.Import.Warmind;
using ProbHammer.Tests.Domain.Catalogue.Warmind;

namespace ProbHammer.Tests.Domain.Import.Warmind;

/// <summary>
/// Builds a Warmind share code for tests, against the checked-in snapshot's datasheets. A unit's model
/// types start at their minimum size (at least 1), so only what a test cares about needs stating.
/// </summary>
public sealed class WarmindListBuilder(string factionId, int pointsLimit = 2000)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly List<string> _detachments = [];
    private readonly List<UnitBuilder> _units = [];

    public WarmindListBuilder Detachment(string name)
    {
        _detachments.Add(name);
        return this;
    }

    /// <summary>Adds a unit; <paramref name="attachedTo"/> is the index of the unit it leads.</summary>
    public WarmindListBuilder Unit(string datasheetId, Action<UnitBuilder>? configure = null, int? attachedTo = null,
        string? alliedFaction = null)
    {
        var sheet = CheckedInSnapshot.Catalogue.FindFaction(alliedFaction ?? factionId)!.Units.Single(u => u.Id == datasheetId);
        var unit = new UnitBuilder(datasheetId, sheet.Composition.Models.ToDictionary(m => m.Name, m => Math.Max(m.Min ?? 1, 1)))
        {
            AttachedTo = attachedTo,
            AlliedFaction = alliedFaction
        };
        configure?.Invoke(unit);
        _units.Add(unit);
        return this;
    }

    public WarmindListDto Build() => new()
    {
        Name = "Test List",
        Faction = factionId,
        Edition = "11e",
        PointsLimit = pointsLimit,
        Detachments = _detachments,
        Units = _units.Select(u => u.Build()).ToList()
    };

    public string Encode() => WarmindTestData.Encode(JsonSerializer.Serialize(Build(), Options));

    public sealed class UnitBuilder(string datasheetId, Dictionary<string, int> counts)
    {
        private readonly Dictionary<string, Dictionary<string, int>> _weapons = [];
        private readonly Dictionary<string, List<IReadOnlyDictionary<string, int>>> _instances = [];
        private string? _enhancement;
        private string? _upgrade;

        internal int? AttachedTo { get; init; }
        internal string? AlliedFaction { get; init; }

        public UnitBuilder Models(string modelType, int count)
        {
            counts[modelType] = count;
            return this;
        }

        /// <summary>Records <paramref name="count"/> models of <paramref name="modelType"/> taking <paramref name="option"/>.</summary>
        public UnitBuilder Option(string modelType, string option, int count = 1)
        {
            if (!_weapons.TryGetValue(modelType, out var options))
                _weapons[modelType] = options = [];
            options[option] = count;
            return this;
        }

        /// <summary>Records one model's own options, the way Warmind does when loadouts differ.</summary>
        public UnitBuilder Model(string modelType, params string[] options)
        {
            if (!_instances.TryGetValue(modelType, out var models))
                _instances[modelType] = models = [];
            models.Add(options.ToDictionary(o => o, _ => 1));
            return this;
        }

        public UnitBuilder Enhancement(string name)
        {
            _enhancement = name;
            return this;
        }

        public UnitBuilder Upgrade(string name)
        {
            _upgrade = name;
            return this;
        }

        internal WarmindListUnitDto Build() => new()
        {
            DatasheetId = datasheetId,
            AttachedTo = AttachedTo,
            AlliedFaction = AlliedFaction,
            Enhancement = _enhancement,
            Upgrade = _upgrade,
            Composition = new WarmindListCompositionDto
            {
                Counts = counts,
                Weapons = _weapons.ToDictionary(w => w.Key, IReadOnlyDictionary<string, int> (w) => w.Value),
                Instances = _instances.ToDictionary(i => i.Key, IReadOnlyList<IReadOnlyDictionary<string, int>> (i) => i.Value)
            }
        };
    }
}
