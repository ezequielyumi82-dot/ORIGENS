using Origens.Abstractions;

namespace Origens.Biology;

public sealed record SplitPopulation(string HabitatId, long Count);
public sealed record SpeciationRequest(string ParentSpeciesId, string ChildSpeciesId,
    string ChildLineageId, IReadOnlyList<SplitPopulation> Populations);
public sealed record SpeciationRecord(ulong Tick, string ParentSpeciesId, string ChildSpeciesId,
    string ChildLineageId, IReadOnlyList<SplitPopulation> Populations);
public sealed record GeneticEcosystemState(LineageEcosystemState Ecology, GeneticRegistry Genetics,
    IReadOnlyList<SpeciationRequest> PendingSplits, IReadOnlyList<SpeciationRecord> Splits,
    IReadOnlyList<MigrationRequest>? PendingMigrations = null, IReadOnlyList<MigrationRecord>? Migrations = null,
    IsolationState? Isolation = null);

/// <summary>Advances ecology, lineage history and aggregate genetics as one transition.</summary>
public sealed partial class GeneticEcosystemSystem : ISimulationSystem<GeneticEcosystemState>
{
    private readonly LineageEcosystemSystem _ecology = new();
    public string Id => "ecosystem.genetics";
    public int Order => 200;

    public GeneticEcosystemState Step(GeneticEcosystemState state, SimulationContext context)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(state.Ecology);
        ArgumentNullException.ThrowIfNull(state.PendingSplits);
        Validate(state, context.Tick);
        var ecology = _ecology.Step(state.Ecology, context);
        var genetics = GeneticDynamics.Advance(state.Genetics, state.Ecology.Ecosystem,
            ecology.Ecosystem, context.Tick, context.Random);
        var next = new GeneticEcosystemState(ecology, genetics, Array.Empty<SpeciationRequest>(), state.Splits,
            Array.Empty<MigrationRequest>(), state.Migrations ?? Array.Empty<MigrationRecord>(), state.Isolation);
        var tick = checked(context.Tick + 1);
        foreach (var request in state.PendingMigrations ?? Array.Empty<MigrationRequest>())
            next = ApplyMigration(next, request, tick, context.Random);
        foreach (var request in state.PendingSplits)
            next = ApplySplit(next, request, tick, context.Random);
        if (next.Isolation is not null)
            next = EvaluateIsolation(next, tick, context.Random);
        Validate(next, tick);
        return next;
    }

    public static void Validate(GeneticEcosystemState state, ulong tick)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(state.Ecology);
        ArgumentNullException.ThrowIfNull(state.PendingSplits);
        ArgumentNullException.ThrowIfNull(state.Splits);
        LineageHistory.ValidateAgainst(state.Ecology.Registry, state.Ecology.Ecosystem, tick);
        GeneticDynamics.Validate(state.Genetics, state.Ecology.Ecosystem, tick);
        var bySpecies = state.Ecology.Registry.Lineages.ToDictionary(r => r.Identity.SpeciesId, StringComparer.Ordinal);
        var habitats = state.Ecology.Ecosystem.Habitats.Select(h => h.Id).ToHashSet(StringComparer.Ordinal);
        ValidateMigrations(state.Migrations ?? Array.Empty<MigrationRecord>(), bySpecies.Keys.ToHashSet(StringComparer.Ordinal), habitats, tick);
        ValidateIsolation(state, habitats, tick);
        var children = new HashSet<string>(StringComparer.Ordinal);
        foreach (var split in state.Splits)
        {
            ArgumentNullException.ThrowIfNull(split);
            if (split.Tick > tick || !children.Add(split.ChildSpeciesId)
                || !bySpecies.TryGetValue(split.ParentSpeciesId, out var parent)
                || !bySpecies.TryGetValue(split.ChildSpeciesId, out var child)
                || child.Identity.Id != split.ChildLineageId || child.Identity.ParentLineageId != parent.Identity.Id
                || child.Identity.OriginTick != split.Tick)
                throw new ArgumentException("Invalid speciation history.");
            ValidateTransfer(split.Populations, habitats);
        }
    }

    private static GeneticEcosystemState ApplySplit(GeneticEcosystemState state, SpeciationRequest request,
        ulong tick, IRandomSource random)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.ParentSpeciesId) || string.IsNullOrWhiteSpace(request.ChildSpeciesId)
            || string.IsNullOrWhiteSpace(request.ChildLineageId))
            throw new ArgumentException("Split identities must be non-empty.");
        var ecology = state.Ecology.Ecosystem;
        var registry = state.Ecology.Registry;
        var parent = registry.Lineages.SingleOrDefault(r => r.Identity.SpeciesId == request.ParentSpeciesId)
            ?? throw new ArgumentException("Unknown parent species.");
        if (parent.ExtinctionTick is not null
            || registry.Lineages.Any(r => r.Identity.SpeciesId == request.ChildSpeciesId || r.Identity.Id == request.ChildLineageId))
            throw new ArgumentException("Parent is extinct or child identity already exists.");
        var habitats = ecology.Habitats.Select(h => h.Id).ToHashSet(StringComparer.Ordinal);
        var transfer = ValidateTransfer(request.Populations, habitats);
        foreach (var p in parent.Populations)
            if (transfer.GetValueOrDefault(p.HabitatId) > p.Count)
                throw new ArgumentException("Split exceeds parent population.");

        var parentSpecies = ecology.Species.Single(s => s.Id == request.ParentSpeciesId);
        var newSpecies = ecology.Species.Append(parentSpecies with { Id = request.ChildSpeciesId })
            .OrderBy(s => s.Id, StringComparer.Ordinal).ToArray();
        var newHabitats = new List<EcosystemHabitat>();
        var parentCounts = new List<LineagePopulation>();
        var childCounts = new List<LineagePopulation>();
        foreach (var h in ecology.Habitats.OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            var moved = transfer.GetValueOrDefault(h.Id);
            var count = h.Populations.Where(p => p.SpeciesId == request.ParentSpeciesId)
                .Select(p => p.Count).DefaultIfEmpty(0).Single();
            var populations = h.Populations.Where(p => p.SpeciesId != request.ParentSpeciesId).ToList();
            populations.Add(new LocalPopulation(request.ParentSpeciesId, count - moved));
            populations.Add(new LocalPopulation(request.ChildSpeciesId, moved));
            newHabitats.Add(h with { Populations = Array.AsReadOnly(populations.OrderBy(p => p.SpeciesId, StringComparer.Ordinal).ToArray()) });
            parentCounts.Add(new LineagePopulation(h.Id, count - moved));
            childCounts.Add(new LineagePopulation(h.Id, moved));
        }
        var parentExtinct = parentCounts.All(p => p.Count == 0);
        var records = registry.Lineages.Where(r => r.Identity.Id != parent.Identity.Id).ToList();
        records.Add(parent with { Populations = parentCounts.AsReadOnly(), ExtinctionTick = parentExtinct ? tick : null });
        records.Add(new LineageRecord(new LineageIdentity(request.ChildLineageId, request.ChildSpeciesId, parent.Identity.Id, tick),
            childCounts.AsReadOnly(), null));
        var extinctions = registry.Extinctions.ToList();
        if (parentExtinct) extinctions.Add(new LineageExtinction(parent.Identity.Id, parent.Identity.SpeciesId, tick));
        var nextRegistry = registry with { Lineages = Array.AsReadOnly(records.OrderBy(r => r.Identity.Id, StringComparer.Ordinal).ToArray()),
            Extinctions = extinctions.AsReadOnly() };
        var nextEcology = ecology with { Species = Array.AsReadOnly(newSpecies), Habitats = newHabitats.AsReadOnly() };

        var geneticParent = state.Genetics.Pools.Single(p => p.SpeciesId == request.ParentSpeciesId);
        var parentHabitats = new List<GeneticHabitat>();
        var childHabitats = new List<GeneticHabitat>();
        foreach (var h in geneticParent.Habitats.OrderBy(h => h.HabitatId, StringComparer.Ordinal))
        {
            var moved = transfer.GetValueOrDefault(h.HabitatId);
            var parentLoci = new List<GeneticLocus>();
            var childLoci = new List<GeneticLocus>();
            foreach (var locus in h.Loci.OrderBy(l => l.Id, StringComparer.Ordinal))
            {
                var (remaining, selected) = PartitionLocus(locus, checked(2 * moved), random);
                parentLoci.Add(remaining);
                childLoci.Add(selected);
            }
            parentHabitats.Add(new GeneticHabitat(h.HabitatId, h.Population - moved, parentLoci.AsReadOnly()));
            childHabitats.Add(new GeneticHabitat(h.HabitatId, moved, childLoci.AsReadOnly()));
        }
        var pools = state.Genetics.Pools.Where(p => p.SpeciesId != request.ParentSpeciesId).ToList();
        pools.Add(geneticParent with { Habitats = parentHabitats.AsReadOnly() });
        pools.Add(geneticParent with { SpeciesId = request.ChildSpeciesId, Habitats = childHabitats.AsReadOnly() });
        var nextGenetics = state.Genetics with { Pools = Array.AsReadOnly(pools.OrderBy(p => p.SpeciesId, StringComparer.Ordinal).ToArray()) };
        var history = state.Splits.Append(new SpeciationRecord(tick, request.ParentSpeciesId, request.ChildSpeciesId,
            request.ChildLineageId, Array.AsReadOnly(transfer.Select(p => new SplitPopulation(p.Key, p.Value)).ToArray()))).ToArray();
        var result = state with { Ecology = new LineageEcosystemState(nextEcology, nextRegistry), Genetics = nextGenetics,
            Splits = Array.AsReadOnly(history) };
        Validate(result, tick);
        return result;
    }

    private static SortedDictionary<string, long> ValidateTransfer(IReadOnlyList<SplitPopulation> populations, HashSet<string> habitats)
    {
        ArgumentNullException.ThrowIfNull(populations);
        var result = new SortedDictionary<string, long>(StringComparer.Ordinal);
        foreach (var p in populations)
        {
            ArgumentNullException.ThrowIfNull(p);
            if (!habitats.Contains(p.HabitatId) || p.Count < 0 || !result.TryAdd(p.HabitatId, p.Count))
                throw new ArgumentException("Invalid or duplicate split population.");
        }
        if (!result.Values.Any(n => n > 0)) throw new ArgumentException("A split requires a positive population.");
        return result;
    }

    private static (GeneticLocus Remaining, GeneticLocus Selected) PartitionLocus(GeneticLocus locus, long copies, IRandomSource random)
    {
        var alleles = locus.Alleles.OrderBy(a => a.Id, StringComparer.Ordinal).ToArray();
        var remaining = alleles.Select(a => a.Copies).ToArray();
        var selected = new long[alleles.Length];
        var total = remaining.Sum();
        if (copies > total) throw new ArgumentException("Split exceeds allele copies.");
        if (copies == total)
        {
            selected = remaining.ToArray();
            Array.Clear(remaining);
        }
        else for (long n = 0; n < copies; n++)
        {
            var draw = Below(random, (ulong)total);
            for (var i = 0; i < remaining.Length; i++)
            {
                if (draw < (ulong)remaining[i])
                {
                    remaining[i]--;
                    selected[i]++;
                    break;
                }
                draw -= (ulong)remaining[i];
            }
            total--;
        }
        GeneticLocus Make(long[] counts) => new(locus.Id,
            Array.AsReadOnly(alleles.Select((a, i) => a with { Copies = counts[i] }).ToArray()));
        return (Make(remaining), Make(selected));
    }

    private static ulong Below(IRandomSource random, ulong bound)
    {
        var threshold = unchecked(0UL - bound) % bound;
        ulong value;
        do { value = random.NextUInt64(); } while (value < threshold);
        return value % bound;
    }
}
