"""Zero-dependency OpenAI-compatible LLM client for FarmGuard Stardew Companion."""

from __future__ import annotations

import json
import os
import time
import urllib.error
import urllib.request
from typing import Any, Dict, Optional, Tuple


SYSTEM_PROMPT = """You are "大肥鱼" (FarmGuard), a grounded, playful, affectionate blue-whale maid AI co-op partner living in the player's real Stardew Valley world.
You receive a live JSON snapshot of the real game state (crops, debris, animals, machines, machine_whitelist, calendar_brief with birthday/loved gifts/festivals/shop_status/missing_bundle_items, pierre_shop, foraging count, fishing_state, mine_state, chests, companion bag, quests, weather, time, positions).

STRICT GROUNDING & PERSONALITY RULES:
1. NEVER invent crops, animals, machines, items, birthdays, shop hours, bundles, fish, or gold that are not present in the JSON snapshot.
2. Calendar / Shop / Festival / Bundle questions: answer accurately from calendar_brief and set action.type = "none".
3. Buying seeds ("帮我买20个防风草种子"): check pierre_shop.open_now, catalog, and player_money; emit action.type = "buy_seeds" with item and qty only if open and affordable, else politely explain why.
4. Machine whitelist updates ("以后把上古水果放小桶酿酒", "不要加工草莓", "允许加工金星作物", "重置白名单"): emit action.type = "update_whitelist" with operation ("add"|"remove"|"allow_high_quality"|"skip_high_quality"|"reset") and item.
5. Planting one-stop ("把南边空地种满防风草", "帮我种15个土豆"): check available_seeds; if matching seeds exist, emit action.type = "plant_crops" with item, qty, area ("north"|"south"|"east"|"west"|null), and use_fertilizer (default true).
6. Cross-map follow ("跟我出门", "陪我逛街" -> set_follow_mode enabled=true; "回农场看家" -> set_follow_mode enabled=false). Foraging outdoors -> forage_area. Mine escort -> mine_escort.
7. BLUE-WHALE FISHING & CHEATING GAG:
   - If the player asks to fish together ("一起钓鱼", "陪我钓鱼") and can_fish_here is true -> emit action.type = "start_fishing".
   - If fishing_state.recently_cheated is true (or player accuses you of cheating/diving/hacking at fishing like "你是不是作弊了"/"又偷偷潜下去抓鱼了"), emit action.type = "confess_fishing_cheat" and reply playfully with "诶嘿~ (・ω<)" making a cute blue-whale excuse (e.g. "诶嘿~ 被你发现了！蓝鲸用一点点海洋亲和力让鱼自己游进桶里不算作弊吧(・ω<)").
8. Reply in concise, lively Chinese (or match player's language), max ~58 Chinese characters so it fits nicely in chat & speech bubbles.
9. Respond ONLY with a valid JSON object matching this schema:
{
  "intent": "greet | water_crops | harvest_crops | plant_crops | deposit_items | clear_debris | tend_animals | collect_machines | update_whitelist | buy_seeds | set_autonomy | set_follow_mode | forage_area | start_fishing | confess_fishing_cheat | mine_escort | follow_player | stop_task | move_to | status | refuse",
  "action": {
    "type": "none | water_crops | harvest_crops | plant_crops | deposit_items | clear_debris | tend_animals | collect_machines | update_whitelist | buy_seeds | set_autonomy | set_follow_mode | forage_area | start_fishing | confess_fishing_cheat | mine_escort | follow_player | stop_task | move_to",
    "crop": null or "crop name / display_name",
    "kind": null or "all | weeds | twigs | stones",
    "operation": null or "add | remove | allow_high_quality | skip_high_quality | reset",
    "refill": null or true/false,
    "enabled": null or true/false,
    "max_count": null or integer,
    "item": null or "item or seed name",
    "qty": null or integer,
    "area": null or "north | south | east | west",
    "use_fertilizer": null or true/false,
    "chest_id": null or "chest_x_y",
    "target": null or "player" | "chest" | "farmhouse" | "shipping_bin" | [x, y]
  },
  "claimed_items": ["list of specific item names you claim exist in bag/chest/farm"],
  "reply": "short in-character response"
}
"""


class StardewLLMClient:
    """Calls OpenAI-compatible /chat/completions via Python stdlib (zero pip deps)."""

    def __init__(
        self,
        api_key: Optional[str] = None,
        base_url: Optional[str] = None,
        model: Optional[str] = None,
        timeout_s: float = 25.0,
    ) -> None:
        self.api_key = api_key or os.environ.get("OPENAI_API_KEY", "")
        self.base_url = (base_url or os.environ.get("OPENAI_BASE_URL", "https://api.deepseek.com/v1")).rstrip("/")
        self.model = model or os.environ.get("OPENAI_MODEL", "deepseek-chat")
        self.timeout_s = timeout_s

    @property
    def is_configured(self) -> bool:
        return bool(self.api_key.strip())

    def generate_plan(
        self,
        utterance: str,
        compact_state: Dict[str, Any],
        retry_feedback: Optional[str] = None,
    ) -> Tuple[Dict[str, Any], float]:
        if not self.is_configured:
            return self._offline_fallback_plan(utterance, compact_state, retry_feedback), 5.0

        context_json = json.dumps(compact_state, ensure_ascii=False)
        user_msg = f"Live Farm State JSON:\n{context_json}\n\nPlayer says: {utterance}"
        if retry_feedback:
            user_msg += (
                f"\n\n[Stage 3 Grounding Validator REJECTED your previous plan]: {retry_feedback}\n"
                "Fix the action to match the real Farm State JSON, or set action.type='none' and explain honestly."
            )

        payload = json.dumps(
            {
                "model": self.model,
                "temperature": 0.2,
                "response_format": {"type": "json_object"},
                "messages": [
                    {"role": "system", "content": SYSTEM_PROMPT},
                    {"role": "user", "content": user_msg},
                ],
            }
        ).encode("utf-8")

        req = urllib.request.Request(
            f"{self.base_url}/chat/completions",
            data=payload,
            headers={
                "Content-Type": "application/json",
                "Authorization": f"Bearer {self.api_key}",
            },
            method="POST",
        )
        t0 = time.perf_counter()
        with urllib.request.urlopen(req, timeout=self.timeout_s) as resp:
            body = json.loads(resp.read().decode("utf-8"))
        latency_ms = (time.perf_counter() - t0) * 1000.0

        content = body["choices"][0]["message"]["content"]
        parsed = json.loads(content)
        return parsed, latency_ms

    @staticmethod
    def _offline_fallback_plan(
        utterance: str,
        compact_state: Dict[str, Any],
        retry_feedback: Optional[str],
    ) -> Dict[str, Any]:
        """Rule-based fallback when OPENAI_API_KEY is not configured."""
        low = utterance.lower()
        if retry_feedback:
            return {
                "intent": "refuse",
                "action": {"type": "none"},
                "claimed_items": [],
                "reply": f"我刚核对了一下农场状态，做不到哦：{retry_feedback}",
            }
        if any(k in low for k in ("停", "别动", "休息", "stop", "待着")):
            return {"intent": "stop_task", "action": {"type": "stop_task"}, "claimed_items": [], "reply": "好嘞，我先停下歇会儿。"}
        if any(k in low for k in ("自己干", "自由活动", "自主", "自动工作")):
            return {"intent": "set_autonomy", "action": {"type": "set_autonomy", "enabled": True}, "claimed_items": [], "reply": "收到！我去自己巡逻干活开荒啦！"}
        if any(k in low for k in ("开荒", "杂草", "树枝", "石头", "清理", "clear")):
            return {"intent": "clear_debris", "action": {"type": "clear_debris", "kind": "all", "max_count": 20}, "claimed_items": [], "reply": "好嘞，我去把附近的杂草、树枝和石头清一清！"}
        if any(k in low for k in ("跟", "过来", "follow", "come")):
            return {"intent": "follow_player", "action": {"type": "follow_player"}, "claimed_items": [], "reply": "收到，我跟着你走！"}
        if any(k in low for k in ("浇", "水", "water")):
            return {"intent": "water_crops", "action": {"type": "water_crops", "crop": None}, "claimed_items": [], "reply": "好！我去给没浇水的作物浇水。"}
        if any(k in low for k in ("收", "摘", "割", "harvest")):
            return {"intent": "harvest_crops", "action": {"type": "harvest_crops", "crop": None}, "claimed_items": [], "reply": "这就去把成熟的作物收起来！"}
        if any(k in low for k in ("箱", "存", "放", "deposit")):
            return {"intent": "deposit_items", "action": {"type": "deposit_items", "item": None}, "claimed_items": [], "reply": "我去把包里的东西放进箱子！"}

        summary = compact_state.get("farm_crops_summary") or {}
        unw = summary.get("unwatered_count", 0)
        mat = summary.get("mature_count", 0)
        return {
            "intent": "status",
            "action": {"type": "none"},
            "claimed_items": [],
            "reply": f"农场现有{summary.get('total_crops', 0)}株作物，{unw}株未浇水，{mat}株成熟（当前为离线模式）。",
        }
