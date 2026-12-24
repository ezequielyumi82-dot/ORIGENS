using System.Text.Json;
using NUnit.Framework;
using Origens.Abstractions;
using Origens.Biology;
using Origens.Core;
using Origens.Determinism;
using Origens.Persistence;

namespace Origens.UnitTests;

[TestFixture]
public sealed class EcosystemPopulationSystemTests
{
    private static EcosystemState Example(bool reverse = false)
    {
        var species = new[]
        {
            new EcosystemSpecies("a", new[] { new ResourceDemand("water", 1) }, 1, 0, 0),
            new EcosystemSpecies("b", new[] { new ResourceDemand("water", 1) }, 1, 0, 0)
        };
        var populations = new[] { new LocalPopulation("a", 4), new LocalPopulation("b", 4) };
        var habitats = new[]
        {
            new EcosystemHabitat("dry", new[] { new ResourceStock("water", 4, 10, 0, "L") }, populations),
            new EcosystemHabitat("wet", new[] { new ResourceStock("water", 8, 10, 0, "L") }, populations)
        };
        return new EcosystemState(reverse ? species.Reverse().ToArray() : species,
            reverse ? habitats.Reverse().Select(h => h with { Populations = h.Populations.Reverse().ToArray() }).ToArray() : habitats);
    }

    [Test]
    public void SharedStockLimitsBirthsIndependentlyInEachHabitat()
    {
        var state = Example();
        var next = new EcosystemPopulationSystem().Step(state, new SimulationContext(0, new DeterministicRandom(1)));
        var dry = next.LastDiagnostics!.Single(d => d.HabitatId == "dry");
        var wet = next.LastDiagnostics!.Single(d => d.HabitatId == "wet");
        Assert.That(dry.Resources["water"].TotalDemand, Is.EqualTo(8));
        Assert.That(dry.Resources["water"].Consumed, Is.EqualTo(4));
        Assert.That(dry.Populations.Select(p => p.Satisfaction), Is.All.EqualTo(0.5));
        Assert.That(dry.Populations.Select(p => p.Births), Is.All.EqualTo(2L));
        Assert.That(wet.Populations.Select(p => p.Births), Is.All.EqualTo(4L));
        Assert.That(state.Habitats[0].Stocks[0].Stock, Is.EqualTo(4));
        Assert.That(state.Habitats[0].Populations[0].Count, Is.EqualTo(4));
        Assert.That(next.Habitats.Single(h => h.Id == "dry").Populations[0].Count, Is.EqualTo(6));
    }

    [Test]
    public void ShortageMortalityIsCappedAtExistingPopulation()
    {
        var species = new EcosystemSpecies("a", new[] { new ResourceDemand("water", 1) }, 1, 1, 1);
        var state = new EcosystemState(new[] { species }, new[]
        {
            new EcosystemHabitat("dry", new[] { new ResourceStock("water", 0, 10, 0, "L") },
                new[] { new LocalPopulation("a", 3), })
        });
        var next = new EcosystemPopulationSystem().Step(state, new SimulationContext(7, new DeterministicRandom(1)));
        var transition = next.LastDiagnostics![0].Populations[0];
        Assert.That(transition.Births, Is.Zero);
        Assert.That(transition.Deaths, Is.EqualTo(3));
        Assert.That(transition.Final, Is.Zero);
        Assert.That(next.LastDiagnostics![0].Tick, Is.EqualTo(7));
    }

    [Test]
    public void OrderingOfInputsDoesNotChangeResultsOrRandomCheckpoint()
    {
        var system = new EcosystemPopulationSystem();
        var first = new DeterministicRandom(42);
        var second = new DeterministicRandom(42);
        var a = system.Step(Example(), new SimulationContext(0, first));
        var b = system.Step(Example(true), new SimulationContext(0, second));
        Assert.That(JsonSerializer.Serialize(a), Is.EqualTo(JsonSerializer.Serialize(b)));
        Assert.That(first.Capture(), Is.EqualTo(second.Capture()));
    }

    [Test]
    public void InvalidLaterHabitatDoesNotConsumeRandomness()
    {
        var state = Example();
        var invalid = state.Habitats[1] with { Populations = new[] { new LocalPopulation("missing", 1) } };
        state = state with { Habitats = new[] { state.Habitats[0], invalid } };
        var random = new DeterministicRandom(2);
        var checkpoint = random.Capture();
        Assert.Throws<ArgumentException>(() => new EcosystemPopulationSystem().Step(state, new SimulationContext(0, random)));
        Assert.That(random.Capture(), Is.EqualTo(checkpoint));
    }

    [Test]
    public void ZeroPopulationDoesNotDrawOrReproduce()
    {
        var state = Example();
        state = state with { Habitats = new[] { state.Habitats[0] with
            { Populations = new[] { new LocalPopulation("a", 0) } } } };
        var random = new DeterministicRandom(2);
        var checkpoint = random.Capture();
        var next = new EcosystemPopulationSystem().Step(state, new SimulationContext(0, random));
        Assert.That(next.LastDiagnostics![0].Populations[0].Final, Is.Zero);
        Assert.That(random.Capture(), Is.EqualTo(checkpoint));
    }

    [Test]
    public void SnapshotReplayMatchesContinuousEcosystem()
    {
        var systems = new[] { new EcosystemPopulationSystem() };
        var runner = new SimulationRunner<EcosystemState>(Example(), 19, systems);
        runner.Advance();
        var bytes = SnapshotSerializer.Serialize("ecosystem", runner.Tick, 19,
            runner.RandomAlgorithmId, runner.CaptureRandomState(), runner.State);
        var snapshot = SnapshotSerializer.Deserialize<EcosystemState>(bytes);
        var restored = new SimulationRunner<EcosystemState>(snapshot.State, snapshot.Seed, systems,
            snapshot.Tick, snapshot.RandomAlgorithmId, snapshot.RandomCheckpoint);
        Assert.That(JsonSerializer.Serialize(restored.Advance()), Is.EqualTo(JsonSerializer.Serialize(runner.Advance())));
        Assert.That(restored.CaptureRandomState(), Is.EqualTo(runner.CaptureRandomState()));
    }

    [Test]
    public void InvalidRatesAndDuplicatePopulationsAreRejected()
    {
        var state = Example();
        var invalidRate = state with { Species = new[] { state.Species[0] with { ReproductionRate = double.NaN } } };
        Assert.Throws<ArgumentOutOfRangeException>(() => new EcosystemPopulationSystem()
            .Step(invalidRate, new SimulationContext(0, new DeterministicRandom(1))));
        var duplicate = state with { Habitats = new[] { state.Habitats[0] with
            { Populations = new[] { new LocalPopulation("a", 1), new LocalPopulation("a", 2) } } } };
        Assert.Throws<ArgumentException>(() => new EcosystemPopulationSystem()
            .Step(duplicate, new SimulationContext(0, new DeterministicRandom(1))));
    }
}
