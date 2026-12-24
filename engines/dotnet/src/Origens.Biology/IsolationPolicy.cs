using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Origens.Abstractions;

namespace Origens.Biology;

public sealed record IsolationPolicy(double MinDivergence, long MinPopulation, ulong MinConsecutiveTicks)
{
    public static IsolationPolicy PrototypeDefaults => new(0.25, 10, 3);
}
public sealed record IsolationObservation(string LineageId, double Divergence, long IsolatedPopulation,
    IReadOnlyList<SplitPopulation> Populations);
public sealed record IsolationCounter(string LineageId, ulong ConsecutiveTicks, ulong LastTick);
public sealed record IsolationDecision(ulong Tick, string ParentLineageId, string ChildLineageId,
    double Divergence, long IsolatedPopulation);
public sealed record IsolationState(int SchemaVersion, IsolationPolicy Policy,
    IReadOnlyList<IsolationCounter> Counters, IReadOnlyList<IsolationObservation> Pending,
    IReadOnlyList<IsolationDecision> Decisions);

public sealed partial class GeneticEcosystemSystem
{
    private const int IsolationSchemaVersion = 1;

    private static void ValidateIsolation(GeneticEcosystemState state, HashSet<string> habitats, ulong tick)
    {
        if (state.Isolation is not IsolationState isolation) return;
        ArgumentNullException.ThrowIfNull(isolation.Policy);
        ArgumentNullException.ThrowIfNull(isolation.Counters);
        ArgumentNullException.ThrowIfNull(isolation.Pending);
        ArgumentNullException.ThrowIfNull(isolation.Decisions);
        var policy = isolation.Policy;
        if (isolation.SchemaVersion != IsolationSchemaVersion || !double.IsFinite(policy.MinDivergence)
            || policy.MinDivergence < 0 || policy.MinDivergence > 1 || policy.MinPopulation < 1
            || policy.MinConsecutiveTicks < 1)
            throw new ArgumentException("Invalid isolation policy or schema.");
        var lineages = state.Ecology.Registry.Lineages.ToDictionary(l => l.Identity.Id, StringComparer.Ordinal);
        var counterIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var counter in isolation.Counters)
        {
            ArgumentNullException.ThrowIfNull(counter);
            if (!lineages.ContainsKey(counter.LineageId) || !counterIds.Add(counter.LineageId)
                || counter.ConsecutiveTicks == 0 || counter.ConsecutiveTicks >= policy.MinConsecutiveTicks
                || counter.LastTick > tick)
                throw new ArgumentException("Invalid isolation counter.");
        }
        var observed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var observation in isolation.Pending)
        {
            ArgumentNullException.ThrowIfNull(observation);
            if (!lineages.ContainsKey(observation.LineageId) || !observed.Add(observation.LineageId))
                throw new ArgumentException("Unknown or duplicate isolation observation.");
            _ = ValidateObservation(observation, habitats);
        }
        var children = new HashSet<string>(StringComparer.Ordinal);
        foreach (var decision in isolation.Decisions)
        {
            ArgumentNullException.ThrowIfNull(decision);
            if (decision.Tick > tick || !children.Add(decision.ChildLineageId)
                || !lineages.TryGetValue(decision.ParentLineageId, out var parent)
                || !lineages.TryGetValue(decision.ChildLineageId, out var child)
                || child.Identity.ParentLineageId != parent.Identity.Id || child.Identity.OriginTick != decision.Tick
                || !double.IsFinite(decision.Divergence) || decision.Divergence < 0 || decision.Divergence > 1
                || decision.IsolatedPopulation < 1
                || !state.Splits.Any(s => s.Tick == decision.Tick && s.ChildLineageId == child.Identity.Id
                    && s.ParentSpeciesId == parent.Identity.SpeciesId))
                throw new ArgumentException("Invalid isolation decision history.");
        }
    }

    private static SortedDictionary<string, long> ValidateObservation(IsolationObservation observation, HashSet<string> habitats)
    {
        if (!double.IsFinite(observation.Divergence) || observation.Divergence < 0 || observation.Divergence > 1
            || observation.IsolatedPopulation < 0)
            throw new ArgumentException("Invalid isolation observation metrics.");
        ArgumentNullException.ThrowIfNull(observation.Populations);
        var counts = new SortedDictionary<string, long>(StringComparer.Ordinal);
        long total = 0;
        foreach (var population in observation.Populations)
        {
            ArgumentNullException.ThrowIfNull(population);
            if (!habitats.Contains(population.HabitatId) || population.Count < 0 || !counts.TryAdd(population.HabitatId, population.Count))
                throw new ArgumentException("Invalid isolation candidate distribution.");
            total = checked(total + population.Count);
        }
        if (total > observation.IsolatedPopulation)
            throw new ArgumentException("Candidate population exceeds observed isolation.");
        return counts;
    }

    private static GeneticEcosystemState EvaluateIsolation(GeneticEcosystemState state, ulong tick, IRandomSource random)
    {
        var isolation = state.Isolation!;
        var policy = isolation.Policy;
        var previous = isolation.Counters.ToDictionary(c => c.LineageId, StringComparer.Ordinal);
        var counters = new List<IsolationCounter>();
        var decisions = isolation.Decisions.ToList();
        var habitats = state.Ecology.Ecosystem.Habitats.Select(h => h.Id).ToHashSet(StringComparer.Ordinal);
        var manuallySplit = state.Splits.Where(s => s.Tick == tick).Select(s => s.ParentSpeciesId).ToHashSet(StringComparer.Ordinal);
        var cleared = isolation with { Counters = Array.Empty<IsolationCounter>(), Pending = Array.Empty<IsolationObservation>() };
        var next = state with { Isolation = cleared };
        foreach (var observation in isolation.Pending.OrderBy(o => o.LineageId, StringComparer.Ordinal))
        {
            var parent = next.Ecology.Registry.Lineages.Single(l => l.Identity.Id == observation.LineageId);
            if (parent.ExtinctionTick is not null || manuallySplit.Contains(parent.Identity.SpeciesId)) continue;
            var candidate = ValidateObservation(observation, habitats);
            var available = parent.Populations.ToDictionary(p => p.HabitatId, p => p.Count, StringComparer.Ordinal);
            long total = 0;
            foreach (var count in available.Values) total = checked(total + count);
            if (observation.IsolatedPopulation > total || candidate.Any(p => p.Value > available[p.Key]))
                throw new ArgumentException("Isolation observation exceeds post-transition population.");
            long candidateTotal = 0;
            foreach (var count in candidate.Values) candidateTotal = checked(candidateTotal + count);
            if (observation.Divergence < policy.MinDivergence || observation.IsolatedPopulation < policy.MinPopulation
                || candidateTotal < policy.MinPopulation) continue;
            var streak = previous.TryGetValue(parent.Identity.Id, out var prior) && tick > 0 && prior.LastTick == tick - 1
                ? checked(prior.ConsecutiveTicks + 1) : 1UL;
            if (streak < policy.MinConsecutiveTicks)
            {
                counters.Add(new IsolationCounter(parent.Identity.Id, streak, tick));
                continue;
            }
            var ordinal = next.Ecology.Registry.Lineages.Count(l => l.Identity.ParentLineageId == parent.Identity.Id) + 1;
            var text = parent.Identity.Id.Length.ToString(CultureInfo.InvariantCulture) + ":" + parent.Identity.Id
                + ":" + tick.ToString(CultureInfo.InvariantCulture) + ":" + ordinal.ToString(CultureInfo.InvariantCulture);
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
            var childLineage = "lineage-" + hash;
            var childSpecies = "species-" + hash;
            var request = new SpeciationRequest(parent.Identity.SpeciesId, childSpecies, childLineage,
                Array.AsReadOnly(candidate.Select(p => new SplitPopulation(p.Key, p.Value)).ToArray()));
            next = ApplySplit(next, request, tick, random);
            decisions.Add(new IsolationDecision(tick, parent.Identity.Id, childLineage,
                observation.Divergence, observation.IsolatedPopulation));
        }
        return next with { Isolation = cleared with { Counters = counters.AsReadOnly(), Decisions = decisions.AsReadOnly() } };
    }
}
