using Origens.Abstractions;

namespace Origens.Biology;

public sealed record LineageIdentity(string Id, string SpeciesId, string? ParentLineageId = null, ulong OriginTick = 0);
public sealed record LineagePopulation(string HabitatId, long Count);
public sealed record LineageRecord(LineageIdentity Identity, IReadOnlyList<LineagePopulation> Populations, ulong? ExtinctionTick);
public sealed record LineageExtinction(string LineageId, string SpeciesId, ulong Tick);
public sealed record LineageRegistry(int SchemaVersion, ulong Tick,
    IReadOnlyList<LineageRecord> Lineages, IReadOnlyList<LineageExtinction> Extinctions);
public sealed record LineageEcosystemState(EcosystemState Ecosystem, LineageRegistry Registry);

/// <summary>Tracks one persistent lineage per species for aggregate ecosystem populations.</summary>
public static class LineageHistory
{
    public const int CurrentSchemaVersion = 1;

    public static LineageRegistry Create(EcosystemState ecosystem, IEnumerable<LineageIdentity> identities, ulong tick = 0)
    {
        ArgumentNullException.ThrowIfNull(identities);
        var populations = ReadPopulations(ecosystem);
        var records = new List<LineageRecord>();
        var extinctions = new List<LineageExtinction>();
        foreach (var identity in identities.OrderBy(i => i?.Id, StringComparer.Ordinal))
        {
            ArgumentNullException.ThrowIfNull(identity);
            RequireId(identity.Id);
            RequireId(identity.SpeciesId);
            if (identity.ParentLineageId is not null) RequireId(identity.ParentLineageId);
            if (identity.OriginTick > tick || !populations.TryGetValue(identity.SpeciesId, out var counts))
                throw new ArgumentException("Invalid lineage origin or species.", nameof(identities));
            var extinct = counts.Values.All(n => n == 0);
            records.Add(new LineageRecord(identity, Freeze(counts), extinct ? tick : null));
            if (extinct) extinctions.Add(new LineageExtinction(identity.Id, identity.SpeciesId, tick));
        }
        var registry = new LineageRegistry(CurrentSchemaVersion, tick, records.AsReadOnly(), extinctions.AsReadOnly());
        ValidateAgainst(registry, ecosystem, tick);
        return registry;
    }

    public static LineageRegistry Advance(LineageRegistry registry, EcosystemState previous, EcosystemState next, ulong tick)
    {
        ValidateAgainst(registry, previous, tick);
        var nextPopulations = ReadPopulations(next);
        var previousPopulations = ReadPopulations(previous);
        if (!nextPopulations.Keys.SequenceEqual(previousPopulations.Keys, StringComparer.Ordinal)
            || !next.Habitats.Select(h => h.Id).OrderBy(id => id, StringComparer.Ordinal)
                .SequenceEqual(previous.Habitats.Select(h => h.Id).OrderBy(id => id, StringComparer.Ordinal), StringComparer.Ordinal))
            throw new ArgumentException("Species and habitat identities cannot change during a population tick.", nameof(next));

        var nextTick = checked(tick + 1);
        var records = new List<LineageRecord>();
        var events = registry.Extinctions.ToList();
        foreach (var record in registry.Lineages.OrderBy(r => r.Identity.Id, StringComparer.Ordinal))
        {
            var counts = nextPopulations[record.Identity.SpeciesId];
            var empty = counts.Values.All(n => n == 0);
            if (record.ExtinctionTick is not null && !empty)
                throw new InvalidOperationException("An extinct lineage cannot be reactivated.");
            var extinctionTick = record.ExtinctionTick;
            if (extinctionTick is null && empty)
            {
                extinctionTick = nextTick;
                events.Add(new LineageExtinction(record.Identity.Id, record.Identity.SpeciesId, nextTick));
            }
            records.Add(record with { Populations = Freeze(counts), ExtinctionTick = extinctionTick });
        }
        var result = new LineageRegistry(CurrentSchemaVersion, nextTick, records.AsReadOnly(), events.AsReadOnly());
        ValidateAgainst(result, next, nextTick);
        return result;
    }

    public static void ValidateAgainst(LineageRegistry registry, EcosystemState ecosystem, ulong tick)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(registry.Lineages);
        ArgumentNullException.ThrowIfNull(registry.Extinctions);
        if (registry.SchemaVersion != CurrentSchemaVersion || registry.Tick != tick)
            throw new ArgumentException("Unsupported lineage schema or mismatched tick.", nameof(registry));
        var populations = ReadPopulations(ecosystem);
        var byId = new Dictionary<string, LineageRecord>(StringComparer.Ordinal);
        var speciesIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var record in registry.Lineages)
        {
            ArgumentNullException.ThrowIfNull(record);
            ArgumentNullException.ThrowIfNull(record.Identity);
            var identity = record.Identity;
            RequireId(identity.Id);
            RequireId(identity.SpeciesId);
            if (!byId.TryAdd(identity.Id, record) || !speciesIds.Add(identity.SpeciesId))
                throw new ArgumentException("Duplicate lineage or species ID.", nameof(registry));
            if (identity.OriginTick > tick || !populations.TryGetValue(identity.SpeciesId, out var expected))
                throw new ArgumentException("Unknown species or future origin.", nameof(registry));
            ArgumentNullException.ThrowIfNull(record.Populations);
            var actual = new SortedDictionary<string, long>(StringComparer.Ordinal);
            foreach (var p in record.Populations)
            {
                ArgumentNullException.ThrowIfNull(p);
                RequireId(p.HabitatId);
                if (p.Count < 0 || !actual.TryAdd(p.HabitatId, p.Count))
                    throw new ArgumentException("Invalid lineage population.", nameof(registry));
            }
            if (!actual.SequenceEqual(expected))
                throw new ArgumentException("Lineage populations do not match the ecosystem.", nameof(registry));
            var empty = actual.Values.All(n => n == 0);
            if (empty != record.ExtinctionTick.HasValue
                || (record.ExtinctionTick is ulong end && (end < identity.OriginTick || end > tick)))
                throw new ArgumentException("Invalid extinction status.", nameof(registry));
        }
        if (speciesIds.Count != populations.Count)
            throw new ArgumentException("Every species requires exactly one lineage.", nameof(registry));

        foreach (var record in byId.Values)
        {
            var visited = new HashSet<string>(StringComparer.Ordinal);
            var current = record;
            while (current.Identity.ParentLineageId is string parent)
            {
                if (!visited.Add(current.Identity.Id) || !byId.TryGetValue(parent, out var ancestor))
                    throw new ArgumentException("Cyclic or missing lineage ancestry.", nameof(registry));
                if (ancestor.Identity.OriginTick > current.Identity.OriginTick
                    || (ancestor.ExtinctionTick is ulong end && end < current.Identity.OriginTick))
                    throw new ArgumentException("Inconsistent lineage ancestry dates.", nameof(registry));
                current = ancestor;
            }
        }

        var eventIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var e in registry.Extinctions)
        {
            ArgumentNullException.ThrowIfNull(e);
            if (!byId.TryGetValue(e.LineageId, out var record) || !eventIds.Add(e.LineageId)
                || record.Identity.SpeciesId != e.SpeciesId || record.ExtinctionTick != e.Tick)
                throw new ArgumentException("Invalid extinction history.", nameof(registry));
        }
        if (eventIds.Count != byId.Values.Count(r => r.ExtinctionTick.HasValue))
            throw new ArgumentException("Missing extinction history.", nameof(registry));
    }

    private static SortedDictionary<string, SortedDictionary<string, long>> ReadPopulations(EcosystemState ecosystem)
    {
        ArgumentNullException.ThrowIfNull(ecosystem);
        ArgumentNullException.ThrowIfNull(ecosystem.Species);
        ArgumentNullException.ThrowIfNull(ecosystem.Habitats);
        var result = new SortedDictionary<string, SortedDictionary<string, long>>(StringComparer.Ordinal);
        foreach (var species in ecosystem.Species)
        {
            ArgumentNullException.ThrowIfNull(species);
            RequireId(species.Id);
            if (!result.TryAdd(species.Id, new SortedDictionary<string, long>(StringComparer.Ordinal)))
                throw new ArgumentException("Duplicate species ID.", nameof(ecosystem));
        }
        var habitats = new HashSet<string>(StringComparer.Ordinal);
        foreach (var habitat in ecosystem.Habitats)
        {
            ArgumentNullException.ThrowIfNull(habitat);
            RequireId(habitat.Id);
            ArgumentNullException.ThrowIfNull(habitat.Populations);
            if (!habitats.Add(habitat.Id)) throw new ArgumentException("Duplicate habitat ID.", nameof(ecosystem));
            foreach (var counts in result.Values) counts.Add(habitat.Id, 0);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in habitat.Populations)
            {
                ArgumentNullException.ThrowIfNull(p);
                if (!result.TryGetValue(p.SpeciesId, out var counts) || !seen.Add(p.SpeciesId)
                    || p.Count < 0 || p.Count > EcosystemPopulationSystem.MaximumPopulation)
                    throw new ArgumentException("Invalid local population.", nameof(ecosystem));
                counts[habitat.Id] = p.Count;
            }
        }
        return result;
    }

    private static IReadOnlyList<LineagePopulation> Freeze(SortedDictionary<string, long> counts) =>
        Array.AsReadOnly(counts.Select(p => new LineagePopulation(p.Key, p.Value)).ToArray());

    private static void RequireId(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("IDs must be non-empty.");
    }
}

/// <summary>Advances ecology and its lineage history as one simulation transition.</summary>
public sealed class LineageEcosystemSystem : ISimulationSystem<LineageEcosystemState>
{
    private readonly EcosystemPopulationSystem _population = new();
    public string Id => "ecosystem.lineages";
    public int Order => 200;

    public LineageEcosystemState Step(LineageEcosystemState state, SimulationContext context)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);
        LineageHistory.ValidateAgainst(state.Registry, state.Ecosystem, context.Tick);
        var next = _population.Step(state.Ecosystem, context);
        var registry = LineageHistory.Advance(state.Registry, state.Ecosystem, next, context.Tick);
        return new LineageEcosystemState(next, registry);
    }
}
