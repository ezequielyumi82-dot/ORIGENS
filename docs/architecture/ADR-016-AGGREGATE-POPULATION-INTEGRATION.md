# ADR-016 — Aggregate population integration

## Status

Accepted for the reconstructed .NET baseline on 2026-12-21.

## Context

The .NET baseline has a deterministic runner and a shared multi-resource allocator. The experimental JavaScript ecosystem also connects resource satisfaction to population transitions. The next increment needs a bounded integration that preserves resource accounting and deterministic replay.

## Decision

Introduce an aggregate population system in Origens.Biology. Allocate resources once per habitat, then compute births and deaths from each local population's satisfaction. Use the simulation context random source and stable ordinal ID ordering. Return new state with per-habitat resource and population diagnostics.

## Consequences

The system can run through the existing runner and snapshot envelope. Rates are heuristic, and the model has no individual organisms. Genetics, lineages, migration and speciation remain outside this increment. Cross-platform replay and numerical parity with JavaScript require separate validation.
