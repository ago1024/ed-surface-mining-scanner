---
name: system-mining-report
description: Surface-mining report for an Elite Dangerous star system from Spansh — which stations buy Rhino surface-minable commodities (price/demand), which landable bodies have Planetary Mining Locations, and an estimate of which commodities each body yields. Use when the user gives a system name (or id64) and asks where to surface-mine or sell surface minerals/metals.
argument-hint: "<system name>"
---

# System surface-mining report

Argument: a system name (exact spelling, case-insensitive) or a Spansh id64.

## Steps

1. Run the script (stdlib only, no install needed):

   ```
   python -I "${CLAUDE_SKILL_DIR}/scripts/mining_report.py" "<system>"
   ```

   Options: `--min-demand N` (ignore buyers with less demand, default 1), `--json` (raw extracted data for further filtering).
   If the system is not found, the script prints Spansh's closest names — ask the user which one they meant.

2. Present the result to the user:
   - **Selling:** stations buying surface commodities, best prices and demand, pad size, distance from arrival, and how old the market data is (flag data older than ~30 days).
   - **Faction state:** the controlling faction's state changes sell prices per commodity (e.g. Iridium: Boom ×1.80, Expansion ×1.60, Investment ×1.76, Public Holiday ×4.54). The multipliers are a static table (`STATE_PRICE_MULT` in the script, values from https://cdb.sotl.org.uk/effects) and are printed as a table. The `State` column shows the state recorded with the market data, and `now:` the current states from Spansh's faction list. The section *Estimated prices after state changes* recalculates prices where the state changed since the market was recorded, and what a pending state would do. Point out when a top price is stale because its state has ended, and when a pending state will raise prices soon.
   - **Mining:** landable bodies with Planetary Mining Locations (counts are from Spansh scan signals; `?` means no scan since the surface-mining update on 2026-09-01, not zero; older scans cannot show mining locations). Market data from before 2026-09-01 cannot list the new surface commodities either: call such a station's data unusable rather than "not bought here".
   - **Likely commodities:** per body, the chance that a body of its class has a deposit of each commodity, with the best estimated current sell price in the system (preferring stations with ≥ `--sell-min-demand` t demand, default 500), sorted by chance × price. The chances come from an observed sample (`PRESENCE` in the script: 343 bodies in 42 systems, not a random sample; Metal-rich n=9 and Rocky-ice n=5 are small). Say that a body's actual deposits are only known after scanning its mining locations.
   - Close with a short recommendation: which body to mine and where to sell, if anything matches.

## Data notes

- Surface-minable commodities (all found as deposits in the sample): Alexandrite, Diamond, Grandidierite, Helium, Helium-3, Iridium, Low Temperature Diamonds, Monazite, Periclase Dunite, Platinum, Rhodplumsite, Ruby, Sapphire, Serendibite, Thortveitite. Presence by body class:
  - Rocky: Grandidierite 81%, Thortveitite 81%, Periclase Dunite 68%, Helium 66%, Low Temperature Diamonds 54%, Alexandrite 41%, Monazite 32%, Sapphire 32%, Serendibite 31%, Diamond 29%, Ruby 25%
  - High metal content: Platinum 97%, Iridium 77%, Helium 62%, Rhodplumsite 49%, Diamond 21%, Ruby 20%, Sapphire 14%
  - Icy: Helium-3 95%, Low Temperature Diamonds 91%
  - Metal-rich (n=9): Iridium 100%, Platinum 100%, Rhodplumsite 67%, Diamond 44%, Ruby 44%, Sapphire 33%, Helium 22%
  - Rocky-ice (n=5): Low Temperature Diamonds 80%, Diamond 20%, Helium 20%
- Spansh files Iridium and Platinum under Metals; names are matched accent/space-insensitively.
- Spansh endpoints: `GET /api/search/systems?q=<name>` → `results[].id64`; `GET /api/dump/<id64>` → `system.bodies[]` (with `stations`, `signals.signals["$PlanetaryMiningLocation_Name;"]`, `solidComposition`, `materials`) and `system.stations[]` (with `market.commodities[]`: `name`, `category`, `sellPrice`, `demand`).
- Faction states: station `controllingFaction` / `controllingFactionState` (snapshot with the station update), system `factions[]` with `activeStates`, `pendingStates`, `recoveringStates`. `PRICE_STATES` in the script lists the states that are highlighted.
- A demand of 1 means the station effectively does not buy that commodity; use `--min-demand 100` to hide small buyers.
