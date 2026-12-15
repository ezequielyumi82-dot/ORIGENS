using NUnit.Framework;
using Origens.Abstractions;
using Origens.Core;
using Origens.Persistence;

namespace Origens.UnitTests;

[TestFixture]
public sealed class SimulationRunnerTests
{
    [Test]
    public void SystemsRunInStableOrderAndAdvanceTickOnce()
    {
        var runner = new SimulationRunner<TraceState>(new TraceState(string.Empty), 1,
            new ISimulationSystem<TraceState>[]
            {
                new TraceSystem("zeta", 1), new TraceSystem("beta", 1), new TraceSystem("first", 0)
            });
        var result = runner.Advance();
        Assert.That(result.Trace, Is.EqualTo("first,beta,zeta"));
        Assert.That(runner.Tick, Is.EqualTo(1));
    }

    [Test]
    public void FailedTickRollsBackTickStateAndRandomStream()
    {
        var runner = new SimulationRunner<int>(0, 2, new ISimulationSystem<int>[] { new FailingSystem() });
        var randomBefore = runner.CaptureRandomState();
        Assert.Throws<InvalidOperationException>(() => runner.Advance());
        Assert.That(runner.State, Is.EqualTo(0));
        Assert.That(runner.Tick, Is.EqualTo(0));
        Assert.That(runner.CaptureRandomState(), Is.EqualTo(randomBefore));
    }

    [Test]
    public void DuplicateSystemIdsAreRejected()
    {
        var systems = new ISimulationSystem<int>[] { new ConstantSystem("same"), new ConstantSystem("same") };
        Assert.Throws<ArgumentException>(() => new SimulationRunner<int>(0, 1, systems));
    }

    [Test]
    public void SnapshotCheckpointResumesTheSameNextTick()
    {
        var systems = new ISimulationSystem<ulong>[] { new RandomValueSystem() };
        var uninterrupted = new SimulationRunner<ulong>(0, 99, systems);
        uninterrupted.Advance();
        var bytes = SnapshotSerializer.Serialize(
            "replay-test", uninterrupted.Tick, 99, uninterrupted.RandomAlgorithmId,
            uninterrupted.CaptureRandomState(), uninterrupted.State);
        var snapshot = SnapshotSerializer.Deserialize<ulong>(bytes);
        var resumed = new SimulationRunner<ulong>(
            snapshot.State, snapshot.Seed, systems, snapshot.Tick,
            snapshot.RandomAlgorithmId, snapshot.RandomCheckpoint);

        var expected = uninterrupted.Advance();
        var actual = resumed.Advance();
        Assert.That(actual, Is.EqualTo(expected));
        Assert.That(resumed.Tick, Is.EqualTo(uninterrupted.Tick));
    }

    private sealed class RandomValueSystem : ISimulationSystem<ulong>
    {
        public string Id => "test.random-value";
        public int Order => 0;
        public ulong Step(ulong state, SimulationContext context) => context.Random.NextUInt64();
    }

    private sealed record TraceState(string Trace);

    private sealed class TraceSystem(string id, int order) : ISimulationSystem<TraceState>
    {
        public string Id { get; } = id;
        public int Order { get; } = order;
        public TraceState Step(TraceState state, SimulationContext context)
        {
            _ = context.Tick;
            return state with { Trace = string.IsNullOrEmpty(state.Trace) ? Id : $"{state.Trace},{Id}" };
        }
    }

    private sealed class FailingSystem : ISimulationSystem<int>
    {
        public string Id => "failure";
        public int Order => 0;
        public int Step(int state, SimulationContext context)
        {
            _ = context.Random.NextUInt64();
            throw new InvalidOperationException("expected test failure");
        }
    }

    private sealed class ConstantSystem(string id) : ISimulationSystem<int>
    {
        public string Id { get; } = id;
        public int Order => 0;
        public int Step(int state, SimulationContext context) => state;
    }
}
