"""Comprehensive unit tests for FarmGuard Stardew Brain (all 5 phases)."""

from __future__ import annotations

import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

from llm_client import StardewLLMClient
from server import run_grounded_turn
from world_state import build_compact_llm_context, validate_and_resolve


SAMPLE_STATE = {
    "day": 13,
    "season": "spring",
    "year": 1,
    "time_of_day": 1030,
    "time_str": "10:30",
    "weather": "Sunny",
    "location": "Farm",
    "player_name": "Alec",
    "player_tile": [64, 15],
    "player_energy": 250,
    "player_money": 500,
    "companion_name": "大肥鱼",
    "companion_location": "Farm",
    "companion_tile": [62, 15],
    "companion_busy": False,
    "companion_current_task": "idle",
    "auto_work_enabled": True,
    "follow_across_maps": False,
    "forage_count_here": 0,
    "can_fish_here": True,
    "fishing_state": {
        "is_fishing": True,
        "caught_today": 5,
        "cheat_count_today": 2,
        "recently_cheated": True,
        "last_cheat_item": "鲶鱼 x2 (紫星)",
        "last_caught_item": "鲶鱼",
    },
    "mine_state": {
        "in_mine": False,
        "mine_level": 0,
        "nearby_monsters": 0,
        "nearby_ore_nodes": 0,
        "player_health": 100,
        "player_max_health": 100,
        "best_food_in_bag": "沙拉",
    },
    "companion_bag": {"防风草": 2},
    "plots": [
        {"x": 60, "y": 16, "crop_id": "24", "crop_name": "Parsnip", "display_name": "防风草", "watered": False, "mature": False},
        {"x": 61, "y": 16, "crop_id": "24", "crop_name": "Parsnip", "display_name": "防风草", "watered": False, "mature": False},
        {"x": 62, "y": 17, "crop_id": "192", "crop_name": "Potato", "display_name": "土豆", "watered": True, "mature": True},
    ],
    "debris": [
        {"x": 58, "y": 16, "kind": "weeds"},
        {"x": 59, "y": 17, "kind": "twigs"},
        {"x": 63, "y": 18, "kind": "stones"},
    ],
    "animals": {
        "total_animals": 4,
        "unpetted": 3,
        "milkable_or_shearable": 1,
        "ground_drops": 2,
        "empty_troughs": 2,
        "silo_hay": 80,
    },
    "machines": {
        "ready_count": 3,
        "idle_count": 2,
        "working_count": 1,
        "ready_by_type": {"小桶": 2, "蛋黄酱机": 1},
    },
    "machine_whitelist": {
        "auto_refill": True,
        "skip_high_quality": True,
        "allow": [],
        "deny": [],
    },
    "calendar_brief": {
        "day_of_week": "周六",
        "luck": "大吉(超好运)",
        "tomorrow_weather": "下雨(明天不用浇水!)",
        "birthday_npc": "阿比盖尔",
        "birthday_loved_gifts": ["紫水晶", "南瓜"],
        "owned_loved_gifts": ["紫水晶(农场箱子)"],
        "today_festival": "复活节",
        "tomorrow_festival": None,
        "shop_status": {"皮埃尔杂货店": "09:00-17:00营业", "玛妮牧场": "09:00-16:00营业"},
        "missing_bundle_items": ["防风草", "花椰菜", "太阳鱼"],
    },
    "pierre_shop": {
        "open_now": True,
        "status_reason": "营业中 (09:00-17:00)",
        "catalog": [
            {"id": "472", "name": "Parsnip Seeds", "display_name": "防风草种子", "price": 20},
            {"id": "474", "name": "Cauliflower Seeds", "display_name": "花椰菜种子", "price": 80},
        ],
    },
    "available_seeds": [
        {"id": "472", "name": "Parsnip Seeds", "display_name": "防风草种子", "count": 15},
    ],
    "chests": [
        {"id": "chest_64_14", "x": 64, "y": 14, "free_slots": 30, "items": {"Wood": 25, "紫水晶": 2}},
    ],
    "quests": [{"id": "q0", "title": "开始", "description": "种植防风草"}],
    "recent_chat": [],
}


def main() -> None:
    compact = build_compact_llm_context(SAMPLE_STATE)
    assert compact["farm_crops_summary"]["unwatered_count"] == 2
    assert compact["animals"]["total_animals"] == 4
    assert compact["machines"]["ready_count"] == 3

    # 1. Farm watering & hallucination guard
    ok, _, act = validate_and_resolve(SAMPLE_STATE, {"action": {"type": "water_crops", "crop": "防风草"}, "claimed_items": ["防风草"]})
    assert ok and len(act["targets"]) == 2
    ok, reasons, _ = validate_and_resolve(SAMPLE_STATE, {"action": {"type": "none"}, "claimed_items": ["五彩碎片"]})
    assert not ok and "does not exist" in reasons[0]

    # 2. Phase 1: animals, machines, dynamic whitelist
    ok, _, act = validate_and_resolve(SAMPLE_STATE, {"action": {"type": "tend_animals"}, "claimed_items": []})
    assert ok and act["type"] == "tend_animals"
    ok, _, act = validate_and_resolve(SAMPLE_STATE, {"action": {"type": "collect_machines", "refill": True}, "claimed_items": []})
    assert ok and act["type"] == "collect_machines"
    ok, _, act = validate_and_resolve(SAMPLE_STATE, {"action": {"type": "update_whitelist", "operation": "add", "item": "上古水果"}, "claimed_items": []})
    assert ok and act["operation"] == "add" and act["item"] == "上古水果"

    # 3. Phase 2: buy_seeds grounding (affordability + closed shop rejection)
    ok, _, act = validate_and_resolve(SAMPLE_STATE, {"action": {"type": "buy_seeds", "item": "防风草种子", "qty": 10}, "claimed_items": []})
    assert ok and act["qty"] == 10
    ok, reasons, _ = validate_and_resolve(SAMPLE_STATE, {"action": {"type": "buy_seeds", "item": "花椰菜种子", "qty": 20}, "claimed_items": []})
    assert not ok and "Insufficient gold" in reasons[0]
    closed_state = dict(SAMPLE_STATE, pierre_shop={"open_now": False, "status_reason": "周三休", "catalog": []})
    ok, reasons, _ = validate_and_resolve(closed_state, {"action": {"type": "buy_seeds", "item": "防风草种子", "qty": 5}, "claimed_items": []})
    assert not ok and "closed" in reasons[0]

    # 4. Phase 3: cross-map follow & foraging
    ok, _, act = validate_and_resolve(SAMPLE_STATE, {"action": {"type": "set_follow_mode", "enabled": True}, "claimed_items": []})
    assert ok and act["enabled"] is True
    beach_state = dict(SAMPLE_STATE, location="Beach", forage_count_here=4)
    ok, _, act = validate_and_resolve(beach_state, {"action": {"type": "forage_area"}, "claimed_items": []})
    assert ok and act["type"] == "forage_area"

    # 5. Phase 4: blue-whale fishing & ehei cheat confession
    ok, _, act = validate_and_resolve(SAMPLE_STATE, {"action": {"type": "start_fishing"}, "claimed_items": []})
    assert ok and act["type"] == "start_fishing"
    ok, _, act = validate_and_resolve(SAMPLE_STATE, {"action": {"type": "confess_fishing_cheat"}, "claimed_items": []})
    assert ok and act["type"] == "confess_fishing_cheat"

    # 6. Phase 5: mine escort gating
    ok, reasons, _ = validate_and_resolve(SAMPLE_STATE, {"action": {"type": "mine_escort"}, "claimed_items": []})
    assert not ok and "not currently inside the Mines" in reasons[0]
    mine_state = dict(SAMPLE_STATE, mine_state={"in_mine": True, "mine_level": 45})
    ok, _, act = validate_and_resolve(mine_state, {"action": {"type": "mine_escort"}, "claimed_items": []})
    assert ok and act["type"] == "mine_escort"

    # 7. Overflow chest crafting check (all chests full: >=50 wood allows auto_build_chest, <50 wood rejects)
    full_chest_enough_wood = dict(
        SAMPLE_STATE,
        chests=[{"id": "chest_64_14", "x": 64, "y": 14, "free_slots": 0, "items": {"木材": 60}}],
    )
    ok, _, act = validate_and_resolve(full_chest_enough_wood, {"action": {"type": "deposit_items", "item": "防风草"}, "claimed_items": []})
    assert ok and act.get("auto_build_chest") is True

    full_chest_no_wood = dict(
        SAMPLE_STATE,
        chests=[{"id": "chest_64_14", "x": 64, "y": 14, "free_slots": 0, "items": {"木材": 20}}],
    )
    ok, reasons, _ = validate_and_resolve(full_chest_no_wood, {"action": {"type": "deposit_items", "item": "防风草"}, "claimed_items": []})
    assert not ok and "20/50 Wood" in reasons[0]

    # 8. One-stop planting check (available seed succeeds, missing seed rejects)
    ok, _, act = validate_and_resolve(
        SAMPLE_STATE,
        {"action": {"type": "plant_crops", "item": "防风草", "qty": 10, "area": "south"}, "claimed_items": []},
    )
    assert ok and act["type"] == "plant_crops" and act["qty"] == 10 and act["area"] == "south"
    ok, reasons, _ = validate_and_resolve(
        SAMPLE_STATE,
        {"action": {"type": "plant_crops", "item": "杨桃", "qty": 5}, "claimed_items": []},
    )
    assert not ok and "No matching seeds" in reasons[0]

    # 9. Offline fallback sanity
    offline_llm = StardewLLMClient(api_key="")
    res = run_grounded_turn("帮我开荒", SAMPLE_STATE, offline_llm)
    assert res["ok"] and res["action"]["type"] == "clear_debris"

    print("ALL 18 PHASE 1-5 + V1.0 BRAIN TESTS PASSED!")


if __name__ == "__main__":
    main()
