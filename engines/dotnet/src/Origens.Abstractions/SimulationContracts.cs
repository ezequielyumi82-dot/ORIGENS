namespace Origens.Abstractions;

public interface IRandomSource
{
    ulong NextUInt64();
    double NextUnit();
}

public readonly record struct RandomCheckpoint(ulong S0, ulong S1, ulong S2, ulong S3);

public interface ICheckpointableRandomSource : IRandomSource
{
    string AlgorithmId { get; }
    RandomCheckpoint Capture();
    void Restore(RandomCheckpoint checkpoint);
}

public sealed record SimulationContext(ulong Tick, IRandomSource Random);

public interface ISimulationSystem<TState> where TState : notnull
{
    string Id { get; }
    int Order { get; }
    TState Step(TState state, SimulationContext context);
}
