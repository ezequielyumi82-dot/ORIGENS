using System.Text.Json;

namespace Origens.Persistence;

public sealed record SimulationSnapshot<TState>(
    int SchemaVersion, string ModelId, ulong Tick, ulong Seed, TState State) where TState : notnull;

public static class SnapshotSerializer
{
    public const int CurrentSchemaVersion = 1;
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static byte[] Serialize<TState>(string modelId, ulong tick, ulong seed, TState state)
        where TState : notnull
    {
        if (string.IsNullOrWhiteSpace(modelId))
            throw new ArgumentException("Model ID must be non-empty.", nameof(modelId));
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.SerializeToUtf8Bytes(
            new SimulationSnapshot<TState>(CurrentSchemaVersion, modelId, tick, seed, state), Options);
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
        ArgumentNullException.ThrowIfNull(snapshot.State);
        return snapshot;
    }
}
