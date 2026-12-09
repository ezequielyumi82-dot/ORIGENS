using NUnit.Framework;
using Origens.Abstractions;
using Origens.Core;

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
