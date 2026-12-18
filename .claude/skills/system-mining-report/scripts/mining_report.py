"""Surface-mining report for an Elite Dangerous system, using Spansh data.

Usage: python mining_report.py "<system name or id64>" [--min-demand N] [--json]

1. Resolves the system name via Spansh search (exact, case-insensitive match).
2. Downloads the full system dump (bodies, stations, markets).
3. Lists which stations buy the surface-minable commodities (price, demand).
4. Lists landable bodies, the number of Planetary Mining Locations Spansh knows of,
   and the chance (from an observed sample) that each body class has a deposit of each commodity.

Only the standard library is used.
"""
from __future__ import annotations

import argparse
import json
import sys
import unicodedata
import urllib.parse
import urllib.request

API = "https://spansh.co.uk/api"
# Rhino SRV surface mining update (Planetary Mining Locations exist only in scans after this date).
SURFACE_MINING_RELEASE = "2026-09-01"
UA = "ed-surface-mining-report/1.0"

# --- Observed deposit presence by body class ---------------------------------
# "Figure 3-A. Commodity presence by body class": share of sampled bodies with at least one
# recognized deposit of the commodity. Sample: 343 bodies in 42 systems (selected, not random).
# Values: (positive bodies, sampled bodies). Metal-rich (9) and Rocky-ice (5) are small samples.
PRESENCE: dict[str, dict[str, tuple[int, int]]] = {
    "Rocky": {
        "Alexandrite": (63, 155), "Diamond": (45, 155), "Grandidierite": (126, 155), "Helium": (102, 155),
        "Low Temperature Diamonds": (83, 155), "Monazite": (50, 155), "Periclase Dunite": (106, 155),
        "Ruby": (38, 155), "Sapphire": (49, 155), "Serendibite": (48, 155), "Thortveitite": (126, 155),
    },
    "High metal content": {
        "Diamond": (20, 96), "Helium": (59, 96), "Iridium": (74, 96), "Platinum": (93, 96),
        "Rhodplumsite": (47, 96), "Ruby": (19, 96), "Sapphire": (13, 96),
    },
    "Icy": {
        "Helium-3": (74, 78), "Low Temperature Diamonds": (71, 78),
    },
    "Metal-rich": {
        "Diamond": (4, 9), "Helium": (2, 9), "Iridium": (9, 9), "Platinum": (9, 9),
        "Rhodplumsite": (6, 9), "Ruby": (4, 9), "Sapphire": (3, 9),
    },
    "Rocky-ice": {
        "Diamond": (1, 5), "Helium": (1, 5), "Low Temperature Diamonds": (4, 5),
    },
}
CLASS_SAMPLE = {"Rocky": 155, "High metal content": 96, "Icy": 78, "Metal-rich": 9, "Rocky-ice": 5}

# Spansh subType -> body class used in PRESENCE
SUBTYPE_CLASS = {
    "rocky body": "Rocky",
    "high metal content world": "High metal content",
    "icy body": "Icy",
    "metal rich body": "Metal-rich",
    "metal-rich body": "Metal-rich",
    "rocky ice world": "Rocky-ice",
    "rocky ice body": "Rocky-ice",
}

# Every commodity found as a surface deposit in the sample.
SURFACE_COMMODITIES = sorted({c for d in PRESENCE.values() for c in d})


def estimate(body: dict) -> tuple[str | None, list[tuple[str, float, int, int]]]:
    """(body class, [(commodity, probability, positive, sampled)]) from the observed presence table."""
    cls = SUBTYPE_CLASS.get((body.get("subType") or "").lower())
    if cls is None:
        return None, []
    out = [(c, pos / n, pos, n) for c, (pos, n) in PRESENCE[cls].items() if pos > 0]
    return cls, sorted(out, key=lambda e: -e[1])
# ---------------------------------------------------------------------------


def norm(name: str) -> str:
    s = unicodedata.normalize("NFKD", name).encode("ascii", "ignore").decode()
    return "".join(ch for ch in s.lower() if ch.isalnum())


SURFACE_NORM = {norm(c): c for c in SURFACE_COMMODITIES}

# Faction states highlighted in the station table.
PRICE_STATES = ("Boom", "Expansion", "Investment", "Civil Liberty", "Public Holiday", "Pirate Attack")

# --- state price effects -------------------------------------------------------
# Demand-price multiplier per faction state, from https://cdb.sotl.org.uk/effects (static values).
# States not listed: no data (treated as unknown). "None" state = x1.0.
STATE_PRICE_MULT: dict[str, dict[str, float]] = {
    "Alexandrite": {"Blight": 0.36, "Boom": 1.25, "Bust": 0.38, "Civil Liberty": 1.07, "Civil Unrest": 0.9, "Drought": 0.1, "Election": 0.97, "Expansion": 1.0, "Famine": 0.38, "Infrastructure Failure": 0.07, "Investment": 1.07, "Natural Disaster": 0.18, "Outbreak": 0.25, "Pirate Attack": 1.32, "Public Holiday": 2.41, "Terrorism": 0.1, "War": 1.0},
    "Grandidierite": {"Blight": 0.39, "Boom": 1.37, "Bust": 0.42, "Civil Liberty": 1.63, "Civil Unrest": 0.91, "Drought": 0.1, "Election": 1.0, "Expansion": 1.0, "Famine": 0.42, "Infrastructure Failure": 0.08, "Investment": 1.38, "Natural Disaster": 0.2, "Outbreak": 0.25, "Pirate Attack": 1.44, "Public Holiday": 2.0, "Terrorism": 0.1, "War": 1.01},
    "Low Temperature Diamonds": {"Blight": 0.74, "Boom": 1.8, "Bust": 1.0, "Civil Liberty": 0.97, "Civil Unrest": 1.01, "Drought": 1.0, "Election": 0.99, "Expansion": 1.6, "Famine": 0.4, "Infrastructure Failure": 0.55, "Investment": 1.86, "Natural Disaster": 0.89, "Pirate Attack": 1.24, "Public Holiday": 1.7, "Terrorism": 1.05, "War": 1.0},
    "Monazite": {"Boom": 1.8, "Bust": 0.4, "Civil Liberty": 0.56, "Civil Unrest": 0.9, "Drought": 0.1, "Election": 1.4, "Expansion": 2.0, "Famine": 0.12, "Infrastructure Failure": 0.1, "Investment": 3.12, "Natural Disaster": 0.37, "Outbreak": 0.25, "Pirate Attack": 1.06, "Public Holiday": 1.0, "Terrorism": 0.1, "War": 1.0},
    "Platinum": {"Blight": 1.0, "Boom": 3.6, "Bust": 0.95, "Civil Liberty": 1.17, "Civil Unrest": 1.0, "Drought": 1.0, "Election": 1.0, "Expansion": 1.0, "Famine": 0.95, "Infrastructure Failure": 0.09, "Investment": 1.11, "Natural Disaster": 0.91, "Outbreak": 0.95, "Pirate Attack": 1.02, "Public Holiday": 1.0, "Terrorism": 1.02, "War": 1.0},
    "Rhodplumsite": {"Blight": 1.0, "Boom": 1.5, "Bust": 0.5, "Civil Liberty": 1.01, "Civil Unrest": 0.84, "Drought": 0.1, "Election": 1.0, "Expansion": 1.0, "Famine": 0.5, "Infrastructure Failure": 0.1, "Investment": 1.48, "Natural Disaster": 0.24, "Outbreak": 0.25, "Pirate Attack": 1.03, "Public Holiday": 2.97, "Terrorism": 0.1, "War": 1.0},
    "Serendibite": {"Blight": 0.46, "Boom": 1.45, "Bust": 0.3, "Civil Liberty": 1.67, "Civil Unrest": 0.98, "Drought": 0.1, "Election": 1.0, "Expansion": 1.0, "Famine": 0.3, "Infrastructure Failure": 0.08, "Investment": 1.45, "Natural Disaster": 0.15, "Outbreak": 0.25, "Pirate Attack": 1.43, "Public Holiday": 1.0, "Terrorism": 0.1, "War": 1.0},
    "Diamond": {"Blight": 1.0, "Boom": 1.8, "Civil Unrest": 1.61, "Drought": 1.0, "Expansion": 1.6, "Investment": 1.08, "Pirate Attack": 1.25, "Public Holiday": 0.58},
    "Helium": {"Blight": 0.9, "Boom": 1.8, "Civil Liberty": 1.48, "Civil Unrest": 1.01, "Drought": 1.0, "Election": 1.0, "Expansion": 1.6, "Investment": 1.31, "Pirate Attack": 1.24, "Public Holiday": 0.27, "Terrorism": 1.03},
    "Helium-3": {"Blight": 1.0, "Boom": 1.8, "Civil Liberty": 1.82, "Civil Unrest": 1.01, "Drought": 1.0, "Election": 1.0, "Expansion": 1.6, "Investment": 1.95, "Pirate Attack": 1.24, "Public Holiday": 0.31, "Terrorism": 1.03},
    "Iridium": {"Blight": 1.0, "Boom": 1.8, "Civil Liberty": 1.42, "Civil Unrest": 1.02, "Election": 1.0, "Expansion": 1.6, "Infrastructure Failure": 1.0, "Investment": 1.76, "Pirate Attack": 1.29, "Public Holiday": 4.54, "Terrorism": 1.05, "War": 1.0},
    "Periclase Dunite": {"Blight": 1.0, "Boom": 1.8, "Civil Unrest": 1.62, "Drought": 1.0, "Expansion": 1.6, "Investment": 1.08, "Pirate Attack": 1.26, "Public Holiday": 0.58},
    "Ruby": {"Blight": 1.0, "Boom": 1.8, "Civil Unrest": 1.61, "Drought": 1.0, "Expansion": 1.6, "Investment": 1.08, "Pirate Attack": 1.25, "Public Holiday": 0.58},
    "Sapphire": {"Blight": 1.0, "Boom": 1.8, "Civil Unrest": 1.61, "Drought": 1.0, "Expansion": 1.6, "Investment": 1.08, "Pirate Attack": 1.26, "Public Holiday": 0.58},
    "Thortveitite": {"Blight": 1.0, "Boom": 1.8, "Civil Unrest": 1.03, "Drought": 1.0, "Expansion": 1.6, "Investment": 1.73, "Pirate Attack": 1.26, "Public Holiday": 0.35},
}


def price_mult(effects: dict, commodity: str, states: list[str]) -> float | None:
    """Combined demand-price multiplier of several simultaneous states (assumed multiplicative).
    None if any state has no data for this commodity."""
    m = 1.0
    for s in states:
        if s in (None, "", "None"):
            continue
        dp = effects.get(commodity, {}).get(s)
        if dp is None:
            return None
        m *= dp
    return m
# ---------------------------------------------------------------------------


def get(url: str):
    req = urllib.request.Request(url, headers={"User-Agent": UA})
    with urllib.request.urlopen(req, timeout=60) as r:
        return json.load(r)


def resolve(query: str) -> int:
    if query.isdigit():
        return int(query)
    res = get(f"{API}/search/systems?q={urllib.parse.quote(query)}").get("results", [])
    for r in res:
        if r["name"].lower() == query.lower():
            return r["id64"]
    names = ", ".join(r["name"] for r in res[:10]) or "none"
    sys.exit(f"System '{query}' not found on Spansh. Candidates: {names}")


def fmt_t(v: int) -> str:
    return f"{v/1e6:.1f}M" if v >= 1e6 else (f"{v/1e3:.1f}k" if v >= 1e4 else f"{v:,}")


def print_state_effects(effects: dict, cols: list[str], buyers: list[dict]) -> None:
    # 1. multiplier table for states that change the price of any listed commodity
    states = sorted({s for c in cols for s, dp in effects.get(c, {}).items()
                     if dp is not None and abs(dp - 1) >= 0.05})
    print("### State price effects (demand price multiplier, from cdb.sotl.org.uk/effects)\n")
    print("Blank = no data for that state. Effects of several simultaneous states are assumed to multiply.\n")
    print("| Commodity | " + " | ".join(states) + " |")
    print("|---" * (len(states) + 1) + "|")
    for c in cols:
        row = []
        for s in states:
            dp = effects.get(c, {}).get(s)
            row.append("" if dp is None else (f"**x{dp:.2f}**" if dp >= 1.05 else f"x{dp:.2f}"))
        print(f"| {c} | " + " | ".join(row) + " |")
    print()

    # 2. stations whose controlling faction's state changed since the market snapshot / has pending states
    lines = []
    for st in buyers:
        now = st["faction_now"]
        if now is None:
            continue
        then = [st["state_at_update"]]
        active = now["active"] or ["None"]
        changed = sorted(set(then) - {"None"}) != sorted(set(active) - {"None"})
        if not changed and not now["pending"]:
            continue
        parts = []
        for c, (pr, _dm) in st["buys"].items():
            m_then = price_mult(effects, c, then)
            if m_then is None:
                continue
            base = pr / m_then
            txt = f"{c} {pr/1000:.0f}k"
            if changed:
                m_now = price_mult(effects, c, active)
                txt += f" -> now ~{base * m_now / 1000:.0f}k" if m_now is not None else " -> now ?"
            for p in now["pending"]:
                m_p = price_mult(effects, c, [x for x in active if x != "None"] + [p])
                if m_p is not None and abs(m_p * base - pr) / pr >= 0.05:
                    txt += f", if {p} starts ~{base * m_p / 1000:.0f}k"
            parts.append(txt)
        if parts:
            head = f"**{st['name']}** ({st['faction']}): market recorded in {then[0]}, now {'/'.join(active)}"
            if now["pending"]:
                head += f", pending {'/'.join(now['pending'])}"
            lines.append(f"- {head}: " + "; ".join(parts))
    if lines:
        print("### Estimated prices after state changes\n")
        print("Base price = recorded price / multiplier of the recorded state, then x multiplier of the current "
              "(or pending) states. Estimate only; the game also drifts prices with supply and demand.\n")
        print("\n".join(lines))
        print()


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("system")
    ap.add_argument("--min-demand", type=int, default=1)
    ap.add_argument("--sell-min-demand", type=int, default=500,
                    help="prefer stations with at least this demand when suggesting where to sell")
    ap.add_argument("--json", action="store_true", help="print raw extracted data as JSON")
    a = ap.parse_args()

    sysd = get(f"{API}/dump/{resolve(a.system)}")["system"]
    stations = [dict(st, _body=None) for st in sysd.get("stations", [])]
    for b in sysd.get("bodies", []):
        stations += [dict(st, _body=b["name"]) for st in b.get("stations", [])]

    # --- faction states (Boom / Expansion raise commodity prices)
    factions = {}
    for f in sysd.get("factions", []):
        def states(key):
            return [s["state"] for s in f.get(key) or []]
        factions[f["name"]] = {
            "active": states("activeStates") or ([f["state"]] if f.get("state") not in (None, "None") else []),
            "pending": states("pendingStates"),
            "recovering": states("recoveringStates"),
        }

    # --- stations buying surface commodities
    buyers = []
    for st in stations:
        m = st.get("market") or {}
        hits = {}
        for c in m.get("commodities", []):
            key = SURFACE_NORM.get(norm(c["name"]))
            if key and c.get("demand", 0) >= a.min_demand and c.get("sellPrice", 0) > 0:
                hits[key] = (c["sellPrice"], c["demand"])
        if hits:
            fac = st.get("controllingFaction")
            buyers.append({
                "name": st["name"], "type": st.get("type"), "body": st["_body"],
                "faction": fac,
                # state recorded together with the station/market snapshot -> explains the prices shown
                "state_at_update": st.get("controllingFactionState") or "None",
                # current faction states from the system's faction list (may be newer than the market)
                "faction_now": factions.get(fac),
                "pads": st.get("landingPads") or {}, "dist": round(st.get("distanceToArrival") or 0),
                "updated": (m.get("updateTime") or "")[:10], "buys": hits,
            })
    buyers.sort(key=lambda s: -sum(p * d for p, d in s["buys"].values()))

    # --- landable bodies
    bodies = []
    for b in sysd.get("bodies", []):
        if not b.get("isLandable"):
            continue
        sigd = b.get("signals") or {}
        sig = sigd.get("signals") or {}
        locs = sum(v for k, v in sig.items() if "PlanetaryMiningLocation" in k)
        # A scan from before surface mining existed cannot show mining locations -> unknown, not zero.
        if locs == 0 and (sigd.get("updateTime") or "") < SURFACE_MINING_RELEASE:
            sig = {}
        comp = b.get("solidComposition") or {}
        cls, est = estimate(b)
        bodies.append({
            "body_class": cls,
            "name": b["name"], "subType": b.get("subType"), "dist": round(b.get("distanceToArrival") or 0),
            "gravity": round(b.get("gravity") or 0, 2), "temp": round(b.get("surfaceTemperature") or 0),
            "atmosphere": b.get("atmosphereType") or "none", "volcanism": b.get("volcanismType") or "none",
            "composition": {k: round(v, 1) for k, v in comp.items()},
            "mining_locations": locs, "signals_known": bool(sig), "estimate": est,
        })

    # --- estimated current price per station/commodity (removes ended states, applies current ones)
    for st in buyers:
        now = st["faction_now"]
        active = (now["active"] or ["None"]) if now else [st["state_at_update"]]
        st["now"] = {}
        for c, (pr, _dm) in st["buys"].items():
            m_then = price_mult(STATE_PRICE_MULT, c, [st["state_at_update"]])
            m_now = price_mult(STATE_PRICE_MULT, c, active)
            st["now"][c] = round(pr / m_then * m_now) if m_then and m_now else pr

    if a.json:
        print(json.dumps({"system": sysd["name"], "id64": sysd["id64"], "buyers": buyers, "bodies": bodies}, indent=1))
        return

    print(f"# {sysd['name']} (id64 {sysd['id64']})\n")
    print(f"{len(stations)} stations, {len(sysd.get('bodies', []))} bodies, {len(bodies)} landable.\n")

    print("## Stations buying surface-minable commodities\n")
    if not buyers:
        print("No station in this system buys any surface-minable commodity.\n")
    else:
        cols = [c for c in SURFACE_COMMODITIES if any(c in s["buys"] for s in buyers)]
        best = {c: max(s["buys"][c][0] for s in buyers if c in s["buys"]) for c in cols}
        print("Cell = price cr/t / demand t. `*` = best price in system.")
        print("State = controlling faction state when the market was recorded; `now:` = current states from "
              "Spansh's faction list. Boom and Expansion raise prices; when they end, prices drop back.\n")
        print("| Station | Type | Pad | Dist ls | Updated | State | " + " | ".join(cols) + " |")
        print("|---" * (len(cols) + 6) + "|")
        for s in buyers:
            now = s["faction_now"]
            state = s["state_at_update"]
            if now is not None:
                bits = ["/".join(now["active"]) or "None"]
                if now["pending"]:
                    bits.append("pending " + "/".join(now["pending"]))
                if now["recovering"]:
                    bits.append("recovering " + "/".join(now["recovering"]))
                now_txt = ", ".join(bits)
                if now_txt != state:
                    state += f" (now: {now_txt})"
            if any(x in state for x in PRICE_STATES):
                state = f"**{state}**"
            p = s["pads"]
            pad = "L" if p.get("large") else ("M" if p.get("medium") else "S")
            cells = []
            for c in cols:
                if c in s["buys"]:
                    pr, dm = s["buys"][c]
                    cells.append(f"{pr/1000:.0f}k / {fmt_t(dm)}" + ("*" if pr == best[c] else ""))
                else:
                    cells.append("-")
            print(f"| {s['name']} | {s['type']} | {pad} | {s['dist']:,} | {s['updated']} | {state} | "
                  + " | ".join(cells) + " |")
        print()

        print_state_effects(STATE_PRICE_MULT, cols, buyers)

    print("## Landable bodies\n")
    print("Mining locations = Planetary Mining Location signals known to Spansh "
          "(`?` = no scan since the surface-mining update, not zero).\n")
    print("| Body | Type | Dist ls | g | Temp K | Atmosphere | Volcanism | Ice/Rock/Metal % | Mining locations |")
    print("|---|---|---|---|---|---|---|---|---|")
    for b in bodies:
        c = b["composition"]
        crm = f"{c.get('Ice', 0):.0f}/{c.get('Rock', 0):.0f}/{c.get('Metal', 0):.0f}" if c else "?"
        locs = str(b["mining_locations"]) if b["signals_known"] else "?"
        print(f"| {b['name']} | {b['subType']} | {b['dist']:,} | {b['gravity']} | {b['temp']} | "
              f"{b['atmosphere']} | {b['volcanism']} | {crm} | {locs} |")
    print()

    print("## Likely surface commodities per body\n")
    print("Chance = share of sampled bodies of that class with a deposit (343 bodies / 42 systems; "
          "Metal-rich n=9 and Rocky-ice n=5 are small samples). Sell = best *estimated current* price in "
          "this system (state changes since the market snapshot applied), preferring stations with "
          f">= {a.sell_min_demand} t demand. Sorted by chance x price.\n")
    # best estimated current price per commodity, preferring stations with real demand
    best_now = {}
    for c in SURFACE_COMMODITIES:
        offers = [(s["now"][c], s["name"], s["buys"][c][1]) for s in buyers if c in s["now"]]
        big = [o for o in offers if o[2] >= a.sell_min_demand]
        if big or offers:
            best_now[c] = max(big or offers)
    for b in bodies:
        locs = b["mining_locations"] if b["signals_known"] else "?"
        if b["body_class"] is None:
            print(f"- **{b['name']}** ({b['subType']}, {locs} locations): body class not in sample data")
            continue
        parts = []
        for c, p, _pos, _n in sorted(b["estimate"], key=lambda e: -e[1] * best_now.get(e[0], (0,))[0]):
            sell = (f" -> {best_now[c][0]/1000:.0f}k at {best_now[c][1]} ({fmt_t(best_now[c][2])} t)"
                    if c in best_now else " -> not bought here")
            parts.append(f"{c} {p:.0%}{sell}")
        print(f"- **{b['name']}** ({b['body_class']}, {locs} locations): " + "; ".join(parts))


if __name__ == "__main__":
    main()
