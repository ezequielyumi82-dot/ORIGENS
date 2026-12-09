# ADR-014 — Reconstructed .NET core baseline

- **Status:** accepted for a new baseline; original Stage 4 source remains unavailable.
- **Date:** 2026-12-09

## Context

The continuity dossier describes seven .NET 8 projects, but their source files and solution were not present in the repository or the supplied Origens4.zip. That ZIP contains a C++17 synthetic benchmark. The user authorized recreating missing files where necessary so development can continue.

## Decision

Create a minimal .NET 8 solution under engines/dotnet/ using the seven project boundaries named by the dossier. Define explicit contracts for deterministic systems, an Xoshiro256** random stream with checkpoint/restore, transactional tick publication, a shared multi-resource allocation function aligned with the current JavaScript contract, versioned JSON snapshot envelopes, a console smoke runner, and NUnit contract tests.

## Alternatives considered

- Stop until the original Stage 4 package is recovered: rejected for this increment because the user expressly authorized reconstruction.
- Claim that recreated files are the original Stage 4 implementation: rejected because no original source was available for comparison.
- Port the entire JavaScript ecosystem into C# immediately: deferred to avoid silently inventing biological rules or coupling the reconstructed kernel to the experimental browser prototype.

## Consequences

- Restore and Release build passed with 0 warnings and 0 errors, and NUnit passed 12/12 cases on GitHub Actions run 48412369599 (commit bcba9eb). This validates the reconstructed baseline only; it does not prove parity with the missing original Stage 4 package.
- A buildable project structure can be extended in the repository.
- The recreated baseline may differ from the original Stage 4 contracts and requires review before it is treated as authoritative.
- The resource module is a narrow contract-level port, not a calibrated ecological model.
- Save migration, replay compatibility, scientific parameterization, and parity with the JavaScript genetics, lineage, and ecosystem modules remain future work.
