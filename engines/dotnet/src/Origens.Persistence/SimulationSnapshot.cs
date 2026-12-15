using System.Text.Json;
using Origens.Abstractions;

namespace Origens.Persistence;

public sealed record SimulationSnapshot<TState>(
    int SchemaVersion, string ModelId, ulong Tick, ulong Seed,
    string RandomAlgorithmId, RandomCheckpoint RandomCheckpoint, TState State) where TState : notnull;

public static class SnapshotSerializer
{
    public const int CurrentSchemaVersion = 2;
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static byte[] Serialize<TState>(
        string modelId, ulong tick, ulong seed, string randomAlgorithmId,
        RandomCheckpoint randomCheckpoint, TState state) where TState : notnull
    {
        if (string.IsNullOrWhiteSpace(modelId))
            throw new ArgumentException("Model ID must be non-empty.", nameof(modelId));
        if (string.IsNullOrWhiteSpace(randomAlgorithmId))
            throw new ArgumentException("Random algorithm ID must be non-empty.", nameof(randomAlgorithmId));
        if ((randomCheckpoint.S0 | randomCheckpoint.S1 | randomCheckpoint.S2 | randomCheckpoint.S3) == 0)
            throw new ArgumentException("Random checkpoint cannot be all zero.", nameof(randomCheckpoint));
        ArgumentNullException.ThrowIfNull(state);

        return JsonSerializer.SerializeToUtf8Bytes(
            new SimulationSnapshot<TState>(CurrentSchemaVersion, modelId, tick, seed,
                randomAlgorithmId, randomCheckpoint, state), Options);
    }

    public static SimulationSnapshot<TState> Deserialize<TState>(ReadOnlySpan<byte> utf8Json)
        where TState : notnull
    {
        var snapshot = JsonSerializer.Deserialize<SimulationSnapshot<TState>>(utf8Json, Options)
            ?? throw new InvalidDataException("Snapshot document is empty.");
        if (snapshot.SchemaVersion != CurrentSchemaVersion)
            throw new InvalidDataException(
                $"Unsupported snapshot schema version {snapshot.SchemaVersion}; expected {CurrentSchemaVersion}.");
        if (string.IsNullOrWhiteSpace(snapshot.ModelId))
            throw new InvalidDataException("Snapshot model ID is missing.");
        if (string.IsNullOrWhiteSpace(snapshot.RandomAlgorithmId))
            throw new InvalidDataException("Snapshot random algorithm ID is missing.");
        if ((snapshot.RandomCheckpoint.S0 | snapshot.RandomCheckpoint.S1
                | snapshot.RandomCheckpoint.S2 | snapshot.RandomCheckpoint.S3) == 0)
            throw new InvalidDataException("Snapshot random checkpoint is invalid.");
        ArgumentNullException.ThrowIfNull(snapshot.State);
        return snapshot;
    }
}
