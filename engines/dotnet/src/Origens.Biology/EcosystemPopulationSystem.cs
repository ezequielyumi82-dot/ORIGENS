using Origens.Abstractions;

namespace Origens.Biology;

public sealed record EcosystemSpecies(
    string Id,
    IReadOnlyList<ResourceDemand> Demands,
    double ReproductionRate,
    double MortalityRate,
    double ShortageMortality);

public sealed record LocalPopulation(string SpeciesId, long Count);

public sealed record EcosystemHabitat(
    string Id,
    IReadOnlyList<ResourceStock> Stocks,
    IReadOnlyList<LocalPopulation> Populations);

public sealed record PopulationTransition(
    string SpeciesId, long Initial, long Births, long Deaths, long Final, double Satisfaction);

public sealed record HabitatDiagnostics(
    string HabitatId,
    ulong Tick,
    IReadOnlyDictionary<string, ResourceBalance> Resources,
    IReadOnlyList<PopulationTransition> Populations);

public sealed record EcosystemState(
    IReadOnlyList<EcosystemSpecies> Species,
    IReadOnlyList<EcosystemHabitat> Habitats,
    IReadOnlyList<HabitatDiagnostics>? LastDiagnostics = null);

/// <summary>Aggregate, resource-limited population transitions for independent habitats.</summary>
public sealed class EcosystemPopulationSystem : ISimulationSystem<EcosystemState>
{
    // Keep integer population calculations within the exact integer range of double.
    public const long MaximumPopulation = 9007199254740991L;

    public string Id => "ecosystem.population";
    public int Order => 200;

    public EcosystemState Step(EcosystemState state, SimulationContext context)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(context.Random);
        ArgumentNullException.ThrowIfNull(state.Species);
        ArgumentNullException.ThrowIfNull(state.Habitats);

        var species = new Dictionary<string, EcosystemSpecies>(StringComparer.Ordinal);
        foreach (var item in state.Species)
        {
            ArgumentNullException.ThrowIfNull(item);
            RequireId(item.Id);
            ArgumentNullException.ThrowIfNull(item.Demands);
            ValidateRate(item.ReproductionRate);
            ValidateRate(item.MortalityRate);
            ValidateRate(item.ShortageMortality);
            var demandIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var demand in item.Demands)
            {
                ArgumentNullException.ThrowIfNull(demand);
                RequireId(demand.ResourceId);
                if (!double.IsFinite(demand.PerCapita) || demand.PerCapita < 0)
                    throw new ArgumentOutOfRangeException(nameof(state), "Invalid per-capita demand.");
                if (!demandIds.Add(demand.ResourceId))
                    throw new ArgumentException("Duplicate resource demand.", nameof(state));
            }
            if (!species.TryAdd(item.Id, item with
                { Demands = Array.AsReadOnly(item.Demands.OrderBy(d => d.ResourceId, StringComparer.Ordinal).ToArray()) }))
                throw new ArgumentException("Duplicate species ID.", nameof(state));
        }

        // Validate and allocate every habitat before drawing random numbers.
        var prepared = new SortedDictionary<string, (EcosystemHabitat Habitat, ResourceEnvironmentResult Allocation)>(StringComparer.Ordinal);
        foreach (var habitat in state.Habitats)
        {
            ArgumentNullException.ThrowIfNull(habitat);
            RequireId(habitat.Id);
            ArgumentNullException.ThrowIfNull(habitat.Stocks);
            ArgumentNullException.ThrowIfNull(habitat.Populations);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var consumers = new List<ResourceConsumer>();
            foreach (var population in habitat.Populations)
            {
                ArgumentNullException.ThrowIfNull(population);
                RequireId(population.SpeciesId);
                if (!seen.Add(population.SpeciesId))
                    throw new ArgumentException("Duplicate local population.", nameof(state));
                if (!species.TryGetValue(population.SpeciesId, out var definition))
                    throw new ArgumentException("Unknown species in habitat.", nameof(state));
                if (population.Count < 0 || population.Count > MaximumPopulation)
                    throw new ArgumentOutOfRangeException(nameof(state), "Population outside supported range.");
                consumers.Add(new ResourceConsumer(definition.Id, population.Count, definition.Demands));
            }
            var allocation = MultiResourceEnvironment.AllocateTick(habitat.Stocks, consumers);
            foreach (var definition in species.Values)
                foreach (var demand in definition.Demands)
                    if (!allocation.FinalStocks.ContainsKey(demand.ResourceId))
                        throw new ArgumentException("A demanded resource is missing from a habitat.", nameof(state));
            if (!prepared.TryAdd(habitat.Id, (habitat, allocation)))
                throw new ArgumentException("Duplicate habitat ID.", nameof(state));
        }

        var habitats = new List<EcosystemHabitat>();
        var diagnostics = new List<HabitatDiagnostics>();
        foreach (var (id, entry) in prepared)
        {
            var populations = new List<LocalPopulation>();
            var transitions = new List<PopulationTransition>();
            foreach (var population in entry.Habitat.Populations.OrderBy(p => p.SpeciesId, StringComparer.Ordinal))
            {
                var definition = species[population.SpeciesId];
                var satisfaction = entry.Allocation.SatisfactionByConsumer[definition.Id];
                long births = 0;
                long deaths = 0;
                if (population.Count > 0)
                {
                    births = Round(population.Count * definition.ReproductionRate * satisfaction, context.Random);
                    var expectedDeaths = Math.Min(population.Count,
                        population.Count * (definition.MortalityRate + definition.ShortageMortality * (1 - satisfaction)));
                    deaths = Math.Min(population.Count, Round(expectedDeaths, context.Random));
                }
                var final = checked(population.Count + births - deaths);
                if (final > MaximumPopulation)
                    throw new OverflowException("Population exceeds the supported range.");
                populations.Add(new LocalPopulation(definition.Id, final));
                transitions.Add(new PopulationTransition(definition.Id, population.Count, births, deaths, final, satisfaction));
            }
            habitats.Add(new EcosystemHabitat(id,
                Array.AsReadOnly(entry.Allocation.FinalStocks.Values.OrderBy(s => s.Id, StringComparer.Ordinal).ToArray()),
                populations.AsReadOnly()));
            diagnostics.Add(new HabitatDiagnostics(id, context.Tick, entry.Allocation.Balances, transitions.AsReadOnly()));
        }

        return new EcosystemState(
            Array.AsReadOnly(species.Values.OrderBy(s => s.Id, StringComparer.Ordinal).ToArray()),
            habitats.AsReadOnly(), diagnostics.AsReadOnly());
    }

    private static long Round(double value, IRandomSource random)
    {
        var whole = Math.Floor(value);
        var draw = random.NextUnit();
        if (!double.IsFinite(draw) || draw < 0 || draw >= 1)
            throw new InvalidOperationException("Random source must return values in [0, 1).");
        return checked((long)whole + (draw < value - whole ? 1L : 0L));
    }

    private static void RequireId(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("IDs must be non-empty.");
    }

    private static void ValidateRate(double rate)
    {
        if (!double.IsFinite(rate) || rate < 0 || rate > 1)
            throw new ArgumentOutOfRangeException(nameof(rate), "Rates must be in [0, 1].");
    }
}
