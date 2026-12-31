#!/usr/bin/env python3
"""Optional live UI bridge to Muse through the local winapp MCP server.

Dry-run is the default for send/watch. Actual typing and approval clicks require
both --execute and --john-approved.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import os
import queue
import re
import shlex
import subprocess
import sys
import threading
import time
from collections import deque
from pathlib import Path
from typing import Any

from muse_bridge import (
    BridgeError,
    assert_no_secrets,
    load_message,
)

SERVER_COMMAND = ["cmd", "/c", "npx", "-y", "winapp-mcp"]
DEFAULT_WINDOW_TITLE = "Muse"
DEFAULT_COMMIT_COMBO = "ALT+RETURN"
DEFAULT_APPROVAL_LABELS = (
    "accept",
    "accept all",
    "approve",
    "approve once",
    "allow",
    "allow once",
    "allow for this chat",
    "allow all",
)
WINDOW_PATTERN = re.compile(r'"([^"]*)"\s*\|\s*PID=(\d+)\s*\|\s*AutomationId=')
ELEMENT_LINE_PATTERN = re.compile(r"^\s*\[([^\]]+)\](.*)$")
ATTRIBUTE_PATTERN = re.compile(r'(\w+)="([^"]*)"')


class WinAppMcpError(RuntimeError):
    pass


class TypedMessageNotQueuedError(WinAppMcpError):
    pass


class WinAppMcpClient:
    """Small stdlib JSON-RPC stdio client for the winapp MCP server."""

    def __init__(self, timeout: float = 30.0) -> None:
        self._timeout = timeout
        self._next_id = 0
        self._stdout_queue: queue.Queue[str | None] = queue.Queue()
        self._stderr_lines: deque[str] = deque(maxlen=30)
        self._process: subprocess.Popen[str] | None = None

    def __enter__(self) -> "WinAppMcpClient":
        self.start()
        return self

    def __exit__(self, exc_type: Any, exc: Any, traceback: Any) -> None:
        self.close()

    def start(self) -> None:
        if self._process is not None:
            return
        override = os.environ.get("MUSE_WINAPP_MCP_CMD")
        command = shlex.split(override, posix=False) if override else SERVER_COMMAND
        self._process = subprocess.Popen(
            command,
            stdin=subprocess.PIPE,
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
            text=True,
            encoding="utf-8",
            errors="replace",
            bufsize=1,
            cwd=str(Path(__file__).resolve().parents[2]),
        )
        threading.Thread(target=self._read_stdout, daemon=True).start()
        threading.Thread(target=self._read_stderr, daemon=True).start()
        self._request(
            "initialize",
            {
                "protocolVersion": "2024-11-05",
                "capabilities": {},
                "clientInfo": {"name": "copilot-muse-bridge", "version": "0.1"},
            },
            timeout=max(self._timeout, 20.0),
        )
        self._notify("notifications/initialized", {})

    def _read_stdout(self) -> None:
        assert self._process is not None and self._process.stdout is not None
        try:
            for line in self._process.stdout:
                self._stdout_queue.put(line)
        finally:
            self._stdout_queue.put(None)

    def _read_stderr(self) -> None:
        assert self._process is not None and self._process.stderr is not None
        for line in self._process.stderr:
            stripped = line.strip()
            if stripped:
                self._stderr_lines.append(stripped)

    def _write(self, message: dict[str, Any]) -> None:
        if self._process is None or self._process.stdin is None:
            raise WinAppMcpError("winapp MCP server is not running.")
        if self._process.poll() is not None:
            raise WinAppMcpError(
                "winapp MCP server exited early: " + " | ".join(list(self._stderr_lines)[-3:])
            )
        self._process.stdin.write(json.dumps(message, ensure_ascii=False) + "\n")
        self._process.stdin.flush()

    def _notify(self, method: str, params: dict[str, Any]) -> None:
        self._write({"jsonrpc": "2.0", "method": method, "params": params})

    def _request(
        self, method: str, params: dict[str, Any], timeout: float | None = None
    ) -> dict[str, Any]:
        self._next_id += 1
        request_id = self._next_id
        self._write(
            {"jsonrpc": "2.0", "id": request_id, "method": method, "params": params}
        )
        deadline = time.monotonic() + (timeout if timeout is not None else self._timeout)
        while True:
            remaining = deadline - time.monotonic()
            if remaining <= 0:
                raise WinAppMcpError(
                    f"Timed out waiting for winapp MCP {method}: "
                    + " | ".join(list(self._stderr_lines)[-3:])
                )
            try:
                line = self._stdout_queue.get(timeout=remaining)
            except queue.Empty as exc:
                raise WinAppMcpError(f"Timed out waiting for winapp MCP {method}.") from exc
            if line is None:
                raise WinAppMcpError(
                    "winapp MCP server closed during "
                    f"{method}: " + " | ".join(list(self._stderr_lines)[-3:])
                )
            try:
                response = json.loads(line)
            except json.JSONDecodeError:
                continue
            if response.get("id") != request_id:
                continue
            if "error" in response:
                raise WinAppMcpError(f"winapp MCP {method} error: {response['error']}")
            return response.get("result", {})

    def call(self, tool: str, arguments: dict[str, Any] | None = None, timeout: float | None = None) -> str:
        result = self._request(
            "tools/call",
            {"name": tool, "arguments": arguments or {}},
            timeout=timeout,
        )
        content = result.get("content", []) if isinstance(result, dict) else []
        texts: list[str] = []
        for item in content:
            if isinstance(item, dict) and item.get("type") == "text":
                texts.append(str(item.get("text", "")))
        output = "\n".join(texts).strip()
        if isinstance(result, dict) and result.get("isError"):
            raise WinAppMcpError(f"winapp MCP tool {tool} failed: {output}")
        return output

    def close(self) -> None:
        process = self._process
        self._process = None
        if process is None:
            return
        try:
            if process.stdin:
                process.stdin.close()
        except OSError:
            pass
        try:
            process.wait(timeout=1.5)
        except subprocess.TimeoutExpired:
            process.terminate()
            try:
                process.wait(timeout=2.0)
            except subprocess.TimeoutExpired:
                process.kill()


def output_error(output: str) -> bool:
    return output.strip().upper().startswith("ERROR")


def require_tool_ok(tool: str, output: str) -> str:
    if output_error(output):
        raise WinAppMcpError(f"{tool}: {output}")
    return output


def parse_windows(text: str) -> list[dict[str, Any]]:
    windows: list[dict[str, Any]] = []
    for match in WINDOW_PATTERN.finditer(text):
        windows.append({"title": match.group(1), "pid": int(match.group(2))})
    return windows


def parse_elements(text: str) -> list[dict[str, Any]]:
    elements: list[dict[str, Any]] = []
    for line in text.splitlines():
        match = ELEMENT_LINE_PATTERN.match(line)
        if not match:
            continue
        control_type = match.group(1).strip()
        attributes = dict(ATTRIBUTE_PATTERN.findall(match.group(2)))
        elements.append(
            {
                "controlType": control_type,
                "id": attributes.get("id", ""),
                "name": attributes.get("name", ""),
                "disabled": "[DISABLED]" in line,
            }
        )
    return elements


def find_muse_window(client: WinAppMcpClient, title: str) -> dict[str, Any]:
    raw = client.call("list_desktop_windows")
    windows = parse_windows(raw)
    matches = [item for item in windows if item["title"].casefold() == title.casefold()]
    if not matches:
        titles = ", ".join(sorted({item["title"] for item in windows if item["title"]})) or "none"
        raise WinAppMcpError(f"No visible top-level window titled {title!r}. Visible titles: {titles}")
    if len(matches) > 1:
        raise WinAppMcpError(
            f"Ambiguous window title {title!r}: PIDs {[item['pid'] for item in matches]}."
        )
    return matches[0]


def attach(client: WinAppMcpClient, pid: int) -> str:
    app_id = client.call("attach_to_pid", {"pid": pid}).strip()
    if not app_id or output_error(app_id):
        raise WinAppMcpError(f"attach_to_pid failed: {app_id}")
    return app_id


def snapshot_status(client: WinAppMcpClient, app_id: str) -> str:
    status = client.call("check_session_status", {"appId": app_id})
    if "SessionLocked: True" in status:
        raise WinAppMcpError("Desktop session is locked; winapp keyboard typing is unavailable.")
    return status


def wait_input_idle_optional(client: WinAppMcpClient, app_id: str) -> str:
    try:
        result = client.call("wait_for_input_idle", {"appId": app_id, "timeoutMs": 5000})
    except WinAppMcpError as exc:
        return f"skipped: {exc}"
    if output_error(result):
        return f"skipped: {result}"
    return result


def read_message_edit_text(
    client: WinAppMcpClient, app_id: str, expected: str
) -> str:
    output = client.call(
        "read_element",
        {"appId": app_id, "name": "Message", "controlType": "Edit"},
    )
    if output_error(output):
        raise WinAppMcpError(f"Typed text verification failed: {output}")
    lines = [line.rstrip("\r") for line in output.splitlines()]
    state = " | ".join(lines[:12])[:700]
    if not any(line.strip() == "ControlType: Edit" for line in lines):
        raise WinAppMcpError(
            "Typed text verification failed: read_element did not return the Message Edit. "
            f"Exact element state: {state}"
        )
    text_lines = [line[len("Text: ") :] for line in lines if line.startswith("Text: ")]
    if not text_lines:
        raise WinAppMcpError(
            "Typed text verification failed: the Message Edit exposes no Text value. "
            f"Exact element state: {state}"
        )
    actual = text_lines[0]
    if actual.strip() != expected.strip():
        raise WinAppMcpError(
            "Typed text verification failed: the Message Edit text does not match the typed prompt "
            f"(expected {len(expected)} chars, observed {len(actual)} chars, observed text={actual[:160]!r}). "
            f"Exact element state: {state}"
        )
    return actual


def type_verify_and_queue(
    client: WinAppMcpClient,
    app_id: str,
    payload: str,
    combo: list[str],
) -> dict[str, Any]:
    focused = client.call("get_focused_element")
    typed = False
    try:
        typed_result = client.call(
            "type_text",
            {"appId": app_id, "text": payload, "name": "Message"},
        )
        require_tool_ok("type_text", typed_result)
        typed = True
        read_message_edit_text(client, app_id, payload)
        combo_result = client.call("press_key_combo", {"keys": combo})
        require_tool_ok("press_key_combo", combo_result)
        return {
            "focused": focused,
            "comboResult": combo_result,
        }
    except (WinAppMcpError, BridgeError) as exc:
        if typed:
            raise TypedMessageNotQueuedError(f"Typed the message but did not queue it: {exc}") from exc
        raise


def find_approval_candidates(
    client: WinAppMcpClient, app_id: str, labels: set[str]
) -> list[dict[str, Any]]:
    candidates: dict[str, dict[str, Any]] = {}
    for label in sorted(labels):
        text = client.call(
            "find_all_elements",
            {"appId": app_id, "name": label, "controlType": "Button"},
        )
        if "No matching elements" in text:
            continue
        for item in parse_elements(text):
            normalized = item["name"].casefold()
            if not item["disabled"] and normalized in labels:
                candidates[normalized] = item
    return [candidates[key] for key in sorted(candidates)]


def parse_combo(value: str) -> list[str]:
    aliases = {"CTRL": "CONTROL", "ENTER": "RETURN"}
    keys = [part.strip().upper() for part in value.split("+") if part.strip()]
    if not keys:
        raise BridgeError("Key combo must not be empty.")
    return [aliases.get(key, key) for key in keys]


def flatten_text(text: str) -> str:
    return re.sub(r"\s+", " ", text).strip()


def compose_message_text(message: dict[str, Any]) -> str:
    subject = flatten_text(str(message.get("subject", "")))
    body = flatten_text(str(message.get("body", "")))
    if subject and body:
        return f"{subject}. {body}"
    return subject or body


def validate_ui_payload(text: str, max_chars: int) -> str:
    payload = flatten_text(text)
    if not payload:
        raise BridgeError("Message text must not be empty.")
    if len(payload) > max_chars:
        raise BridgeError(f"UI message is {len(payload)} characters; maximum is {max_chars}.")
    assert_no_secrets(payload)
    return payload


def execute_allowed(args: argparse.Namespace) -> bool:
    if args.dry_run:
        return False
    if not args.execute:
        return False
    if not args.john_approved:
        raise BridgeError(
            "Refusing to type into or click in Muse without explicit approval. "
            "Pass --execute --john-approved only when John explicitly asked you to ask Muse something."
        )
    if os.name != "nt":
        raise BridgeError("winapp MCP is available on Windows only.")
    return True


def approve_dry_run(args: argparse.Namespace) -> bool:
    if args.dry_run or not args.execute:
        if args.execute and not args.john_approved:
            raise BridgeError(
                "Refusing to type into or click in Muse without explicit approval. "
                "Pass --execute --john-approved only when John explicitly asked you to ask Muse something."
            )
        return True
    if not args.john_approved:
        raise BridgeError(
            "Refusing to type into or click in Muse without explicit approval. "
            "Pass --execute --john-approved only when John explicitly asked you to ask Muse something."
        )
    if os.name != "nt":
        raise BridgeError("winapp MCP is available on Windows only.")
    return False


def command_inspect(args: argparse.Namespace) -> int:
    try:
        with WinAppMcpClient(args.timeout) as client:
            window = find_muse_window(client, args.window_title)
            app_id = attach(client, window["pid"])
            status = client.call("check_session_status", {"appId": app_id})
            edits = parse_elements(
                client.call(
                    "find_elements",
                    {"appId": app_id, "controlType": "Edit", "maxResults": 100},
                )
            )
            buttons = parse_elements(
                client.call(
                    "find_elements",
                    {"appId": app_id, "controlType": "Button", "maxResults": 200},
                )
            )
            message_edits = [item for item in edits if item["name"].casefold() == "message"]
            approval_candidates = [
                item["name"]
                for item in buttons
                if item["name"].casefold() in DEFAULT_APPROVAL_LABELS
            ]
            result = {
                "window": window,
                "appId": app_id,
                "sessionStatus": status,
                "messageEditCount": len(message_edits),
                "buttonCount": len(buttons),
                "approvalCandidates": approval_candidates,
            }
            return emit(result, args.json)
    except (WinAppMcpError, BridgeError) as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        return 2


def command_send(args: argparse.Namespace) -> int:
    root_message: dict[str, Any] | None = None
    if args.message_file:
        root_message = load_message(
            Path(args.message_file),
            expected_from="copilot",
            expected_to="muse",
            reject_secrets=True,
        )
        ui_text = compose_message_text(root_message)
        message_id = root_message["id"]
        project = root_message["project"]
    else:
        ui_text = args.text or ""
        message_id = None
        project = "unknown"
    payload = validate_ui_payload(ui_text, args.max_ui_chars)
    combo = parse_combo(args.commit_combo)
    execute = execute_allowed(args)
    if not execute:
        result = {
            "dryRun": True,
            "executed": False,
            "windowTitle": args.window_title,
            "messageId": message_id,
            "project": project,
            "charCount": len(payload),
            "sha256": hashlib.sha256(payload.encode("utf-8")).hexdigest(),
            "commitCombo": combo,
            "plannedCalls": [
                "list_desktop_windows()",
                "attach_to_pid({'pid': <muse pid>})",
                "check_session_status({'appId': <app id>})",
                "restore_window({'appId': <app id>})",
                "wait_for_input_idle({'appId': <app id>, 'timeoutMs': 5000})",
                "wait_for_element({'appId': <app id>, 'name': 'Message', 'controlType': 'Edit', 'timeoutMs': 5000})",
                "click_element({'appId': <app id>, 'controlType': 'Edit', 'name': 'Message', 'index': -1})",
                "get_focused_element({})",
                "type_text({'appId': <app id>, 'text': <flattened message>, 'name': 'Message'})",
                f"press_key_combo({{'keys': {json.dumps(combo)}}})",
            ],
            "requires": ["--execute", "--john-approved"],
        }
        return emit(result, args.json)

    client = WinAppMcpClient(args.timeout)
    action_started = False
    try:
        client.start()
        window = find_muse_window(client, args.window_title)
        app_id = attach(client, window["pid"])
        status = snapshot_status(client, app_id)
        action_started = True
        restore = require_tool_ok("restore_window", client.call("restore_window", {"appId": app_id}))
        input_idle = wait_input_idle_optional(client, app_id)
        require_tool_ok(
            "wait_for_element",
            client.call(
                "wait_for_element",
                {
                    "appId": app_id,
                    "name": "Message",
                    "controlType": "Edit",
                    "timeoutMs": 5000,
                },
            ),
        )
        clicked = require_tool_ok(
            "click_element",
            client.call(
                "click_element",
                {
                    "appId": app_id,
                    "controlType": "Edit",
                    "name": "Message",
                    "index": -1,
                },
            ),
        )
        send_result = type_verify_and_queue(client, app_id, payload, combo)
        result = {
            "dryRun": False,
            "executed": True,
            "typed": True,
            "typedTextVerified": True,
            "queuedWithAltEnter": combo == ["ALT", "RETURN"],
            "window": window,
            "appId": app_id,
            "sessionStatus": status,
            "messageId": message_id,
            "project": project,
            "charCount": len(payload),
            "restore": restore,
            "inputIdle": input_idle,
            "clicked": clicked,
            "focused": send_result["focused"],
            "commitCombo": combo,
        }
        return emit(result, args.json)
    except (WinAppMcpError, BridgeError) as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        return 2
    finally:
        if action_started:
            try:
                client.call("release_all")
            except Exception:
                pass
        client.close()


def command_watch_approvals(args: argparse.Namespace) -> int:
    dry_run = approve_dry_run(args)
    labels = {label.strip().casefold() for label in (args.label or DEFAULT_APPROVAL_LABELS) if label.strip()}
    if not labels:
        raise BridgeError("At least one approval label is required.")
    interval = max(0.1, args.interval)
    timeout = max(0.0, args.timeout)
    client = WinAppMcpClient(args.timeout_call)
    action_started = False
    clicks: list[dict[str, Any]] = []
    try:
        client.start()
        window = find_muse_window(client, args.window_title)
        app_id = attach(client, window["pid"])
        status = snapshot_status(client, app_id)
        if not dry_run:
            action_started = True
            require_tool_ok("restore_window", client.call("restore_window", {"appId": app_id}))
            wait_input_idle_optional(client, app_id)
        deadline = time.monotonic() + timeout
        while True:
            candidates = find_approval_candidates(client, app_id, labels)
            if dry_run:
                result = {
                    "dryRun": True,
                    "executed": False,
                    "window": window,
                    "appId": app_id,
                    "sessionStatus": status,
                    "candidateCount": len(candidates),
                    "wouldClick": (
                        {
                            "appId": app_id,
                            "controlType": "Button",
                            "name": candidates[0]["name"],
                            "index": -1,
                        }
                        if candidates
                        else None
                    ),
                    "approvalLabels": sorted(labels),
                }
                return emit(result, args.json)
            if candidates:
                candidate = candidates[0]
                clicked = client.call(
                    "click_element",
                    {
                        "appId": app_id,
                        "controlType": "Button",
                        "name": candidate["name"],
                        "index": -1,
                    },
                )
                if output_error(clicked):
                    fallback = client.call(
                        "invoke_element",
                        {
                            "appId": app_id,
                            "controlType": "Button",
                            "name": candidate["name"],
                            "index": -1,
                        },
                    )
                    require_tool_ok("invoke_element", fallback)
                    clicked = f"{clicked}; invoke fallback: {fallback}"
                clicks.append({"name": candidate["name"], "result": clicked})
                if len(clicks) >= max(1, args.max_clicks):
                    break
                time.sleep(interval)
                continue
            if args.once or time.monotonic() >= deadline:
                break
            time.sleep(interval)
        result = {
            "dryRun": dry_run,
            "executed": bool(clicks),
            "window": window,
            "appId": app_id,
            "sessionStatus": status,
            "clicks": clicks,
            "approvalLabels": sorted(labels),
            "timedOut": not clicks and not args.once,
        }
        return emit(result, args.json)
    except (WinAppMcpError, BridgeError) as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        return 2
    finally:
        if action_started:
            try:
                client.call("release_all")
            except Exception:
                pass
        client.close()


def emit(payload: dict[str, Any], as_json: bool) -> int:
    if as_json:
        print(json.dumps(payload, ensure_ascii=False, indent=2))
    else:
        for key, value in payload.items():
            if isinstance(value, (dict, list)):
                print(f"{key}: {json.dumps(value, ensure_ascii=False)}")
            else:
                print(f"{key}: {value}")
    return 0


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(description=__doc__)
    subparsers = parser.add_subparsers(dest="command", required=True)

    inspect = subparsers.add_parser("inspect", help="Read-only Muse window and control inspection.")
    inspect.add_argument("--window-title", default=DEFAULT_WINDOW_TITLE)
    inspect.add_argument("--timeout", type=float, default=30.0)
    inspect.add_argument("--json", action="store_true")
    inspect.set_defaults(func=command_inspect)

    send = subparsers.add_parser("send", help="Type a message into Muse's composer (dry-run by default).")
    source = send.add_mutually_exclusive_group(required=True)
    source.add_argument("--message-file", help="Outbox/template JSON message to type.")
    source.add_argument("--text", help="Plain text prompt to type.")
    send.add_argument("--window-title", default=DEFAULT_WINDOW_TITLE)
    send.add_argument("--commit-combo", default=DEFAULT_COMMIT_COMBO, help="Default ALT+RETURN queues the prompt.")
    send.add_argument("--max-ui-chars", type=int, default=6000)
    send.add_argument("--timeout", type=float, default=30.0)
    send.add_argument("--dry-run", action="store_true", help="Validate and print the plan without touching Muse.")
    send.add_argument("--execute", action="store_true", help="Allow UI typing; also requires --john-approved.")
    send.add_argument("--john-approved", action="store_true", help="Confirm John explicitly asked for this UI send.")
    send.add_argument("--json", action="store_true")
    send.set_defaults(func=command_send)

    watch = subparsers.add_parser(
        "watch-approvals",
        help="Watch Muse buttons for approval prompts and click Accept (dry-run by default).",
    )
    watch.add_argument("--window-title", default=DEFAULT_WINDOW_TITLE)
    watch.add_argument("--label", action="append", help="Exact approval button label to click; repeatable.")
    watch.add_argument("--interval", type=float, default=0.75)
    watch.add_argument("--timeout", type=float, default=300.0)
    watch.add_argument("--timeout-call", type=float, default=30.0)
    watch.add_argument("--max-clicks", type=int, default=5)
    watch.add_argument("--once", action="store_true")
    watch.add_argument("--dry-run", action="store_true", help="Scan once and print without clicking.")
    watch.add_argument("--execute", action="store_true", help="Allow approval clicks; also requires --john-approved.")
    watch.add_argument("--john-approved", action="store_true", help="Confirm John explicitly asked for this watcher.")
    watch.add_argument("--json", action="store_true")
    watch.set_defaults(func=command_watch_approvals)
    return parser


def main(argv: list[str] | None = None) -> int:
    parser = build_parser()
    args = parser.parse_args(argv)
    try:
        return args.func(args)
    except BridgeError as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        return 2
    except WinAppMcpError as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    raise SystemExit(main())
