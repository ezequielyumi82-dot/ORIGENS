using Origens.Abstractions;
using Origens.Determinism;

namespace Origens.Core;

/// <summary>
/// Runs an explicitly ordered sequence of pure state transformations.
/// Systems must not mutate their input state.
/// </summary>
public sealed class SimulationRunner<TState> where TState : notnull
{
    private readonly IReadOnlyList<ISimulationSystem<TState>> _systems;
    private readonly ICheckpointableRandomSource _random;

    public SimulationRunner(TState initialState, ulong seed, IEnumerable<ISimulationSystem<TState>> systems)
    {
        ArgumentNullException.ThrowIfNull(initialState);
        ArgumentNullException.ThrowIfNull(systems);
        var systemArray = systems.ToArray();

        if (systemArray.Any(system => system is null))
            throw new ArgumentException("The system collection cannot contain null.", nameof(systems));
        if (systemArray.Any(system => string.IsNullOrWhiteSpace(system.Id)))
            throw new ArgumentException("Every system must have a stable, non-empty ID.", nameof(systems));
        if (systemArray.Select(system => system.Id).Distinct(StringComparer.Ordinal).Count() != systemArray.Length)
            throw new ArgumentException("Simulation system IDs must be unique.", nameof(systems));

        _systems = Array.AsReadOnly(systemArray.OrderBy(system => system.Order)
            .ThenBy(system => system.Id, StringComparer.Ordinal).ToArray());
        _random = new DeterministicRandom(seed);
        State = initialState;
    }

    public ulong Tick { get; private set; }
    public TState State { get; private set; }
    public RandomCheckpoint CaptureRandomState() => _random.Capture();

    public TState Advance()
    {
        var checkpoint = _random.Capture();
        var candidate = State;
        try
        {
            var context = new SimulationContext(Tick, _random);
            foreach (var system in _systems)
            {
                candidate = system.Step(candidate, context);
                ArgumentNullException.ThrowIfNull(candidate);
            }

            var nextTick = checked(Tick + 1);
            State = candidate;
            Tick = nextTick;
            return State;
        }
        catch
        {
            _random.Restore(checkpoint);
            throw;
        }
    }
}
