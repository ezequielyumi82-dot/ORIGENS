# ADR-015 — Deterministic snapshot checkpoints

- **Status:** accepted for the reconstructed .NET baseline.
- **Date:** 2026-12-15

## Context

Snapshot schema version 1 stored the simulation seed and model state but omitted the current pseudo-random generator state. Reconstructing a runner from only the seed restarted the random stream, so subsequent ticks could diverge from an uninterrupted run.

## Decision

Snapshot schema version 2 stores the random algorithm ID and its checkpoint state with the model ID, tick, seed, and simulation state. The runner can initialize from a tick and checkpoint and rejects checkpoints whose declared algorithm ID differs from its implementation. The serializer rejects empty algorithm IDs and all-zero checkpoints.

## Consequences

- A state that obeys the runner's immutability contract can resume the same RNG stream with the same implementation and algorithm version.
- Version 1 snapshots are rejected; no released .NET snapshots existed when schema version 2 was introduced, and no migration is provided.
- This does not guarantee cross-platform replay, compatibility across future RNG versions, or serialization compatibility for every domain state. Those remain separate validation tasks.
