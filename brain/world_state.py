"""FarmGuard Stardew Brain - Real Stardew Valley state schema & Stage 3 validator."""

from __future__ import annotations

import math
from typing import Any, Dict, List, Optional, Tuple

ALLOWED_ACTIONS = (
    "none",
    "water_crops",
    "harvest_crops",
    "plant_crops",
    "deposit_items",
    "clear_debris",
    "tend_animals",
    "collect_machines",
    "update_whitelist",
    "buy_seeds",
    "set_autonomy",
    "set_follow_mode",
    "forage_area",
    "start_fishing",
    "confess_fishing_cheat",
    "mine_escort",
    "follow_player",
    "stop_task",
    "move_to",
)


def _norm(s: Optional[str]) -> str:
    return (s or "").strip().lower()


def _matches_crop(plot: Dict[str, Any], crop_query: Optional[str]) -> bool:
    if not crop_query:
        return True
    q = _norm(crop_query)
    if q in ("all", "any", "全部", "所有", "全部作物", "所有作物", "农田", "地"):
        return True
    candidates = [
        _norm(str(plot.get("crop_name", ""))),
        _norm(str(plot.get("display_name", ""))),
        _norm(str(plot.get("crop_id", ""))),
    ]
    return any(q == c or (q and c and (q in c or c in q)) for c in candidates if c)


def _matches_item(item_name: str, query: Optional[str]) -> bool:
    if not query:
        return True
    q = _norm(query)
    if q in ("all", "any", "全部", "所有", "全部物品", "东西"):
        return True
    it = _norm(item_name)
    return q == it or (q and it and (q in it or it in q))


def _sort_nearest(start: Tuple[int, int], tiles: List[Tuple[int, int]]) -> List[List[int]]:
    """Greedy nearest-neighbor ordering so the companion walks efficiently without zigzagging."""
    remaining = list(tiles)
    ordered: List[List[int]] = []
    cur = start
    while remaining:
        best_idx = min(
            range(len(remaining)),
            key=lambda i: abs(remaining[i][0] - cur[0]) + abs(remaining[i][1] - cur[1]),
        )
        nxt = remaining.pop(best_idx)
        ordered.append([nxt[0], nxt[1]])
        cur = nxt
    return ordered


def build_compact_llm_context(state: Dict[str, Any]) -> Dict[str, Any]:
    """Build a compact structured snapshot for Stage 1 -> Stage 2 without bloating tokens."""
    plots = state.get("plots") or []
    by_crop: Dict[str, Dict[str, Any]] = {}
    unwatered_total = 0
    mature_total = 0

    for p in plots:
        key = str(p.get("display_name") or p.get("crop_name") or "Unknown")
        entry = by_crop.setdefault(
            key,
            {
                "crop_name": str(p.get("crop_name") or key),
                "display_name": str(p.get("display_name") or key),
                "total": 0,
                "unwatered": 0,
                "mature": 0,
            },
        )
        entry["total"] += 1
        if not p.get("watered", False):
            entry["unwatered"] += 1
            unwatered_total += 1
        if p.get("mature", False):
            entry["mature"] += 1
            mature_total += 1

    chests_compact = []
    for c in (state.get("chests") or [])[:10]:
        chests_compact.append(
            {
                "id": c.get("id"),
                "tile": [c.get("x"), c.get("y")],
                "free_slots": c.get("free_slots", 0),
                "items": c.get("items") or {},
            }
        )

    debris = state.get("debris") or []
    debris_counts = {"weeds": 0, "twigs": 0, "stones": 0}
    for d in debris:
        k = str(d.get("kind", "")).lower()
        if k in debris_counts:
            debris_counts[k] += 1

    return {
        "day": state.get("day", 1),
        "season": state.get("season", "spring"),
        "year": state.get("year", 1),
        "time_str": state.get("time_str", "06:00"),
        "weather": state.get("weather", "Sunny"),
        "player_name": state.get("player_name", "Farmer"),
        "player_location": state.get("location", "Farm"),
        "player_tile": state.get("player_tile", [0, 0]),
        "player_energy": state.get("player_energy", 270),
        "player_money": state.get("player_money", 500),
        "companion_name": state.get("companion_name", "大肥鱼"),
        "companion_location": state.get("companion_location", "Farm"),
        "companion_tile": state.get("companion_tile", [0, 0]),
        "companion_busy": bool(state.get("companion_busy", False)),
        "companion_current_task": state.get("companion_current_task", "idle"),
        "auto_work_enabled": bool(state.get("auto_work_enabled", True)),
        "follow_across_maps": bool(state.get("follow_across_maps", False)),
        "forage_count_here": int(state.get("forage_count_here", 0)),
        "can_fish_here": bool(state.get("can_fish_here", False)),
        "fishing_state": state.get("fishing_state") or {},
        "mine_state": state.get("mine_state") or {},
        "companion_bag": state.get("companion_bag") or {},
        "farm_crops_summary": {
            "total_crops": len(plots),
            "unwatered_count": unwatered_total,
            "mature_count": mature_total,
            "by_crop": by_crop,
        },
        "farm_debris_summary": {
            "total_debris": len(debris),
            **debris_counts,
        },
        "animals": state.get("animals") or {},
        "machines": state.get("machines") or {},
        "machine_whitelist": state.get("machine_whitelist") or {},
        "calendar_brief": state.get("calendar_brief") or {},
        "pierre_shop": state.get("pierre_shop") or {},
        "available_seeds": state.get("available_seeds") or [],
        "chests": chests_compact,
        "quests": (state.get("quests") or [])[:8],
        "recent_chat": (state.get("recent_chat") or [])[-8:],
    }


def _collect_known_entities(state: Dict[str, Any]) -> Tuple[set[str], set[str]]:
    known_items: set[str] = set()
    known_crops: set[str] = set()

    for k in (state.get("companion_bag") or {}).keys():
        known_items.add(_norm(str(k)))
    for c in state.get("chests") or []:
        for k in (c.get("items") or {}).keys():
            known_items.add(_norm(str(k)))
    for k in (state.get("player_inventory") or {}).keys():
        known_items.add(_norm(str(k)))
    for p in state.get("plots") or []:
        cn = _norm(str(p.get("crop_name", "")))
        dn = _norm(str(p.get("display_name", "")))
        if cn:
            known_crops.add(cn)
            known_items.add(cn)
        if dn:
            known_crops.add(dn)
            known_items.add(dn)

    return known_items, known_crops


def validate_and_resolve(
    state: Dict[str, Any],
    plan: Dict[str, Any],
) -> Tuple[bool, List[str], Dict[str, Any]]:
    """
    Stage 3 deterministic validator against live Stardew Valley state.
    Returns (ok, reasons, resolved_action_for_mod).
    """
    reasons: List[str] = []
    action = plan.get("action")
    if not isinstance(action, dict):
        return False, ["Malformed action: expected a JSON object"], {"type": "none"}

    act_type = str(action.get("type", "none")).strip()
    if act_type not in ALLOWED_ACTIONS:
        reasons.append(f"Unsupported action type '{act_type}'")
        return False, reasons, {"type": "none"}

    # Validate claimed items against actual world ledger (blocks hallucinated diamonds/swords)
    claimed_items = plan.get("claimed_items") or []
    if not isinstance(claimed_items, list):
        reasons.append("Malformed claimed_items: expected list of strings")
        claimed_items = []
    known_items, _known_crops = _collect_known_entities(state)
    for it in claimed_items:
        if not isinstance(it, str):
            reasons.append(f"Malformed claimed item '{it!r}'")
            continue
        nit = _norm(it)
        if nit and not any(nit == k or nit in k or k in nit for k in known_items):
            reasons.append(f"Claimed item '{it}' does not exist in companion bag, chests, or farm crops")

    plots = state.get("plots") or []
    chests = state.get("chests") or []
    comp_tile_raw = state.get("companion_tile") or [64, 15]
    comp_tile = (int(comp_tile_raw[0]), int(comp_tile_raw[1]))

    if act_type == "none":
        return (len(reasons) == 0), reasons, {"type": "none"}

    if act_type == "follow_player":
        return (len(reasons) == 0), reasons, {"type": "follow_player"}

    if act_type == "stop_task":
        return (len(reasons) == 0), reasons, {"type": "stop_task"}

    if act_type == "set_autonomy":
        enabled_raw = action.get("enabled")
        if not isinstance(enabled_raw, bool):
            reasons.append("set_autonomy requires boolean 'enabled' (true or false)")
            return False, reasons, {"type": "none"}
        return (len(reasons) == 0), reasons, {"type": "set_autonomy", "enabled": enabled_raw}

    if act_type == "set_follow_mode":
        enabled_raw = action.get("enabled")
        if not isinstance(enabled_raw, bool):
            reasons.append("set_follow_mode requires boolean 'enabled' (true or false)")
            return False, reasons, {"type": "none"}
        return (len(reasons) == 0), reasons, {"type": "set_follow_mode", "enabled": enabled_raw}

    if act_type == "forage_area":
        loc = str(state.get("location", "Farm"))
        forage_cnt = int(state.get("forage_count_here", 0))
        if loc == "Farm":
            reasons.append("Player is currently on the Farm; use clear_debris on Farm or go to Town/Beach/Forest/Mountain to forage")
            return False, reasons, {"type": "none"}
        if forage_cnt <= 0:
            reasons.append(f"No forageable items, berry bushes, or unchecked trash cans found in '{loc}' right now")
            return False, reasons, {"type": "none"}
        return (len(reasons) == 0), reasons, {"type": "forage_area"}

    if act_type == "start_fishing":
        if not bool(state.get("can_fish_here", False)):
            loc = str(state.get("location", ""))
            reasons.append(f"No fishable water spot found nearby in '{loc}'")
            return False, reasons, {"type": "none"}
        return (len(reasons) == 0), reasons, {"type": "start_fishing"}

    if act_type == "confess_fishing_cheat":
        return (len(reasons) == 0), reasons, {"type": "confess_fishing_cheat"}

    if act_type == "mine_escort":
        mine_state = state.get("mine_state") or {}
        if not bool(mine_state.get("in_mine", False)):
            reasons.append("Player is not currently inside the Mines or Skull Cavern")
            return False, reasons, {"type": "none"}
        return (len(reasons) == 0), reasons, {"type": "mine_escort"}

    if act_type == "plant_crops":
        seeds = state.get("available_seeds") or []
        if not seeds:
            reasons.append("No seeds available in companion bag, Farm chests, or player inventory")
            return False, reasons, {"type": "none"}

        seed_query = str(action.get("item") or action.get("crop") or "").strip()
        q_low = _norm(seed_query)
        matched = None
        if not q_low or q_low in ("any", "all", "全部", "种子"):
            matched = seeds[0]
        else:
            for s in seeds:
                cid = _norm(str(s.get("id", "")))
                cname = _norm(str(s.get("name", "")))
                cdisp = _norm(str(s.get("display_name", "")))
                base = cdisp.replace("种子", "").strip()
                if q_low in (cid, cname, cdisp) or (q_low in cdisp or q_low in cname or (base and base in q_low)):
                    matched = s
                    break

        if matched is None:
            avail = [f"{s.get('display_name') or s.get('name')}({s.get('count')})" for s in seeds[:8]]
            reasons.append(f"No matching seeds for '{seed_query}'. Available seeds: {', '.join(avail)}")
            return False, reasons, {"type": "none"}

        avail_cnt = int(matched.get("count", 0))
        req_qty_raw = action.get("qty") or action.get("max_count")
        try:
            qty = int(req_qty_raw) if req_qty_raw is not None else min(avail_cnt, 20)
        except (TypeError, ValueError):
            qty = min(avail_cnt, 20)
        qty = max(1, min(60, avail_cnt, qty))

        area = action.get("area")
        area_str = str(area).strip() if isinstance(area, str) else None
        use_fert = action.get("use_fertilizer")
        if use_fert is not None and not isinstance(use_fert, bool):
            use_fert = True

        return (
            len(reasons) == 0,
            reasons,
            {
                "type": "plant_crops",
                "item": str(matched.get("display_name") or matched.get("name")),
                "qty": qty,
                "area": area_str,
                "use_fertilizer": True if use_fert is None else use_fert,
            },
        )

    if act_type == "tend_animals":
        animals = state.get("animals") or {}
        total_animals = int(animals.get("total_animals", 0))
        ground_drops = int(animals.get("ground_drops", 0))
        empty_troughs = int(animals.get("empty_troughs", 0))
        if total_animals == 0 and ground_drops == 0 and empty_troughs == 0:
            reasons.append("No farm animals, animal drops, or troughs found on the Farm")
            return False, reasons, {"type": "none"}
        return (len(reasons) == 0), reasons, {"type": "tend_animals"}

    if act_type == "collect_machines":
        machines = state.get("machines") or {}
        ready = int(machines.get("ready_count", 0))
        idle = int(machines.get("idle_count", 0))
        refill = action.get("refill")
        if refill is not None and not isinstance(refill, bool):
            reasons.append("collect_machines.refill must be a boolean or null")
            refill = None
        if ready == 0 and (idle == 0 or refill is False):
            reasons.append("No ready machine outputs or idle machines to process right now")
            return False, reasons, {"type": "none"}
        return (len(reasons) == 0), reasons, {"type": "collect_machines", "refill": refill}

    if act_type == "update_whitelist":
        op = _norm(action.get("operation"))
        valid_ops = ("add", "remove", "allow_high_quality", "skip_high_quality", "reset")
        if op not in valid_ops:
            reasons.append(f"update_whitelist.operation must be one of {valid_ops}")
            return False, reasons, {"type": "none"}
        item_name = str(action.get("item") or "").strip()
        if op in ("add", "remove") and not item_name:
            reasons.append(f"update_whitelist operation '{op}' requires an item name")
            return False, reasons, {"type": "none"}
        return (len(reasons) == 0), reasons, {"type": "update_whitelist", "operation": op, "item": item_name}

    if act_type == "buy_seeds":
        shop = state.get("pierre_shop") or {}
        if not shop.get("open_now", False):
            reasons.append(f"Pierre's General Store is closed right now: {shop.get('status_reason', 'closed')}")
            return False, reasons, {"type": "none"}

        item_query = str(action.get("item") or "").strip()
        if not item_query:
            reasons.append("buy_seeds requires a seed item name")
            return False, reasons, {"type": "none"}

        try:
            qty = int(action.get("qty") or 1)
        except (TypeError, ValueError):
            reasons.append("buy_seeds.qty must be an integer")
            return False, reasons, {"type": "none"}
        if qty <= 0 or qty > 200:
            reasons.append("buy_seeds.qty must be between 1 and 200")
            return False, reasons, {"type": "none"}

        catalog = shop.get("catalog") or []
        q_low = _norm(item_query)
        matched = None
        for entry in catalog:
            cand_id = _norm(str(entry.get("id", "")))
            cand_name = _norm(str(entry.get("name", "")))
            cand_disp = _norm(str(entry.get("display_name", "")))
            base_disp = cand_disp.replace("种子", "").strip()
            if q_low in (cand_id, cand_name, cand_disp) or (
                q_low and (q_low in cand_disp or q_low in cand_name or (base_disp and base_disp in q_low))
            ):
                matched = entry
                break

        if matched is None:
            avail = [str(e.get("display_name") or e.get("name")) for e in catalog[:10]]
            reasons.append(f"Pierre does not sell '{item_query}' this season. Available: {', '.join(avail)}")
            return False, reasons, {"type": "none"}

        price = int(matched.get("price", 0))
        total_cost = price * qty
        player_money = int(state.get("player_money", 0))
        if player_money < total_cost:
            reasons.append(
                f"Insufficient gold: {qty}x {matched.get('display_name')} costs {total_cost}g, player only has {player_money}g"
            )
            return False, reasons, {"type": "none"}

        return (
            len(reasons) == 0,
            reasons,
            {
                "type": "buy_seeds",
                "item": str(matched.get("display_name") or matched.get("name")),
                "qty": qty,
            },
        )

    if act_type == "clear_debris":
        kind_raw = _norm(action.get("kind")) or "all"
        kind_map = {
            "all": "all",
            "any": "all",
            "全部": "all",
            "开荒": "all",
            "杂物": "all",
            "weeds": "weeds",
            "weed": "weeds",
            "草": "weeds",
            "杂草": "weeds",
            "twigs": "twigs",
            "twig": "twigs",
            "wood": "twigs",
            "树枝": "twigs",
            "木头": "twigs",
            "stones": "stones",
            "stone": "stones",
            "石头": "stones",
        }
        kind = kind_map.get(kind_raw)
        if kind is None:
            reasons.append(f"Unsupported debris kind '{kind_raw}'. Use all|weeds|twigs|stones")
            return False, reasons, {"type": "none"}

        max_count_raw = action.get("max_count")
        max_count = 20
        if max_count_raw is not None:
            try:
                max_count = max(1, min(80, int(max_count_raw)))
            except (TypeError, ValueError):
                reasons.append("clear_debris.max_count must be an integer")

        debris_list = state.get("debris") or []
        matching = [
            d for d in debris_list
            if kind == "all" or _norm(str(d.get("kind", ""))) == kind
        ]
        if not matching:
            if not debris_list:
                reasons.append("No clearable weeds, twigs, or small stones found on the Farm")
            else:
                avail = sorted({str(d.get("kind")) for d in debris_list})
                reasons.append(f"No '{kind}' debris found on the Farm. Available debris: {', '.join(avail)}")
            return False, reasons, {"type": "none"}

        tiles = [(int(d["x"]), int(d["y"])) for d in matching]
        ordered = _sort_nearest(comp_tile, tiles)[:max_count]
        return (
            len(reasons) == 0,
            reasons,
            {
                "type": "clear_debris",
                "kind": kind,
                "targets": ordered,
            },
        )

    if act_type == "move_to":
        target = action.get("target")
        if isinstance(target, str) and target in ("player", "chest", "farmhouse", "shipping_bin"):
            if target == "chest" and not chests:
                reasons.append("No chest found on the Farm to move to")
            return (len(reasons) == 0), reasons, {"type": "move_to", "target": target}
        if isinstance(target, list) and len(target) == 2:
            try:
                tx, ty = int(target[0]), int(target[1])
                return (len(reasons) == 0), reasons, {"type": "move_to", "target": [tx, ty]}
            except (TypeError, ValueError):
                reasons.append("move_to tile coordinates must be integers")
        else:
            reasons.append("move_to requires target: 'player'|'chest'|'farmhouse'|'shipping_bin' or [x, y]")
        return False, reasons, {"type": "none"}

    if act_type == "water_crops":
        crop_filter = action.get("crop")
        if crop_filter is not None and not isinstance(crop_filter, str):
            reasons.append("water_crops.crop must be a string or null")
            crop_filter = None
        max_count_raw = action.get("max_count")
        max_count = 60
        if max_count_raw is not None:
            try:
                max_count = max(1, min(150, int(max_count_raw)))
            except (TypeError, ValueError):
                reasons.append("water_crops.max_count must be an integer")

        unwatered_all = [p for p in plots if not p.get("watered", False)]
        matching = [p for p in unwatered_all if _matches_crop(p, crop_filter)]

        if not matching:
            if not unwatered_all:
                weather = state.get("weather", "Sunny")
                reasons.append(f"All {len(plots)} crops on the Farm are already watered (weather={weather})")
            else:
                avail = sorted({str(p.get("display_name") or p.get("crop_name")) for p in unwatered_all})
                reasons.append(
                    f"No unwatered crops matching '{crop_filter}'. Unwatered crops available: {', '.join(avail)}"
                )
            return False, reasons, {"type": "none"}

        tiles = [(int(p["x"]), int(p["y"])) for p in matching]
        ordered = _sort_nearest(comp_tile, tiles)[:max_count]
        return (
            len(reasons) == 0,
            reasons,
            {
                "type": "water_crops",
                "crop": crop_filter,
                "targets": ordered,
            },
        )

    if act_type == "harvest_crops":
        crop_filter = action.get("crop")
        if crop_filter is not None and not isinstance(crop_filter, str):
            reasons.append("harvest_crops.crop must be a string or null")
            crop_filter = None
        max_count_raw = action.get("max_count")
        max_count = 60
        if max_count_raw is not None:
            try:
                max_count = max(1, min(150, int(max_count_raw)))
            except (TypeError, ValueError):
                reasons.append("harvest_crops.max_count must be an integer")

        mature_all = [p for p in plots if p.get("mature", False)]
        matching = [p for p in mature_all if _matches_crop(p, crop_filter)]

        if not matching:
            if not mature_all:
                reasons.append("There are currently no mature crops ready for harvest on the Farm")
            else:
                avail = sorted({str(p.get("display_name") or p.get("crop_name")) for p in mature_all})
                reasons.append(
                    f"No mature crops matching '{crop_filter}'. Mature crops available: {', '.join(avail)}"
                )
            return False, reasons, {"type": "none"}

        tiles = [(int(p["x"]), int(p["y"])) for p in matching]
        ordered = _sort_nearest(comp_tile, tiles)[:max_count]
        return (
            len(reasons) == 0,
            reasons,
            {
                "type": "harvest_crops",
                "crop": crop_filter,
                "targets": ordered,
            },
        )

    if act_type == "deposit_items":
        item_filter = action.get("item")
        if item_filter is not None and not isinstance(item_filter, str):
            reasons.append("deposit_items.item must be a string or null")
            item_filter = None

        bag = state.get("companion_bag") or {}
        if not bag:
            reasons.append("Companion bag is currently empty; nothing to deposit into a chest")
        else:
            matched_items = [k for k, v in bag.items() if int(v or 0) > 0 and _matches_item(str(k), item_filter)]
            if not matched_items:
                reasons.append(
                    f"Companion bag does not contain '{item_filter}'. Current bag items: {dict(bag)}"
                )

        usable_chests = [c for c in chests if int(c.get("free_slots", 0)) > 0]
        if not usable_chests:
            # Check if there is >= 50 Wood across companion_bag, chests, and player_inventory to craft an overflow chest!
            wood_total = 0
            for src in (bag, state.get("player_inventory") or {}):
                for k, v in src.items():
                    if _norm(str(k)) in ("wood", "木材"):
                        wood_total += int(v or 0)
            for c in chests:
                for k, v in (c.get("items") or {}).items():
                    if _norm(str(k)) in ("wood", "木材"):
                        wood_total += int(v or 0)

            if wood_total >= 50:
                if reasons:
                    return False, reasons, {"type": "none"}
                anchor_tile = [int(chests[0]["x"]), int(chests[0]["y"])] if chests else None
                return (
                    True,
                    [],
                    {
                        "type": "deposit_items",
                        "item": item_filter,
                        "chest_id": chests[0].get("id") if chests else None,
                        "chest_tile": anchor_tile,
                        "auto_build_chest": True,
                    },
                )
            if not chests:
                reasons.append(f"No chest on Farm and only {wood_total}/50 Wood available to craft one")
            else:
                reasons.append(f"All chests on Farm are full and only {wood_total}/50 Wood available to craft a new chest")

        if reasons:
            return False, reasons, {"type": "none"}

        # Pick requested chest_id or nearest usable chest
        req_chest_id = action.get("chest_id")
        chosen_chest = None
        if isinstance(req_chest_id, str):
            for c in usable_chests:
                if c.get("id") == req_chest_id:
                    chosen_chest = c
                    break
        if chosen_chest is None:
            chosen_chest = min(
                usable_chests,
                key=lambda c: math.hypot(int(c["x"]) - comp_tile[0], int(c["y"]) - comp_tile[1]),
            )

        return (
            True,
            [],
            {
                "type": "deposit_items",
                "item": item_filter,
                "chest_id": chosen_chest.get("id"),
                "chest_tile": [int(chosen_chest["x"]), int(chosen_chest["y"])],
            },
        )

    return False, [f"Unhandled action '{act_type}'"], {"type": "none"}
