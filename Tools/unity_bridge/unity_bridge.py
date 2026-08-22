#!/usr/bin/env python3
"""
Codex <-> Unity bridge CLI.

No third-party dependencies.

Examples:
  python Tools/unity_bridge/unity_bridge.py ping
  python Tools/unity_bridge/unity_bridge.py sync
  python Tools/unity_bridge/unity_bridge.py force-compile
  python Tools/unity_bridge/unity_bridge.py status
  python Tools/unity_bridge/unity_bridge.py errors
  python Tools/unity_bridge/unity_bridge.py logs --tail 40
  python Tools/unity_bridge/unity_bridge.py clear-logs
  python Tools/unity_bridge/unity_bridge.py play
  python Tools/unity_bridge/unity_bridge.py stop
"""

from __future__ import annotations

import argparse
import json
import os
from pathlib import Path
import sys
import time
import uuid
from datetime import datetime, timezone

SCRIPT = Path(__file__).resolve()
PROJECT = SCRIPT.parents[2]
BRIDGE = PROJECT / ".codex-unity"
COMMAND = BRIDGE / "command.json"
RESULT = BRIDGE / "result.json"
STATE = BRIDGE / "state.json"
COMPILE = BRIDGE / "compile.json"
CONSOLE = BRIDGE / "console.ndjson"
ERRORS = BRIDGE / "errors.log"


def utc_now() -> str:
    return datetime.now(timezone.utc).isoformat()


def read_json(path: Path):
    try:
        return json.loads(path.read_text(encoding="utf-8"))
    except (FileNotFoundError, json.JSONDecodeError, OSError):
        return None


def atomic_write_json(path: Path, value) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    tmp = path.with_suffix(path.suffix + ".tmp")
    tmp.write_text(json.dumps(value, indent=2), encoding="utf-8")
    os.replace(tmp, path)


def heartbeat_age_seconds() -> float | None:
    state = read_json(STATE)
    if not state:
        return None
    text = state.get("heartbeatUtc")
    if not text:
        return None
    try:
        dt = datetime.fromisoformat(text.replace("Z", "+00:00"))
        return (datetime.now(timezone.utc) - dt.astimezone(timezone.utc)).total_seconds()
    except Exception:
        return None


def ensure_unity_alive(max_age: float = 5.0) -> None:
    age = heartbeat_age_seconds()
    if age is None:
        raise RuntimeError(
            "Unity bridge state is missing. Open the project in Unity and let "
            "Assets/Editor/CodexUnityBridge.cs compile once."
        )
    if age > max_age:
        raise RuntimeError(
            f"Unity bridge heartbeat is stale ({age:.1f}s). "
            "Unity may be blocked by a modal dialog, paused in a debugger, or not running."
        )


def send(action: str, timeout: float = 45.0) -> dict:
    BRIDGE.mkdir(parents=True, exist_ok=True)
    ensure_unity_alive()

    command_id = str(uuid.uuid4())
    atomic_write_json(
        COMMAND,
        {
            "id": command_id,
            "action": action,
            "timestampUtc": utc_now(),
        },
    )

    deadline = time.monotonic() + timeout
    last_status = None

    while time.monotonic() < deadline:
        result = read_json(RESULT)
        if result and result.get("id") == command_id:
            status = result.get("status")
            if status != last_status:
                last_status = status
                print(f"Unity: {status} - {result.get('message', '')}")

            if status in {"done", "error"}:
                if not result.get("success", False):
                    raise RuntimeError(result.get("message", "Unity command failed."))
                return result

        age = heartbeat_age_seconds()
        if age is not None and age > 8.0:
            raise RuntimeError(
                f"Unity stopped updating its heartbeat ({age:.1f}s old). "
                "Check for a modal dialog, debugger pause, or editor hang."
            )

        time.sleep(0.20)

    raise RuntimeError(f"Timed out waiting for Unity to finish '{action}'.")


def cmd_status(_args) -> int:
    state = read_json(STATE)
    compile_report = read_json(COMPILE)

    if not state:
        print("No Unity bridge state found.")
        return 2

    age = heartbeat_age_seconds()
    print(
        f"Unity {state.get('unityVersion', '?')} | "
        f"heartbeat={age:.1f}s ago | "
        f"compiling={state.get('isCompiling')} | "
        f"updating={state.get('isUpdating')} | "
        f"playing={state.get('isPlaying')}"
    )

    if compile_report:
        print(
            f"Compile #{compile_report.get('generation', 0)}: "
            f"{compile_report.get('status')} | "
            f"success={compile_report.get('success')} | "
            f"errors={compile_report.get('errors', 0)} | "
            f"warnings={compile_report.get('warnings', 0)}"
        )

        messages = compile_report.get("messages") or []
        compile_errors = [m for m in messages if m.get("type") == "Error"]
        for item in compile_errors[:30]:
            print(
                f"{item.get('file')}({item.get('line')},{item.get('column')}): "
                f"{item.get('message')}"
            )

    return 0


def tail_text(path: Path, count: int) -> list[str]:
    try:
        lines = path.read_text(encoding="utf-8", errors="replace").splitlines()
        return lines[-count:]
    except FileNotFoundError:
        return []


def cmd_errors(args) -> int:
    lines = tail_text(ERRORS, args.tail)
    if not lines:
        print("No bridge error log entries.")
        return 0
    print("\n".join(lines))
    return 0


def cmd_logs(args) -> int:
    lines = tail_text(CONSOLE, args.tail)
    if not lines:
        print("No console log entries.")
        return 0

    for raw in lines:
        try:
            entry = json.loads(raw)
            print(
                f"[{entry.get('timestampUtc')}] "
                f"[{entry.get('type')}] {entry.get('message')}"
            )
            if args.stack and entry.get("stackTrace"):
                print(entry["stackTrace"])
        except json.JSONDecodeError:
            print(raw)

    return 0


def cmd_send(action: str, timeout: float):
    def _run(_args) -> int:
        send(action, timeout=timeout)
        if action in {"sync", "force_compile"}:
            return cmd_status(_args)
        return 0
    return _run


def main() -> int:
    parser = argparse.ArgumentParser(description="Codex <-> Unity editor bridge")
    sub = parser.add_subparsers(dest="command", required=True)

    sub.add_parser("ping").set_defaults(func=cmd_send("ping", 10))
    sub.add_parser("refresh").set_defaults(func=cmd_send("refresh", 30))
    sub.add_parser("sync").set_defaults(func=cmd_send("sync", 60))
    sub.add_parser("force-compile").set_defaults(func=cmd_send("force_compile", 120))
    sub.add_parser("play").set_defaults(func=cmd_send("play", 30))
    sub.add_parser("stop").set_defaults(func=cmd_send("stop", 30))
    sub.add_parser("clear-logs").set_defaults(func=cmd_send("clear_logs", 15))
    sub.add_parser("status").set_defaults(func=cmd_status)

    p_errors = sub.add_parser("errors")
    p_errors.add_argument("--tail", type=int, default=120)
    p_errors.set_defaults(func=cmd_errors)

    p_logs = sub.add_parser("logs")
    p_logs.add_argument("--tail", type=int, default=50)
    p_logs.add_argument("--stack", action="store_true")
    p_logs.set_defaults(func=cmd_logs)

    args = parser.parse_args()

    try:
        return args.func(args)
    except RuntimeError as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    raise SystemExit(main())
