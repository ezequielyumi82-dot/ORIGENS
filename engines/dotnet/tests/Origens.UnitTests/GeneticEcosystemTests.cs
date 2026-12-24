using System.Text.Json;
using NUnit.Framework;
using Origens.Abstractions;
using Origens.Biology;
using Origens.Core;
using Origens.Determinism;
using Origens.Persistence;

namespace Origens.UnitTests;

[TestFixture]
public sealed class GeneticEcosystemTests
{
    private static GeneticEcosystemState Example(double mutation = 0, IReadOnlyList<AlleleFitness>? fitness = null)
    {
        var ecology = new EcosystemState(
            new[] { new EcosystemSpecies("a", Array.Empty<ResourceDemand>(), 0, 0, 0) },
            new[]
            {
                new EcosystemHabitat("north", new[] { new ResourceStock("water", 5, 10, 1, "L") },
                    new[] { new LocalPopulation("a", 6) }),
                new EcosystemHabitat("south", new[] { new ResourceStock("water", 4, 10, 1, "L") },
                    new[] { new LocalPopulation("a", 3) })
            });
        var lineage = LineageHistory.Create(ecology, new[] { new LineageIdentity("la", "a") });
        var pool = new GeneticPool("a", mutation, fitness ?? Array.Empty<AlleleFitness>(), new[]
        {
            new GeneticHabitat("north", 6, new[]
            {
                new GeneticLocus("L", new[] { new AlleleCount("A", 8), new AlleleCount("B", 4) })
            }),
            new GeneticHabitat("south", 3, new[]
            {
                new GeneticLocus("L", new[] { new AlleleCount("A", 2), new AlleleCount("B", 4) })
            })
        });
        return new GeneticEcosystemState(new LineageEcosystemState(ecology, lineage),
            new GeneticRegistry(1, 0, new[] { pool }), Array.Empty<SpeciationRequest>(), Array.Empty<SpeciationRecord>());
    }

    private static SimulationRunner<GeneticEcosystemState> Runner(GeneticEcosystemState state) =>
        new(state, 42, new[] { new GeneticEcosystemSystem() });

    private static GeneticEcosystemState WithSplit(GeneticEcosystemState state) => state with
    {
        PendingSplits = new[]
        {
            new SpeciationRequest("a", "b", "lb", new[] { new SplitPopulation("north", 2), new SplitPopulation("south", 1) })
        }
    };

    [Test]
    public void EvolutionSynchronizesCopiesAndPreservesInput()
    {
        var initial = Example();
        var before = JsonSerializer.Serialize(initial);
        var next = Runner(initial).Advance();
        Assert.That(JsonSerializer.Serialize(initial), Is.EqualTo(before));
        Assert.That(next.Genetics.Tick, Is.EqualTo(1UL));
        foreach (var habitat in next.Genetics.Pools.Single().Habitats)
            Assert.That(habitat.Loci.Single().Alleles.Sum(a => a.Copies), Is.EqualTo(2 * habitat.Population));
        GeneticEcosystemSystem.Validate(next, 1);
    }

    [Test]
    public void SelectionAndMutationOperateOnDeclaredAlleles()
    {
        var fitness = new[] { new AlleleFitness("L", "A", 1), new AlleleFitness("L", "B", 0) };
        var selected = Runner(Example(0, fitness)).Advance().Genetics.Pools.Single();
        Assert.That(selected.Habitats.SelectMany(h => h.Loci.Single().Alleles).Where(a => a.Id == "B")
            .Select(a => a.Copies), Is.All.EqualTo(0L));
        var mutated = Runner(Example(1, fitness)).Advance().Genetics.Pools.Single();
        Assert.That(mutated.Habitats.SelectMany(h => h.Loci.Single().Alleles).Where(a => a.Id == "A")
            .Select(a => a.Copies), Is.All.EqualTo(0L));
    }

    [Test]
    public void SplitConservesEachAllelePopulationAndResources()
    {
        var baseline = Runner(Example()).Advance();
        var split = Runner(WithSplit(Example())).Advance();
        Assert.That(split.PendingSplits, Is.Empty);
        Assert.That(split.Splits.Count, Is.EqualTo(1));
        Assert.That(split.Ecology.Registry.Lineages.Single(l => l.Identity.Id == "lb").Identity.ParentLineageId, Is.EqualTo("la"));
        foreach (var habitat in baseline.Ecology.Ecosystem.Habitats)
        {
            var after = split.Ecology.Ecosystem.Habitats.Single(h => h.Id == habitat.Id);
            Assert.That(after.Stocks, Is.EqualTo(habitat.Stocks));
            Assert.That(after.Populations.Sum(p => p.Count), Is.EqualTo(habitat.Populations.Sum(p => p.Count)));
            var original = baseline.Genetics.Pools.Single().Habitats.Single(h => h.HabitatId == habitat.Id).Loci.Single();
            foreach (var allele in original.Alleles)
            {
                var copies = split.Genetics.Pools.SelectMany(p => p.Habitats).Where(h => h.HabitatId == habitat.Id)
                    .SelectMany(h => h.Loci.Single().Alleles).Where(a => a.Id == allele.Id).Sum(a => a.Copies);
                Assert.That(copies, Is.EqualTo(allele.Copies));
            }
        }
        GeneticEcosystemSystem.Validate(split, 1);
    }

    [Test]
    public void CompleteSplitRecordsParentExtinction()
    {
        var initial = Example() with { PendingSplits = new[]
        {
            new SpeciationRequest("a", "b", "lb", new[] { new SplitPopulation("north", 6), new SplitPopulation("south", 3) })
        } };
        var runner = Runner(initial);
        var next = runner.Advance();
        Assert.That(next.Ecology.Registry.Extinctions, Is.EqualTo(new[] { new LineageExtinction("la", "a", 1) }));
        Assert.That(next.Genetics.Pools.Single(p => p.SpeciesId == "a").Habitats.Select(h => h.Population), Is.All.EqualTo(0L));
        runner.Advance();
    }

    [Test]
    public void InvalidSplitRollsBackRunnerAndRandom()
    {
        var initial = Example() with { PendingSplits = new[]
        {
            new SpeciationRequest("a", "b", "lb", new[] { new SplitPopulation("north", 7) })
        } };
        var runner = Runner(initial);
        var checkpoint = runner.CaptureRandomState();
        Assert.Throws<ArgumentException>(() => runner.Advance());
        Assert.That(runner.Tick, Is.Zero);
        Assert.That(runner.State, Is.SameAs(initial));
        Assert.That(runner.CaptureRandomState(), Is.EqualTo(checkpoint));
    }

    [Test]
    public void CorruptCopiesAndStalePopulationAreRejected()
    {
        var initial = Example();
        var pool = initial.Genetics.Pools.Single();
        var habitat = pool.Habitats[0];
        var bad = initial with { Genetics = initial.Genetics with { Pools = new[]
        {
            pool with { Habitats = new[] { habitat with { Population = 7 }, pool.Habitats[1] } }
        } } };
        Assert.Throws<ArgumentException>(() => Runner(bad).Advance());
        bad = initial with { Genetics = initial.Genetics with { Pools = new[]
        {
            pool with { Habitats = new[] { habitat with { Loci = new[]
            {
                new GeneticLocus("L", new[] { new AlleleCount("A", 1), new AlleleCount("B", 1) })
            } }, pool.Habitats[1] } }
        } } };
        Assert.Throws<ArgumentException>(() => Runner(bad).Advance());
    }

    [Test]
    public void SnapshotWithPendingSplitReplays()
    {
        var initial = WithSplit(Example());
        var runner = Runner(initial);
        var bytes = SnapshotSerializer.Serialize("genetic-ecosystem", runner.Tick, 42,
            runner.RandomAlgorithmId, runner.CaptureRandomState(), runner.State);
        var snapshot = SnapshotSerializer.Deserialize<GeneticEcosystemState>(bytes);
        var restored = new SimulationRunner<GeneticEcosystemState>(snapshot.State, snapshot.Seed,
            new[] { new GeneticEcosystemSystem() }, snapshot.Tick, snapshot.RandomAlgorithmId, snapshot.RandomCheckpoint);
        Assert.That(JsonSerializer.Serialize(restored.Advance()), Is.EqualTo(JsonSerializer.Serialize(runner.Advance())));
        Assert.That(restored.CaptureRandomState(), Is.EqualTo(runner.CaptureRandomState()));
        Assert.That(JsonSerializer.Serialize(restored.Advance()), Is.EqualTo(JsonSerializer.Serialize(runner.Advance())));
    }

    [Test]
    public void InvalidFitnessAndDuplicateChildAreRejected()
    {
        Assert.Throws<ArgumentException>(() => Runner(Example(0, new[] { new AlleleFitness("L", "A", -1) })).Advance());
        var initial = Example() with { PendingSplits = new[]
        {
            new SpeciationRequest("a", "a", "lb", new[] { new SplitPopulation("north", 1) })
        } };
        Assert.Throws<ArgumentException>(() => Runner(initial).Advance());
    }

    [Test]
    public void ExtinctionClearsAllCopies()
    {
        var initial = Example();
        var ecology = initial.Ecology.Ecosystem with
        {
            Species = new[] { initial.Ecology.Ecosystem.Species[0] with { MortalityRate = 1 } }
        };
        initial = initial with { Ecology = new LineageEcosystemState(ecology, initial.Ecology.Registry) };
        var next = Runner(initial).Advance();
        Assert.That(next.Ecology.Registry.Extinctions.Count, Is.EqualTo(1));
        Assert.That(next.Genetics.Pools.Single().Habitats.SelectMany(h => h.Loci)
            .SelectMany(l => l.Alleles).Select(a => a.Copies), Is.All.EqualTo(0L));
    }

    private static GeneticEcosystemState WithMigration(GeneticEcosystemState state) => state with
    {
        PendingMigrations = new[] { new MigrationRequest("a", "north", "south", 2) }
    };

    [Test]
    public void MigrationConservesIndividualsAllelesAndResources()
    {
        var baseline = Runner(Example()).Advance();
        var moved = Runner(WithMigration(Example())).Advance();
        var pool = moved.Genetics.Pools.Single();
        Assert.That(pool.Habitats.Single(h => h.HabitatId == "north").Population, Is.EqualTo(4));
        Assert.That(pool.Habitats.Single(h => h.HabitatId == "south").Population, Is.EqualTo(5));
        Assert.That(moved.Migrations, Is.EqualTo(new[] { new MigrationRecord(1, "a", "north", "south", 2) }));
        Assert.That(moved.PendingMigrations, Is.Empty);
        foreach (var allele in new[] { "A", "B" })
        {
            long Total(GeneticEcosystemState state) => state.Genetics.Pools.Single().Habitats
                .SelectMany(h => h.Loci.Single().Alleles).Where(a => a.Id == allele).Sum(a => a.Copies);
            Assert.That(Total(moved), Is.EqualTo(Total(baseline)));
        }
        foreach (var h in moved.Ecology.Ecosystem.Habitats)
            Assert.That(h.Stocks, Is.EqualTo(baseline.Ecology.Ecosystem.Habitats.Single(x => x.Id == h.Id).Stocks));
        GeneticEcosystemSystem.Validate(moved, 1);
    }

    [Test]
    public void MigrationCanColonizeAnEmptyHabitat()
    {
        var initial = Example();
        var ecology = initial.Ecology.Ecosystem with { Habitats = new[]
        {
            initial.Ecology.Ecosystem.Habitats[0],
            initial.Ecology.Ecosystem.Habitats[1] with { Populations = Array.Empty<LocalPopulation>() }
        } };
        var registry = LineageHistory.Create(ecology, new[] { new LineageIdentity("la", "a") });
        var pool = initial.Genetics.Pools.Single();
        var empty = pool.Habitats[1] with { Population = 0, Loci = new[]
        {
            new GeneticLocus("L", new[] { new AlleleCount("A", 0), new AlleleCount("B", 0) })
        } };
        initial = initial with
        {
            Ecology = new LineageEcosystemState(ecology, registry),
            Genetics = initial.Genetics with { Pools = new[] { pool with { Habitats = new[] { pool.Habitats[0], empty } } } }
        };
        var next = Runner(WithMigration(initial)).Advance();
        Assert.That(next.Genetics.Pools.Single().Habitats.Single(h => h.HabitatId == "south").Population, Is.EqualTo(2));
        GeneticEcosystemSystem.Validate(next, 1);
    }

    [Test]
    public void MigrationPrecedesRequestedSplit()
    {
        var initial = WithMigration(Example()) with { PendingSplits = new[]
        {
            new SpeciationRequest("a", "b", "lb", new[] { new SplitPopulation("south", 5) })
        } };
        var next = Runner(initial).Advance();
        Assert.That(next.Genetics.Pools.Single(p => p.SpeciesId == "b").Habitats
            .Single(h => h.HabitatId == "south").Population, Is.EqualTo(5));
        Assert.That(next.Migrations!.Count, Is.EqualTo(1));
        Assert.That(next.Splits.Count, Is.EqualTo(1));
        GeneticEcosystemSystem.Validate(next, 1);
    }

    [Test]
    public void InvalidMigrationRollsBackRandomAndState()
    {
        var initial = Example() with { PendingMigrations = new[] { new MigrationRequest("a", "north", "south", 7) } };
        var runner = Runner(initial);
        var checkpoint = runner.CaptureRandomState();
        Assert.Throws<ArgumentException>(() => runner.Advance());
        Assert.That(runner.State, Is.SameAs(initial));
        Assert.That(runner.CaptureRandomState(), Is.EqualTo(checkpoint));
    }

    [Test]
    public void PendingMigrationReplaysFromSnapshot()
    {
        var runner = Runner(WithMigration(Example()));
        var bytes = SnapshotSerializer.Serialize("genetic-ecosystem", runner.Tick, 42,
            runner.RandomAlgorithmId, runner.CaptureRandomState(), runner.State);
        var snapshot = SnapshotSerializer.Deserialize<GeneticEcosystemState>(bytes);
        var restored = new SimulationRunner<GeneticEcosystemState>(snapshot.State, snapshot.Seed,
            new[] { new GeneticEcosystemSystem() }, snapshot.Tick, snapshot.RandomAlgorithmId, snapshot.RandomCheckpoint);
        Assert.That(JsonSerializer.Serialize(restored.Advance()), Is.EqualTo(JsonSerializer.Serialize(runner.Advance())));
        Assert.That(restored.CaptureRandomState(), Is.EqualTo(runner.CaptureRandomState()));
    }

    private static IsolationObservation Observation(double divergence = 0.5) =>
        new("la", divergence, 2, new[] { new SplitPopulation("north", 2) });

    private static GeneticEcosystemState WithIsolation(GeneticEcosystemState state,
        ulong minTicks = 2, IsolationObservation? observation = null) => state with
    {
        Isolation = new IsolationState(1, new IsolationPolicy(0.5, 2, minTicks),
            Array.Empty<IsolationCounter>(), observation is null ? Array.Empty<IsolationObservation>() : new[] { observation },
            Array.Empty<IsolationDecision>())
    };

    [Test]
    public void RepeatedQualifiedObservationsCreateDeterministicDescendant()
    {
        var system = new GeneticEcosystemSystem();
        var random = new DeterministicRandom(42);
        var state = WithIsolation(Example(), observation: Observation());
        state = system.Step(state, new SimulationContext(0, random));
        Assert.That(state.Splits, Is.Empty);
        Assert.That(state.Isolation!.Counters.Single().ConsecutiveTicks, Is.EqualTo(1UL));
        state = state with { Isolation = state.Isolation with { Pending = new[] { Observation() } } };
        state = system.Step(state, new SimulationContext(1, random));
        Assert.That(state.Splits.Count, Is.EqualTo(1));
        Assert.That(state.Isolation!.Decisions.Count, Is.EqualTo(1));
        Assert.That(state.Isolation.Decisions[0].ChildLineageId, Is.EqualTo(state.Splits[0].ChildLineageId));
        GeneticEcosystemSystem.Validate(state, 2);

        var replay = new GeneticEcosystemSystem();
        var replayRandom = new DeterministicRandom(42);
        var replayState = WithIsolation(Example(), observation: Observation());
        replayState = replay.Step(replayState, new SimulationContext(0, replayRandom));
        replayState = replay.Step(replayState with
        {
            Isolation = replayState.Isolation! with { Pending = new[] { Observation() } }
        }, new SimulationContext(1, replayRandom));
        Assert.That(JsonSerializer.Serialize(replayState), Is.EqualTo(JsonSerializer.Serialize(state)));
        Assert.That(replayRandom.Capture(), Is.EqualTo(random.Capture()));
    }

    [Test]
    public void MissingOrSubthresholdEvidenceResetsConsecutiveTicks()
    {
        var system = new GeneticEcosystemSystem();
        var random = new DeterministicRandom(42);
        var state = system.Step(WithIsolation(Example(), observation: Observation()), new SimulationContext(0, random));
        state = system.Step(state, new SimulationContext(1, random));
        Assert.That(state.Isolation!.Counters, Is.Empty);
        state = system.Step(state with { Isolation = state.Isolation with { Pending = new[] { Observation() } } },
            new SimulationContext(2, random));
        Assert.That(state.Splits, Is.Empty);
        Assert.That(state.Isolation!.Counters.Single().ConsecutiveTicks, Is.EqualTo(1UL));
        state = system.Step(state with { Isolation = state.Isolation with { Pending = new[] { Observation(0.49) } } },
            new SimulationContext(3, random));
        Assert.That(state.Isolation!.Counters, Is.Empty);
    }

    [Test]
    public void OneTickPolicySplitsOnFirstQualifiedObservation()
    {
        var state = WithIsolation(Example(), 1, Observation());
        var next = Runner(state).Advance();
        Assert.That(next.Splits.Count, Is.EqualTo(1));
        Assert.That(next.Isolation!.Counters, Is.Empty);
    }

    [Test]
    public void InvalidIsolationEvidenceRollsBackTheRunner()
    {
        var state = WithIsolation(Example(), observation: Observation(1.2));
        var runner = Runner(state);
        var checkpoint = runner.CaptureRandomState();
        Assert.Throws<ArgumentException>(() => runner.Advance());
        Assert.That(runner.Tick, Is.Zero);
        Assert.That(runner.State, Is.SameAs(state));
        Assert.That(runner.CaptureRandomState(), Is.EqualTo(checkpoint));
    }

    [Test]
    public void PendingIsolationEvidenceReplaysFromSnapshot()
    {
        var state = WithIsolation(Example(), 1, Observation());
        var runner = Runner(state);
        var bytes = SnapshotSerializer.Serialize("genetic-ecosystem", runner.Tick, 42,
            runner.RandomAlgorithmId, runner.CaptureRandomState(), runner.State);
        var snapshot = SnapshotSerializer.Deserialize<GeneticEcosystemState>(bytes);
        var restored = new SimulationRunner<GeneticEcosystemState>(snapshot.State, snapshot.Seed,
            new[] { new GeneticEcosystemSystem() }, snapshot.Tick, snapshot.RandomAlgorithmId, snapshot.RandomCheckpoint);
        Assert.That(JsonSerializer.Serialize(restored.Advance()), Is.EqualTo(JsonSerializer.Serialize(runner.Advance())));
        Assert.That(restored.CaptureRandomState(), Is.EqualTo(runner.CaptureRandomState()));
    }

    [Test]
    public void PrototypeIsolationDefaultsRemainExplicitlyConfigurable()
    {
        Assert.That(IsolationPolicy.PrototypeDefaults.MinDivergence, Is.EqualTo(0.25));
        Assert.That(IsolationPolicy.PrototypeDefaults.MinPopulation, Is.EqualTo(10));
        Assert.That(IsolationPolicy.PrototypeDefaults.MinConsecutiveTicks, Is.EqualTo(3UL));
        var custom = new IsolationPolicy(0.6, 2, 1);
        var state = Example() with { Isolation = new IsolationState(1, custom,
            Array.Empty<IsolationCounter>(), new[] { Observation(0.6) }, Array.Empty<IsolationDecision>()) };
        var next = Runner(state).Advance();
        Assert.That(next.Splits.Count, Is.EqualTo(1));
    }
}
