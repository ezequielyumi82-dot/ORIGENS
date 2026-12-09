# ADR-013 — Multi-Resource Environment v0.1

- **Status:** Accepted for the experimental JavaScript prototype; implemented and covered by successful remote Node.js CI (78 tests) on commit `57b16dc`. The PR remains open and in draft; no merge is implied.
- **Date:** 2026-12-05

## Context

Multi-Species Ecosystem v0.1 shares one scalar resource stock across species. The roadmap places multiple resources before predation and food webs. A new resource model must preserve deterministic ticks, existing ecological/genetic/lineage contracts, and explicit accounting without giving each species a copy of a habitat's stock.

## Decision

Represent environmental stocks per habitat and resource ID, with stock, capacity, regeneration amount per tick, and descriptive unit. Represent species demand as per-capita resource amounts and an essential flag. Compute all demands from beginning-of-tick populations, aggregate by habitat/resource, and allocate each stock proportionally to demand. A species' resource satisfaction is the minimum fulfillment of its positive essential demands; zero demand is neutral, and non-essential demand consumes stock without reducing satisfaction.

Record requested and added regeneration, capacity overflow, demand, availability, consumption, final stock, and fulfillment. Require the balance `initialStock + regeneration = finalStock + consumedStock + discarded`. Retain legacy scalar fields by mapping them to an essential biomass demand and a single biomass stock.

## Alternatives considered

- **Sequential allocation by species:** rejected because species order would create allocation advantage.
- **Duplicate the stock per species:** rejected because it creates resources.
- **Use a weighted average satisfaction:** rejected for v0.1 because it can hide complete shortage of an essential resource.
- **Replace old API outright:** rejected because existing callers and tests rely on `resources` and `resourceUse`.

## Consequences

### Positive

- Habitats hold one shared stock per resource.
- Specialists and generalists can express different demands.
- Resource limitation and unused demand are explicit and testable.
- Resource accounting exposes regeneration overflow and consumption.
- The schema can add new resource identifiers without redesigning the step API.

### Trade-offs and limits

- Proportional allocation is a computational convention, not a validated ecological law.
- Rates and units are caller-defined and not scientifically calibrated.
- The model has no spatial access, preference, substitution, storage by organisms, trophic transfer, or resource-specific demographic response.
- No persisted-state migration is included; compatibility covers the existing in-memory scalar API.
- The .NET core remains absent from this checkout; no parity claim is made.
