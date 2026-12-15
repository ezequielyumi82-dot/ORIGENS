# .NET Core reconstruction v0.1

**Status:** reconstructed baseline on 2026-12-09; not a recovery of the missing Stage 4 source package.

## Why this exists

The supplied Origens4.zip contains a small C++17 synthetic benchmark (main.cpp, CMakeLists.txt, and a plotting script). It does not contain the seven .NET projects described in the historical continuity dossier. The user authorized recreating missing files where necessary. This document records the scope and assumptions of that reconstruction.

## Scope

The solution in engines/dotnet/ORIGENS.sln establishes the seven project boundaries named by the dossier: Abstractions, Determinism, Core, Biology, Persistence, ConsoleApp, and UnitTests.

It provides stable simulation-system ordering, a deterministic Xoshiro256** random source seeded with SplitMix64, tick rollback of the random stream on a failed step, a shared multi-resource allocation contract, replayable versioned JSON snapshots with RNG checkpoints, a headless technical smoke runner, and NUnit tests for those contracts.

The biological module is a narrow C# implementation of the already documented Multi-Resource Environment v0.1 contract. It does not add predator-prey behavior, food webs, resource transport, nutrient cycles, or demographic calibration.

## Compatibility and assumptions

This solution is a new, minimal baseline informed by the repository's current architecture and the project names in the dossier. It is not asserted to be source-compatible, behavior-compatible, or API-compatible with the unavailable Stage 4 package. The prototype web, JavaScript modules, and geological baseline remain separate and unchanged.

The step runner requires systems to be pure state transformations and orders them by explicit integer order, then stable ordinal ID. It rolls back its own random checkpoint and published state if a system throws. It cannot undo mutations made by a system that violates the purity contract.

Snapshot schema version 2 stores the current random algorithm ID and four-word checkpoint with the model state, tick, and seed. Version 1 has no migration path; no released .NET snapshots existed when the schema advanced. The runner checks the algorithm ID before restoring a checkpoint. Random stream reproducibility is guaranteed only for this implementation/version; cross-platform replay and long-term RNG compatibility still need validation. Resource units are labels only; the module does not convert incompatible units or claim ecological calibration.

## Validation plan

The local environment has no .NET SDK, so local build/test results are unavailable. GitHub Actions run 49615354540 on commit d8327a6 completed restore and Release build with 0 warnings and 0 errors, then passed all 13 NUnit cases. The tests include restoring a snapshot and verifying the next tick matches uninterrupted execution. This validates the reconstructed baseline on that runner; it does not establish compatibility with the unavailable original Stage 4 source.
