# Multi-Resource Environment v0.1

**Status:** implemented in the experimental JavaScript ecosystem on `integration/dotnet-core-2026-11-16`; remote Node.js CI passed with 78 tests on commit `57b16dc`. The change remains in an open draft PR and is not merged into `main`. This is not the authoritative .NET engine or a scientifically calibrated ecological model.

## Problem and scope

The previous ecosystem contract represented environmental availability with one scalar stock. This increment supports multiple shared resource types, initially water, biomass/food, and nutrients, without changing the population, genetics, lineage, or speciation modules. Resource identifiers remain extensible.

In scope: habitat-local stocks; capacities and regeneration; species-specific per-capita demand; essential-resource limitation; shared proportional allocation; explicit ledgers; deterministic immutable ticks. Out of scope: predation, food webs, energy conversion, resource transport, nutrient cycling, resource production by species, and scientific calibration.

## Contract

Each habitat may use `resourceStocks`, a map from resource ID to `{ stock, maxStock, regeneration, unit }`. All values are finite and non-negative, `maxStock` is positive, and initial stock may not exceed capacity. Regeneration is an amount per tick. Units are descriptive strings; this version does not convert between units. A resource's stock exists once per habitat and is shared by all species there.

Each species may define `resourceDemands`, a map from resource ID to a per-capita amount or `{ perCapita, essential }`. Demand is multiplied by the population at the beginning of the tick. `essential` defaults to true. Every demanded resource must exist in every habitat. Zero-demand entries are allowed. Species with no positive essential demand receive neutral resource satisfaction of 1.

For compatibility, numeric habitat `resources`, `maxResources`, and `regeneration` create a single `biomass` stock; `resourceUnit` preserves the old stock-to-demand scale. A species with only `resourceUse` receives an essential `biomass` demand. These aliases are retained for existing callers and are not the preferred new API.

## Tick order and allocation

1. Copy each initial stock and record the requested regeneration.
2. Add regeneration up to capacity; record overflow as discarded regeneration.
3. Calculate per-species, per-habitat, per-resource demand from initial populations.
4. Aggregate demand by habitat and resource.
5. Compute shared fulfillment `min(1, available / total demand)`, with fulfillment 1 when total demand is zero.
6. Allocate consumption to each demander in proportion to its demand, using the common fulfillment factor. No species receives a private copy of the stock.
7. For each species, set environmental satisfaction to the minimum fulfillment among its positive essential demands. Non-essential demands consume resources but do not limit demographic satisfaction.
8. Update births and deaths using the existing demographic rules, then synchronize genetics and lineages.
9. Return resource balances and species satisfaction in `lastDiagnostics`.

This is a proportional allocation rule, not a claim about actual ecological access. It avoids ordering advantages and is deterministic. Populations do not grow beyond what the existing demographic rules permit; no new mortality coefficient is introduced.

## Resource ledger

For each habitat and resource, diagnostics contain initial stock, requested regeneration, regeneration added, aggregate demand, available amount, consumed amount, final stock, discarded overflow, fulfillment, and unit. The stock-unit balance is:

`initialStock + regeneration = finalStock + consumedStock + discarded`

`consumedStock` is expressed in the stock's units. For the legacy `resourceUnit` scale, diagnostic `consumed` remains in demand units and `consumedStock` converts it to stock units. Regeneration overflow is explicit; there are no hidden stock changes.

## Determinism, immutability, and integration

Resource and species keys are normalized in stable lexical order. Allocation itself uses no random values; the existing seeded generator continues to govern demographic rounding. `step` builds a new state and does not mutate its input. Genetic and lineage updates retain their existing contracts. Speciation partitions population and genes while leaving habitat resource stocks shared and unchanged by the partition operation.

The public APIs remain `createEcosystem`, `step`, `summary`, and `validateEcosystem`. `summary` includes resource stocks and diagnostics. No schema migration is provided for persisted states; callers must recreate state through `createEcosystem` from their existing scalar fields or explicitly map them to `resourceStocks`.

## Validation and limitations

The local Node.js suite covers shared allocation, scarcity, no-demand behavior, regeneration overflow, mass balance, deterministic immutability, and legacy scalar compatibility. These tests verify the implementation contract only. They do not calibrate rates, establish ecological realism, or validate a .NET port. See ADR-013 for the decision and trade-offs.
