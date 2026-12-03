"""FarmGuard 3-stage pipeline and local HTTP server for Stardew Valley SMAPI Mod."""

from __future__ import annotations

import json
import os
import sys
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from typing import Any, Dict, Optional

from llm_client import StardewLLMClient
from world_state import build_compact_llm_context, validate_and_resolve


def load_env_file() -> Optional[Path]:
    """Load OPENAI_* env vars from local .env or sibling stardew-llm-coop/.env if not already set."""
    here = Path(__file__).resolve().parent
    candidates = [
        here.parent / ".env",
        here.parent.parent / "stardew-llm-coop" / ".env",
    ]
    for path in candidates:
        if not path.is_file():
            continue
        for raw_line in path.read_text(encoding="utf-8").splitlines():
            line = raw_line.strip()
            if not line or line.startswith("#") or "=" not in line:
                continue
            k, v = line.split("=", 1)
            k = k.strip()
            v = v.strip().strip('"').strip("'")
            if k and k not in os.environ:
                os.environ[k] = v
        return path
    return None


def run_grounded_turn(
    utterance: str,
    state: Dict[str, Any],
    llm: StardewLLMClient,
) -> Dict[str, Any]:
    """Stage 1 (Compact World State) -> Stage 2 (LLM Plan) -> Stage 3 (Validator + 1x Retry + Fallback)."""
    t_total = time.perf_counter()

    # Stage 1: Build compact structured world snapshot
    compact_state = build_compact_llm_context(state)

    # Stage 2: Candidate plan from LLM
    try:
        plan, lat1 = llm.generate_plan(utterance, compact_state, retry_feedback=None)
    except Exception as exc:
        return {
            "ok": False,
            "reply": "大脑连接刚才开小差了，能再说一遍吗？",
            "action": {"type": "none"},
            "trace": {
                "error": str(exc),
                "validator_passed": False,
                "retried": False,
                "fallback_used": True,
                "latency_ms": round((time.perf_counter() - t_total) * 1000.0, 1),
            },
        }

    # Stage 3: Deterministic grounding validator
    ok, reasons, resolved_action = validate_and_resolve(state, plan)
    retried = False
    fallback_used = False
    final_reply = str(plan.get("reply") or "").strip() or "收到！"
    final_reasons = reasons
    total_llm_ms = lat1

    if not ok:
        retried = True
        feedback = "; ".join(reasons)
        try:
            retry_plan, lat2 = llm.generate_plan(utterance, compact_state, retry_feedback=feedback)
            total_llm_ms += lat2
            r_ok, r_reasons, r_action = validate_and_resolve(state, retry_plan)
            if r_ok:
                ok = True
                resolved_action = r_action
                final_reply = str(retry_plan.get("reply") or "").strip() or "好的，我按当前农场状态调整好了。"
                final_reasons = []
            else:
                fallback_used = True
                resolved_action = {"type": "none"}
                final_reasons = r_reasons
                final_reply = f"我核对了一下农场账本，现在没法执行这个操作（{r_reasons[0]}）。"
        except Exception as exc:
            fallback_used = True
            resolved_action = {"type": "none"}
            final_reasons = reasons + [f"Retry error: {exc}"]
            final_reply = f"我核对了一下农场状态，目前暂时做不了这件事（{reasons[0]}）。"

    return {
        "ok": True,
        "reply": final_reply,
        "action": resolved_action,
        "trace": {
            "backend": "llm" if llm.is_configured else "offline_fallback",
            "model": llm.model if llm.is_configured else "offline",
            "validator_passed": ok,
            "retried": retried,
            "fallback_used": fallback_used,
            "validator_reasons": final_reasons,
            "llm_latency_ms": round(total_llm_ms, 1),
            "total_latency_ms": round((time.perf_counter() - t_total) * 1000.0, 1),
        },
    }


def make_handler(llm: StardewLLMClient):
    class BrainHandler(BaseHTTPRequestHandler):
        def log_message(self, fmt: str, *args: Any) -> None:
            ts = time.strftime("%H:%M:%S")
            sys.stdout.write(f"[{ts}] {fmt % args}\n")
            sys.stdout.flush()

        def _send_json(self, code: int, data: Dict[str, Any]) -> None:
            body = json.dumps(data, ensure_ascii=False).encode("utf-8")
            self.send_response(code)
            self.send_header("Content-Type", "application/json; charset=utf-8")
            self.send_header("Content-Length", str(len(body)))
            self.end_headers()
            self.wfile.write(body)

        def do_GET(self) -> None:
            if self.path.split("?", 1)[0] == "/health":
                self._send_json(
                    200,
                    {
                        "ok": True,
                        "service": "farmguard-stardew-brain",
                        "backend": "llm" if llm.is_configured else "offline_fallback",
                        "model": llm.model if llm.is_configured else "offline",
                    },
                )
                return
            self._send_json(404, {"error": "Not found"})

        def do_POST(self) -> None:
            if self.path.split("?", 1)[0] != "/api/turn":
                self._send_json(404, {"error": "Not found"})
                return
            try:
                length = int(self.headers.get("Content-Length", "0"))
                raw = self.rfile.read(length) if length > 0 else b"{}"
                req = json.loads(raw.decode("utf-8"))
            except Exception as exc:
                self._send_json(400, {"ok": False, "error": f"Invalid JSON: {exc}"})
                return

            utterance = str(req.get("utterance", "")).strip()
            state = req.get("state") or {}
            if not utterance:
                self._send_json(400, {"ok": False, "error": "Empty utterance"})
                return

            res = run_grounded_turn(utterance, state, llm)
            tr = res.get("trace") or {}
            act = res.get("action") or {}
            self.log_message(
                "Player='%s' -> action=%s targets=%d retried=%s fallback=%s (%.0fms) reply='%s'",
                utterance,
                act.get("type"),
                len(act.get("targets") or []),
                tr.get("retried"),
                tr.get("fallback_used"),
                tr.get("total_latency_ms", 0.0),
                res.get("reply", ""),
            )
            self._send_json(200, res)

    return BrainHandler


def main() -> None:
    env_path = load_env_file()
    llm = StardewLLMClient()
    port = int(os.environ.get("FARMGUARD_PORT", "8765"))
    host = os.environ.get("FARMGUARD_HOST", "127.0.0.1")

    server = ThreadingHTTPServer((host, port), make_handler(llm))
    print("============================================================")
    print(f" FarmGuard Stardew Brain running at http://{host}:{port}")
    print(f" Env file : {env_path or '(none)'}")
    print(f" Backend  : {'Real LLM (' + llm.model + ')' if llm.is_configured else 'Offline Fallback (no OPENAI_API_KEY)'}")
    print("============================================================")
    sys.stdout.flush()
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        print("\nFarmGuard Brain stopped.")


if __name__ == "__main__":
    main()
