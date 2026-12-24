using System.Text.Json;
using NUnit.Framework;
using Origens.Abstractions;
using Origens.Biology;
using Origens.Core;
using Origens.Determinism;
using Origens.Persistence;

namespace Origens.UnitTests;

[TestFixture]
public sealed class LineageHistoryTests
{
    private static EcosystemState Example() => new(
        new[]
        {
            new EcosystemSpecies("a", Array.Empty<ResourceDemand>(), 0, 1, 0),
            new EcosystemSpecies("b", Array.Empty<ResourceDemand>(), 0, 0, 0)
        },
        new[]
        {
            new EcosystemHabitat("north", Array.Empty<ResourceStock>(),
                new[] { new LocalPopulation("a", 3), new LocalPopulation("b", 2) }),
            new EcosystemHabitat("south", Array.Empty<ResourceStock>(),
                new[] { new LocalPopulation("b", 1) })
        });

    private static LineageRegistry Registry(EcosystemState state) =>
        LineageHistory.Create(state, new[]
        {
            new LineageIdentity("la", "a"),
            new LineageIdentity("lb", "b", "la")
        });

    [Test]
    public void ExtinctionIsRecordedOnceAndOtherLineagesSurvive()
    {
        var ecology = Example();
        var registry = Registry(ecology);
        var runner = new SimulationRunner<LineageEcosystemState>(
            new LineageEcosystemState(ecology, registry), 9, new[] { new LineageEcosystemSystem() });
        var next = runner.Advance();
        Assert.That(next.Registry.Tick, Is.EqualTo(1UL));
        Assert.That(next.Registry.Extinctions, Is.EqualTo(new[] { new LineageExtinction("la", "a", 1) }));
        Assert.That(next.Registry.Lineages.Single(r => r.Identity.Id == "lb").ExtinctionTick, Is.Null);
        Assert.That(next.Registry.Lineages.Single(r => r.Identity.Id == "lb").Populations
            .Single(p => p.HabitatId == "south").Count, Is.EqualTo(1));
        Assert.That(registry.Extinctions, Is.Empty);
        Assert.That(runner.Advance().Registry.Extinctions.Count, Is.EqualTo(1));
    }

    [Test]
    public void MissingAndCyclicAncestryAreRejected()
    {
        var ecology = Example();
        Assert.Throws<ArgumentException>(() => LineageHistory.Create(ecology, new[]
        {
            new LineageIdentity("la", "a", "missing"), new LineageIdentity("lb", "b")
        }));
        Assert.Throws<ArgumentException>(() => LineageHistory.Create(ecology, new[]
        {
            new LineageIdentity("la", "a", "lb"), new LineageIdentity("lb", "b", "la")
        }));
    }

    [Test]
    public void StaleRegistryIsRejectedBeforeRandomDraws()
    {
        var ecology = Example();
        var registry = Registry(ecology);
        var random = new DeterministicRandom(4);
        var checkpoint = random.Capture();
        var system = new LineageEcosystemSystem();
        Assert.Throws<ArgumentException>(() => system.Step(
            new LineageEcosystemState(ecology, registry with { Tick = 3 }), new SimulationContext(0, random)));
        Assert.That(random.Capture(), Is.EqualTo(checkpoint));
    }

    [Test]
    public void ExtinctLineageCannotBeReactivated()
    {
        var ecology = Example();
        var registry = Registry(ecology);
        var next = new LineageEcosystemSystem().Step(
            new LineageEcosystemState(ecology, registry), new SimulationContext(0, new DeterministicRandom(1)));
        Assert.Throws<InvalidOperationException>(() => LineageHistory.Advance(next.Registry, next.Ecosystem, ecology, 1));
    }

    [Test]
    public void DuplicateIdentityAndCorruptHistoryAreRejected()
    {
        var ecology = Example();
        Assert.Throws<ArgumentException>(() => LineageHistory.Create(ecology, new[]
        {
            new LineageIdentity("la", "a"), new LineageIdentity("la", "b")
        }));
        var registry = Registry(ecology) with
        {
            Extinctions = new[] { new LineageExtinction("la", "a", 0) }
        };
        Assert.Throws<ArgumentException>(() => LineageHistory.ValidateAgainst(registry, ecology, 0));
    }

    [Test]
    public void InitiallyEmptyLineageHasExplicitHistory()
    {
        var ecology = Example();
        ecology = ecology with { Habitats = new[]
        {
            ecology.Habitats[0] with { Populations = new[] { new LocalPopulation("b", 2) } },
            ecology.Habitats[1]
        } };
        var registry = Registry(ecology);
        Assert.That(registry.Extinctions, Is.EqualTo(new[] { new LineageExtinction("la", "a", 0) }));
        Assert.That(registry.Lineages.Single(r => r.Identity.Id == "la").ExtinctionTick, Is.EqualTo(0UL));
    }

    [Test]
    public void SnapshotRestoresHistoryAndNextTransition()
    {
        var ecology = Example();
        var systems = new[] { new LineageEcosystemSystem() };
        var runner = new SimulationRunner<LineageEcosystemState>(
            new LineageEcosystemState(ecology, Registry(ecology)), 12, systems);
        runner.Advance();
        var bytes = SnapshotSerializer.Serialize("lineage-ecosystem", runner.Tick, 12,
            runner.RandomAlgorithmId, runner.CaptureRandomState(), runner.State);
        var snapshot = SnapshotSerializer.Deserialize<LineageEcosystemState>(bytes);
        var restored = new SimulationRunner<LineageEcosystemState>(snapshot.State, snapshot.Seed, systems,
            snapshot.Tick, snapshot.RandomAlgorithmId, snapshot.RandomCheckpoint);
        Assert.That(JsonSerializer.Serialize(restored.Advance()), Is.EqualTo(JsonSerializer.Serialize(runner.Advance())));
        Assert.That(restored.CaptureRandomState(), Is.EqualTo(runner.CaptureRandomState()));
    }
}
