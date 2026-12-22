namespace Origens.Biology;

public sealed record MigrationRequest(string SpeciesId, string SourceHabitatId, string TargetHabitatId, long Count);
public sealed record MigrationRecord(ulong Tick, string SpeciesId, string SourceHabitatId, string TargetHabitatId, long Count);

public sealed partial class GeneticEcosystemSystem
{
    private static void ValidateMigrations(IReadOnlyList<MigrationRecord> history,
        HashSet<string> species, HashSet<string> habitats, ulong tick)
    {
        foreach (var entry in history)
        {
            ArgumentNullException.ThrowIfNull(entry);
            if (entry.Tick > tick || entry.Count <= 0 || !species.Contains(entry.SpeciesId)
                || !habitats.Contains(entry.SourceHabitatId) || !habitats.Contains(entry.TargetHabitatId)
                || entry.SourceHabitatId == entry.TargetHabitatId)
                throw new ArgumentException("Invalid migration history.");
        }
    }

    private static GeneticEcosystemState ApplyMigration(GeneticEcosystemState state,
        MigrationRequest request, ulong tick, Origens.Abstractions.IRandomSource random)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.SpeciesId) || string.IsNullOrWhiteSpace(request.SourceHabitatId)
            || string.IsNullOrWhiteSpace(request.TargetHabitatId) || request.Count <= 0
            || request.SourceHabitatId == request.TargetHabitatId)
            throw new ArgumentException("Invalid migration request.");

        var ecology = state.Ecology.Ecosystem;
        var registry = state.Ecology.Registry;
        var lineage = registry.Lineages.SingleOrDefault(l => l.Identity.SpeciesId == request.SpeciesId)
            ?? throw new ArgumentException("Unknown migrating species.");
        var pool = state.Genetics.Pools.Single(p => p.SpeciesId == request.SpeciesId);
        var source = pool.Habitats.SingleOrDefault(h => h.HabitatId == request.SourceHabitatId)
            ?? throw new ArgumentException("Unknown source habitat.");
        var target = pool.Habitats.SingleOrDefault(h => h.HabitatId == request.TargetHabitatId)
            ?? throw new ArgumentException("Unknown target habitat.");
        if (request.Count > source.Population || request.Count > EcosystemPopulationSystem.MaximumPopulation - target.Population)
            throw new ArgumentException("Migration exceeds available population or target capacity.");

        var sourceLoci = new List<GeneticLocus>();
        var targetLoci = new List<GeneticLocus>();
        foreach (var locus in source.Loci.OrderBy(l => l.Id, StringComparer.Ordinal))
        {
            var (remaining, selected) = PartitionLocus(locus, checked(2 * request.Count), random);
            var targetLocus = target.Loci.Single(l => l.Id == locus.Id);
            var selectedCounts = selected.Alleles.ToDictionary(a => a.Id, a => a.Copies, StringComparer.Ordinal);
            sourceLoci.Add(remaining);
            targetLoci.Add(new GeneticLocus(locus.Id, Array.AsReadOnly(targetLocus.Alleles
                .OrderBy(a => a.Id, StringComparer.Ordinal)
                .Select(a => a with { Copies = checked(a.Copies + selectedCounts[a.Id]) }).ToArray())));
        }

        var nextHabitats = new List<EcosystemHabitat>();
        foreach (var habitat in ecology.Habitats.OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            if (habitat.Id != source.HabitatId && habitat.Id != target.HabitatId)
            {
                nextHabitats.Add(habitat);
                continue;
            }
            var count = habitat.Populations.Where(p => p.SpeciesId == request.SpeciesId)
                .Select(p => p.Count).DefaultIfEmpty(0).Single();
            var moved = habitat.Id == source.HabitatId ? count - request.Count : checked(count + request.Count);
            var populations = habitat.Populations.Where(p => p.SpeciesId != request.SpeciesId)
                .Append(new LocalPopulation(request.SpeciesId, moved)).OrderBy(p => p.SpeciesId, StringComparer.Ordinal).ToArray();
            nextHabitats.Add(habitat with { Populations = Array.AsReadOnly(populations) });
        }
        var lineagePopulations = lineage.Populations.Select(p => p.HabitatId == source.HabitatId
            ? p with { Count = p.Count - request.Count }
            : p.HabitatId == target.HabitatId ? p with { Count = checked(p.Count + request.Count) } : p).ToArray();
        var lineages = registry.Lineages.Select(l => l.Identity.Id == lineage.Identity.Id
            ? l with { Populations = Array.AsReadOnly(lineagePopulations) } : l).ToArray();
        var nextRegistry = registry with { Lineages = Array.AsReadOnly(lineages) };
        var nextEcology = ecology with { Habitats = nextHabitats.AsReadOnly() };
        var geneticHabitats = pool.Habitats.Select(h => h.HabitatId == source.HabitatId
            ? h with { Population = h.Population - request.Count, Loci = sourceLoci.AsReadOnly() }
            : h.HabitatId == target.HabitatId
                ? h with { Population = checked(h.Population + request.Count), Loci = targetLoci.AsReadOnly() } : h).ToArray();
        var nextPool = pool with { Habitats = Array.AsReadOnly(geneticHabitats) };
        var pools = state.Genetics.Pools.Select(p => p.SpeciesId == pool.SpeciesId ? nextPool : p).ToArray();
        var history = (state.Migrations ?? Array.Empty<MigrationRecord>()).Append(
            new MigrationRecord(tick, request.SpeciesId, source.HabitatId, target.HabitatId, request.Count)).ToArray();
        var result = state with
        {
            Ecology = new LineageEcosystemState(nextEcology, nextRegistry),
            Genetics = state.Genetics with { Pools = Array.AsReadOnly(pools) },
            Migrations = Array.AsReadOnly(history)
        };
        Validate(result, tick);
        return result;
    }
}
