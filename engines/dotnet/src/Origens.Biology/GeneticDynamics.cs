using Origens.Abstractions;

namespace Origens.Biology;

public sealed record AlleleCount(string Id, long Copies);
public sealed record GeneticLocus(string Id, IReadOnlyList<AlleleCount> Alleles);
public sealed record GeneticHabitat(string HabitatId, long Population, IReadOnlyList<GeneticLocus> Loci);
public sealed record AlleleFitness(string LocusId, string AlleleId, double Weight);
public sealed record GeneticPool(string SpeciesId, double MutationRate,
    IReadOnlyList<AlleleFitness> Fitness, IReadOnlyList<GeneticHabitat> Habitats);
public sealed record GeneticRegistry(int SchemaVersion, ulong Tick, IReadOnlyList<GeneticPool> Pools);

/// <summary>Aggregate diploid copy counts. Loci are sampled independently.</summary>
public static class GeneticDynamics
{
    public const int CurrentSchemaVersion = 1;

    public static void Validate(GeneticRegistry registry, EcosystemState ecology, ulong tick)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(ecology);
        ArgumentNullException.ThrowIfNull(registry.Pools);
        if (registry.SchemaVersion != CurrentSchemaVersion || registry.Tick != tick)
            throw new ArgumentException("Unsupported genetic schema or mismatched tick.");
        var species = ecology.Species.ToDictionary(s => s.Id, StringComparer.Ordinal);
        var habitats = ecology.Habitats.ToDictionary(h => h.Id, StringComparer.Ordinal);
        var seenSpecies = new HashSet<string>(StringComparer.Ordinal);
        foreach (var pool in registry.Pools)
        {
            ArgumentNullException.ThrowIfNull(pool);
            if (!species.ContainsKey(pool.SpeciesId) || !seenSpecies.Add(pool.SpeciesId))
                throw new ArgumentException("Unknown or duplicate genetic species.");
            if (!double.IsFinite(pool.MutationRate) || pool.MutationRate < 0 || pool.MutationRate > 1)
                throw new ArgumentOutOfRangeException(nameof(registry), "Invalid mutation rate.");
            ArgumentNullException.ThrowIfNull(pool.Habitats);
            ArgumentNullException.ThrowIfNull(pool.Fitness);
            var seenHabitats = new HashSet<string>(StringComparer.Ordinal);
            Dictionary<string, string[]>? schema = null;
            foreach (var habitat in pool.Habitats)
            {
                ArgumentNullException.ThrowIfNull(habitat);
                if (!habitats.TryGetValue(habitat.HabitatId, out var ecological)
                    || !seenHabitats.Add(habitat.HabitatId))
                    throw new ArgumentException("Unknown or duplicate genetic habitat.");
                var expected = ecological.Populations.Where(p => p.SpeciesId == pool.SpeciesId)
                    .Select(p => p.Count).DefaultIfEmpty(0).Single();
                if (habitat.Population != expected || expected < 0
                    || expected > EcosystemPopulationSystem.MaximumPopulation)
                    throw new ArgumentException("Genetic and ecological populations differ.");
                ArgumentNullException.ThrowIfNull(habitat.Loci);
                var local = new Dictionary<string, string[]>(StringComparer.Ordinal);
                foreach (var locus in habitat.Loci)
                {
                    ArgumentNullException.ThrowIfNull(locus);
                    RequireId(locus.Id);
                    ArgumentNullException.ThrowIfNull(locus.Alleles);
                    var ids = new HashSet<string>(StringComparer.Ordinal);
                    long total = 0;
                    foreach (var allele in locus.Alleles)
                    {
                        ArgumentNullException.ThrowIfNull(allele);
                        RequireId(allele.Id);
                        if (allele.Copies < 0 || !ids.Add(allele.Id))
                            throw new ArgumentException("Invalid or duplicate allele.");
                        total = checked(total + allele.Copies);
                    }
                    if (ids.Count == 0 || total != checked(2 * expected)
                        || !local.TryAdd(locus.Id, ids.OrderBy(id => id, StringComparer.Ordinal).ToArray()))
                        throw new ArgumentException("Invalid locus or allele copy total.");
                }
                if (local.Count == 0) throw new ArgumentException("At least one locus is required.");
                if (schema is null) schema = local;
                else if (schema.Count != local.Count || schema.Any(pair =>
                    !local.TryGetValue(pair.Key, out var ids) || !pair.Value.SequenceEqual(ids, StringComparer.Ordinal)))
                    throw new ArgumentException("Locus and allele identities must match across habitats.");
            }
            if (seenHabitats.Count != habitats.Count)
                throw new ArgumentException("Every genetic pool requires every habitat.");
            var fitnessKeys = new HashSet<(string, string)>();
            foreach (var fitness in pool.Fitness)
            {
                ArgumentNullException.ThrowIfNull(fitness);
                if (!double.IsFinite(fitness.Weight) || fitness.Weight < 0
                    || schema is null || !schema.TryGetValue(fitness.LocusId, out var ids)
                    || !ids.Contains(fitness.AlleleId, StringComparer.Ordinal)
                    || !fitnessKeys.Add((fitness.LocusId, fitness.AlleleId)))
                    throw new ArgumentException("Invalid or duplicate allele fitness.");
            }
        }
        if (seenSpecies.Count != species.Count)
            throw new ArgumentException("Every species requires a genetic pool.");
    }

    public static GeneticRegistry Advance(GeneticRegistry registry, EcosystemState previous,
        EcosystemState next, ulong tick, IRandomSource random)
    {
        ArgumentNullException.ThrowIfNull(random);
        Validate(registry, previous, tick);
        var nextTick = checked(tick + 1);
        var nextSpecies = next.Species.Select(s => s.Id).OrderBy(id => id, StringComparer.Ordinal);
        if (!nextSpecies.SequenceEqual(registry.Pools.Select(p => p.SpeciesId).OrderBy(id => id, StringComparer.Ordinal), StringComparer.Ordinal)
            || !next.Habitats.Select(h => h.Id).OrderBy(id => id, StringComparer.Ordinal)
                .SequenceEqual(previous.Habitats.Select(h => h.Id).OrderBy(id => id, StringComparer.Ordinal), StringComparer.Ordinal))
            throw new ArgumentException("Species and habitats cannot change during genetic evolution.");
        var populations = next.Habitats.ToDictionary(h => h.Id,
            h => h.Populations.ToDictionary(p => p.SpeciesId, p => p.Count, StringComparer.Ordinal), StringComparer.Ordinal);
        var pools = new List<GeneticPool>();
        foreach (var pool in registry.Pools.OrderBy(p => p.SpeciesId, StringComparer.Ordinal))
        {
            var fitness = pool.Fitness.ToDictionary(f => (f.LocusId, f.AlleleId), f => f.Weight);
            var habitats = new List<GeneticHabitat>();
            foreach (var habitat in pool.Habitats.OrderBy(h => h.HabitatId, StringComparer.Ordinal))
            {
                var population = populations[habitat.HabitatId].GetValueOrDefault(pool.SpeciesId);
                if (population < 0 || population > EcosystemPopulationSystem.MaximumPopulation
                    || (habitat.Population == 0 && population > 0))
                    throw new ArgumentException("Invalid population or unmodeled immigration.");
                var loci = new List<GeneticLocus>();
                foreach (var locus in habitat.Loci.OrderBy(l => l.Id, StringComparer.Ordinal))
                    loci.Add(EvolveLocus(locus, habitat.Population, population, pool.MutationRate, fitness, random));
                habitats.Add(new GeneticHabitat(habitat.HabitatId, population, loci.AsReadOnly()));
            }
            pools.Add(pool with { Habitats = habitats.AsReadOnly(),
                Fitness = Array.AsReadOnly(pool.Fitness.OrderBy(f => f.LocusId, StringComparer.Ordinal)
                    .ThenBy(f => f.AlleleId, StringComparer.Ordinal).ToArray()) });
        }
        var result = new GeneticRegistry(CurrentSchemaVersion, nextTick, pools.AsReadOnly());
        Validate(result, next, nextTick);
        return result;
    }

    private static GeneticLocus EvolveLocus(GeneticLocus locus, long initial, long final, double mutation,
        IReadOnlyDictionary<(string, string), double> fitness, IRandomSource random)
    {
        var alleles = locus.Alleles.OrderBy(a => a.Id, StringComparer.Ordinal).ToArray();
        var counts = new long[alleles.Length];
        var copies = checked(2 * final);
        if (copies > 0)
        {
            if (initial == 0) throw new ArgumentException("No ancestral copies.");
            var weights = alleles.Select(a => a.Copies == 0 ? 0 :
                (a.Copies / (2.0 * initial)) * fitness.GetValueOrDefault((locus.Id, a.Id), 1)).ToArray();
            var max = weights.Max();
            if (!(max > 0) || !double.IsFinite(max))
                throw new ArgumentException("Positive finite ancestral fitness is required.");
            for (var i = 0; i < weights.Length; i++) weights[i] /= max;
            var total = weights.Sum();
            for (long n = 0; n < copies; n++)
            {
                var draw = Unit(random) * total;
                var chosen = -1;
                for (var i = 0; i < weights.Length; i++)
                {
                    if (weights[i] <= 0) continue;
                    chosen = i;
                    draw -= weights[i];
                    if (draw < 0) break;
                }
                if (alleles.Length > 1 && mutation > 0 && Unit(random) < mutation)
                {
                    var alternative = (int)(Unit(random) * (alleles.Length - 1));
                    chosen = alternative >= chosen ? alternative + 1 : alternative;
                }
                counts[chosen]++;
            }
        }
        return new GeneticLocus(locus.Id, Array.AsReadOnly(alleles.Select((a, i) => a with { Copies = counts[i] }).ToArray()));
    }

    internal static double Unit(IRandomSource random)
    {
        var value = random.NextUnit();
        if (!double.IsFinite(value) || value < 0 || value >= 1)
            throw new InvalidOperationException("Random source must return values in [0, 1).");
        return value;
    }

    private static void RequireId(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Genetic IDs must be non-empty.");
    }
}
