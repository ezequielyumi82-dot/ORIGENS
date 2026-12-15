using Origens.Abstractions;
using Origens.Biology;
using Origens.Core;
using Origens.Persistence;

if (args.Length > 2)
{
    Console.Error.WriteLine("Usage: Origens.ConsoleApp [seed] [ticks]");
    return 2;
}

var seed = 1337UL;
var ticks = 1000UL;
if (args.Length > 0 && !ulong.TryParse(args[0], out seed))
{
    Console.Error.WriteLine("Seed must be an unsigned integer.");
    return 2;
}
if (args.Length > 1 && (!ulong.TryParse(args[1], out ticks) || ticks > 1_000_000))
{
    Console.Error.WriteLine("Ticks must be an unsigned integer no greater than 1000000.");
    return 2;
}

var runner = new SimulationRunner<DemoState>(
    new DemoState(0, 0), seed, new ISimulationSystem<DemoState>[] { new SampleSystem() });
for (var index = 0UL; index < ticks; index++) runner.Advance();

var resourceResult = MultiResourceEnvironment.AllocateTick(
    new[]
    {
        new ResourceStock("water", 10, 12, 3, "L"),
        new ResourceStock("biomass", 5, 5, 0, "kg")
    },
    new[]
    {
        new ResourceConsumer("demo-consumer", 4, new[]
        {
            new ResourceDemand("water", 1),
            new ResourceDemand("biomass", 0.5)
        })
    });

var snapshot = SnapshotSerializer.Serialize(
    "reconstruction-smoke", runner.Tick, seed, runner.RandomAlgorithmId,
    runner.CaptureRandomState(), runner.State);
Console.WriteLine("ORIGENS .NET 8 — reconstructed kernel smoke run");
Console.WriteLine($"tick={runner.Tick}; sample={runner.State.Sample}");
Console.WriteLine($"resource_satisfaction={resourceResult.SatisfactionByConsumer["demo-consumer"]:F3}");
Console.WriteLine($"snapshot_bytes={snapshot.Length}");
return 0;

internal sealed record DemoState(ulong CompletedTicks, ulong Sample);

internal sealed class SampleSystem : ISimulationSystem<DemoState>
{
    public string Id => "sample.random";
    public int Order => 0;

    public DemoState Step(DemoState state, SimulationContext context) =>
        state with { CompletedTicks = checked(state.CompletedTicks + 1), Sample = context.Random.NextUInt64() };
}
