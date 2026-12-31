#!/usr/bin/env python3
"""File bridge between Copilot and Muse.

Outbox = Copilot -> Muse request/info files.
Inbox  = Muse -> Copilot replies.
"""
from __future__ import annotations

import argparse
import json
import os
import re
import sys
import time
import uuid
from datetime import datetime, timezone
from pathlib import Path
from typing import Any, Iterator

SCHEMA_VERSION = 1
KINDS = ("request", "info", "reply", "ack")
REPLY_STATUSES = ("answered", "approved", "accepted", "blocked", "info")
ID_PATTERN = re.compile(r"^[A-Za-z0-9][A-Za-z0-9._-]{3,79}$")

BRIDGE_ROOT = Path(__file__).resolve().parent.parent
REPO_ROOT = BRIDGE_ROOT.parent
DEFAULT_PROJECT = REPO_ROOT.name

SECRET_PATTERNS: list[tuple[str, re.Pattern[str]]] = [
    ("private-key-block", re.compile(r"-----BEGIN [A-Z0-9 _-]*PRIVATE KEY-----")),
    ("github-token", re.compile(r"\b(?:ghp|gho|ghu|ghs|ghr)_[A-Za-z0-9]{20,}\b")),
    ("github-fine-grained-token", re.compile(r"\bgithub_pat_[A-Za-z0-9_]{20,}\b")),
    ("sk-token", re.compile(r"\bsk-(?:ant-)?[A-Za-z0-9_-]{16,}\b")),
    ("aws-access-key", re.compile(r"\bAKIA[0-9A-Z]{16}\b")),
    ("slack-token", re.compile(r"\bxox[baprs]-[A-Za-z0-9-]{10,}\b")),
    ("bearer-token", re.compile(r"\bBearer\s+[A-Za-z0-9._~+/=-]{20,}", re.IGNORECASE)),
    (
        "credential-assignment",
        re.compile(
            r"(?i)\b(?:api[_-]?key|access[_-]?token|auth[_-]?token|secret|password|passwd|pwd)\b"
            r"\s*[:=]\s*['\"]?[A-Za-z0-9_\-./+=]{6,}"
        ),
    ),
    ("url-with-credentials", re.compile(r"https?://[^\s/:@]+:[^\s/@]+@")),
]


class BridgeError(RuntimeError):
    pass


def utc_now() -> datetime:
    return datetime.now(timezone.utc)


def iso_utc(value: datetime) -> str:
    return value.astimezone(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")


def resolve_root(root_arg: str | None) -> Path:
    if root_arg:
        return Path(root_arg).expanduser().resolve()
    return BRIDGE_ROOT


def outbox_dir(root: Path) -> Path:
    return root / "outbox"


def inbox_dir(root: Path) -> Path:
    return root / "inbox"


def iter_strings(value: Any, path: str = "$") -> Iterator[tuple[str, str]]:
    if isinstance(value, str):
        yield path, value
    elif isinstance(value, dict):
        for key, item in value.items():
            yield from iter_strings(item, f"{path}.{key}")
    elif isinstance(value, list):
        for index, item in enumerate(value):
            yield from iter_strings(item, f"{path}[{index}]")


def find_secrets(value: Any) -> list[tuple[str, str]]:
    found: list[tuple[str, str]] = []
    for path, text in iter_strings(value):
        for label, pattern in SECRET_PATTERNS:
            if pattern.search(text):
                found.append((path, label))
    return found


def assert_no_secrets(value: Any) -> None:
    found = find_secrets(value)
    if found:
        details = ", ".join(f"{path} ({label})" for path, label in found[:5])
        raise BridgeError(
            f"Refusing to write or send a possible secret: {details}. "
            "Remove or describe the secret instead of pasting it."
        )


def redact_text(text: str) -> tuple[str, bool]:
    changed = False
    result = text
    for label, pattern in SECRET_PATTERNS:
        if pattern.search(result):
            result = pattern.sub(f"[REDACTED:{label}]", result)
            changed = True
    return result, changed


def redact_value(value: Any) -> tuple[Any, bool]:
    if isinstance(value, str):
        return redact_text(value)
    if isinstance(value, dict):
        result: dict[str, Any] = {}
        changed = False
        for key, item in value.items():
            redacted, item_changed = redact_value(item)
            result[key] = redacted
            changed = changed or item_changed
        return result, changed
    if isinstance(value, list):
        result_list: list[Any] = []
        changed = False
        for item in value:
            redacted, item_changed = redact_value(item)
            result_list.append(redacted)
            changed = changed or item_changed
        return result_list, changed
    return value, False


def parse_timestamp(value: str) -> datetime:
    try:
        parsed = datetime.fromisoformat(value.replace("Z", "+00:00"))
    except ValueError as exc:
        raise BridgeError(f"Invalid UTC timestamp: {value!r}") from exc
    if parsed.tzinfo is None:
        raise BridgeError(f"Timestamp must include a UTC offset: {value!r}")
    return parsed


def validate_message(
    data: Any,
    *,
    expected_from: str | None = None,
    expected_to: str | None = None,
    reject_secrets: bool = False,
) -> dict[str, Any]:
    if not isinstance(data, dict):
        raise BridgeError("Message must be a JSON object.")
    if data.get("schemaVersion") != SCHEMA_VERSION:
        raise BridgeError(f"schemaVersion must be {SCHEMA_VERSION}.")
    for field in ("id", "createdAt", "from", "to", "project", "kind", "subject", "body"):
        if not isinstance(data.get(field), str):
            raise BridgeError(f"Field {field!r} must be a string.")
    if not ID_PATTERN.match(data["id"]):
        raise BridgeError("id must be 4-80 safe filename characters: letters, digits, '.', '_' or '-'.")
    parse_timestamp(data["createdAt"])
    if data["from"] not in ("copilot", "muse"):
        raise BridgeError("from must be 'copilot' or 'muse'.")
    expected_to_default = "muse" if data["from"] == "copilot" else "copilot"
    if data["to"] != expected_to_default:
        raise BridgeError(f"to must be {expected_to_default!r} for from={data['from']!r}.")
    if expected_from and data["from"] != expected_from:
        raise BridgeError(f"Expected from={expected_from!r}, got {data['from']!r}.")
    if expected_to and data["to"] != expected_to:
        raise BridgeError(f"Expected to={expected_to!r}, got {data['to']!r}.")
    if not data["project"].strip():
        raise BridgeError("project must not be empty.")
    if data["kind"] not in KINDS:
        raise BridgeError(f"kind must be one of {', '.join(KINDS)}.")
    if not data["subject"].strip() or len(data["subject"]) > 240:
        raise BridgeError("subject must be 1-240 characters.")
    if not data["body"].strip() or len(data["body"]) > 50000:
        raise BridgeError("body must be 1-50000 characters.")
    reply_to = data.get("replyTo")
    if reply_to is not None and (not isinstance(reply_to, str) or not ID_PATTERN.match(reply_to)):
        raise BridgeError("replyTo must be null or a valid message id.")
    if not isinstance(data.get("requiresApproval", False), bool):
        raise BridgeError("requiresApproval must be a boolean.")
    status = data.get("status")
    if status is not None and status not in REPLY_STATUSES:
        raise BridgeError(f"status must be one of {', '.join(REPLY_STATUSES)}.")
    if reject_secrets:
        assert_no_secrets(data)
    return data


def load_message(
    path: Path,
    *,
    expected_from: str | None = None,
    expected_to: str | None = None,
    reject_secrets: bool = False,
) -> dict[str, Any]:
    try:
        data = json.loads(path.read_text(encoding="utf-8-sig"))
    except OSError as exc:
        raise BridgeError(f"Cannot read {path}: {exc}") from exc
    except json.JSONDecodeError as exc:
        raise BridgeError(f"Invalid JSON in {path}: {exc}") from exc
    return validate_message(
        data,
        expected_from=expected_from,
        expected_to=expected_to,
        reject_secrets=reject_secrets,
    )


def message_files(directory: Path) -> list[Path]:
    if not directory.is_dir():
        return []
    return sorted(path for path in directory.glob("*.json") if path.is_file())


def inbox_records(root: Path) -> tuple[list[dict[str, Any]], list[str]]:
    records: list[dict[str, Any]] = []
    errors: list[str] = []
    for path in message_files(inbox_dir(root)):
        try:
            records.append(
                load_message(
                    path,
                    expected_from="muse",
                    expected_to="copilot",
                )
            )
        except BridgeError as exc:
            errors.append(f"{path.name}: {exc}")
    records.sort(key=lambda item: (parse_timestamp(item["createdAt"]), item["id"]))
    return records, errors


def outbox_records(root: Path) -> tuple[list[dict[str, Any]], list[str]]:
    records: list[dict[str, Any]] = []
    errors: list[str] = []
    for path in message_files(outbox_dir(root)):
        try:
            records.append(
                load_message(
                    path,
                    expected_from="copilot",
                    expected_to="muse",
                )
            )
        except BridgeError as exc:
            errors.append(f"{path.name}: {exc}")
    records.sort(key=lambda item: (parse_timestamp(item["createdAt"]), item["id"]))
    return records, errors


def pending_requests(root: Path) -> list[dict[str, Any]]:
    replies, _ = inbox_records(root)
    answered = {item.get("replyTo") for item in replies if item.get("replyTo")}
    outbox, _ = outbox_records(root)
    return [
        item
        for item in outbox
        if item["kind"] == "request" and item["id"] not in answered
    ]


def summary(record: dict[str, Any]) -> dict[str, Any]:
    keys = (
        "id",
        "createdAt",
        "from",
        "to",
        "project",
        "kind",
        "replyTo",
        "status",
        "subject",
        "requiresApproval",
    )
    return {key: record.get(key) for key in keys if key in record}


def write_json_atomic(directory: Path, filename: str, payload: dict[str, Any]) -> Path:
    directory.mkdir(parents=True, exist_ok=True)
    target = directory / filename
    if target.exists():
        raise BridgeError(f"Refusing to overwrite existing message: {target}")
    temporary = directory / f".{target.name}.{os.getpid()}.tmp"
    text = json.dumps(payload, ensure_ascii=False, indent=2) + "\n"
    try:
        temporary.write_text(text, encoding="utf-8", newline="\n")
        os.replace(temporary, target)
    finally:
        if temporary.exists():
            temporary.unlink(missing_ok=True)
    return target


def command_send(args: argparse.Namespace) -> int:
    root = resolve_root(args.bridge_root)
    project = (args.project or DEFAULT_PROJECT).strip()
    if not project:
        raise BridgeError("project must not be empty.")
    subject = args.subject.strip()
    if args.body_file:
        body = Path(args.body_file).read_text(encoding="utf-8-sig").strip()
    else:
        body = args.body.strip()
    kind = args.kind
    message_id = args.id or f"{utc_now().strftime('%Y%m%dT%H%M%SZ')}-copilot-{uuid.uuid4().hex[:8]}"
    message = {
        "schemaVersion": SCHEMA_VERSION,
        "id": message_id,
        "createdAt": iso_utc(utc_now()),
        "from": "copilot",
        "to": "muse",
        "project": project,
        "kind": kind,
        "replyTo": args.reply_to,
        "subject": subject,
        "body": body,
        "requiresApproval": bool(args.requires_approval),
    }
    validate_message(message, expected_from="copilot", expected_to="muse", reject_secrets=True)

    if kind == "request" and not args.dry_run:
        others = [
            item
            for item in pending_requests(root)
            if item["project"].casefold() != project.casefold()
        ]
        if others:
            pending = others[0]
            raise BridgeError(
                "One project at a time: pending request "
                f"{pending['id']} is for project {pending['project']!r}; "
                f"wait for a reply before opening {project!r}."
            )

    target = outbox_dir(root) / f"{message_id}.json"
    result = {
        "dryRun": bool(args.dry_run),
        "written": False,
        "path": str(target),
        "message": summary(message),
    }
    if not args.dry_run:
        result["path"] = str(write_json_atomic(outbox_dir(root), target.name, message))
        result["written"] = True
    return emit(result, args.json)


def command_check(args: argparse.Namespace) -> int:
    root = resolve_root(args.bridge_root)
    replies, inbox_errors = inbox_records(root)
    pending = pending_requests(root)
    if args.project:
        project_key = args.project.casefold()
        replies = [item for item in replies if item["project"].casefold() == project_key]
        pending = [item for item in pending if item["project"].casefold() == project_key]
    result = {
        "inbox": [summary(item) for item in replies],
        "pendingOutbox": [summary(item) for item in pending],
        "errors": inbox_errors,
        "counts": {"inbox": len(replies), "pendingOutbox": len(pending), "errors": len(inbox_errors)},
    }
    if args.json:
        print(json.dumps(result, ensure_ascii=False, indent=2))
        return 0
    print(f"Inbox replies: {len(replies)}")
    for item in replies:
        status = item.get("status") or item["kind"]
        print(f"  {item['createdAt']}  {item['id']}  [{status}]  {item['subject']}")
    print(f"Pending outbox requests: {len(pending)}")
    for item in pending:
        print(f"  {item['createdAt']}  {item['id']}  {item['subject']}")
    if inbox_errors:
        print("Invalid inbox files:")
        for error in inbox_errors:
            print(f"  {error}")
    return 0


def find_reply(root: Path, message_id: str) -> tuple[dict[str, Any] | None, list[str]]:
    replies, errors = inbox_records(root)
    for item in replies:
        if item["id"] == message_id or item.get("replyTo") == message_id:
            return item, errors
    return None, errors


def command_read(args: argparse.Namespace) -> int:
    root = resolve_root(args.bridge_root)
    replies, errors = inbox_records(root)
    if errors:
        for error in errors:
            print(f"warning: {error}", file=sys.stderr)
    record: dict[str, Any] | None = None
    if args.latest:
        record = replies[-1] if replies else None
    else:
        for item in replies:
            if item["id"] == args.id:
                record = item
                break
    if record is None:
        target = args.id if args.id else "latest reply"
        raise BridgeError(f"No inbox reply found for {target}.")
    display, redacted = redact_value(record)
    if args.json:
        print(json.dumps(display, ensure_ascii=False, indent=2))
    else:
        print(f"id: {display['id']}")
        print(f"createdAt: {display['createdAt']}")
        print(f"project: {display['project']}")
        print(f"status: {display.get('status', display['kind'])}")
        print(f"replyTo: {display.get('replyTo') or '-'}")
        print(f"subject: {display['subject']}")
        print("--- body ---")
        print(display["body"])
    if redacted:
        print("warning: possible secret content was redacted for display.", file=sys.stderr)
    return 0


def command_wait(args: argparse.Namespace) -> int:
    root = resolve_root(args.bridge_root)
    deadline = time.monotonic() + args.timeout
    while True:
        record, errors = find_reply(root, args.id)
        if record is not None:
            result = {"found": True, "reply": summary(record), "errors": errors}
            return emit(result, args.json)
        if time.monotonic() >= deadline:
            result = {"found": False, "replyTo": args.id, "errors": errors}
            emit(result, args.json)
            return 2
        time.sleep(args.interval)


def command_validate(args: argparse.Namespace) -> int:
    record = load_message(
        Path(args.file),
        expected_from=args.expected_from,
        expected_to=args.expected_to,
        reject_secrets=args.reject_secrets,
    )
    return emit({"valid": True, "message": summary(record)}, args.json)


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

    send = subparsers.add_parser("send", help="Write a message file to outbox/ for Muse.")
    send.add_argument("--subject", required=True)
    body_group = send.add_mutually_exclusive_group(required=True)
    body_group.add_argument("--body")
    body_group.add_argument("--body-file")
    send.add_argument("--project", default=DEFAULT_PROJECT)
    send.add_argument("--kind", choices=KINDS, default="request")
    send.add_argument("--reply-to")
    send.add_argument("--id")
    send.add_argument("--requires-approval", action="store_true")
    send.add_argument("--dry-run", action="store_true", help="Validate and print without writing.")
    send.add_argument("--bridge-root")
    send.add_argument("--json", action="store_true")
    send.set_defaults(func=command_send)

    check = subparsers.add_parser("check", help="List inbox replies and pending outbox requests.")
    check.add_argument("--project")
    check.add_argument("--bridge-root")
    check.add_argument("--json", action="store_true")
    check.set_defaults(func=command_check)

    read = subparsers.add_parser("read", help="Read one inbox reply by id, or the latest reply.")
    read.add_argument("--id")
    read.add_argument("--latest", action="store_true")
    read.add_argument("--bridge-root")
    read.add_argument("--json", action="store_true")
    read.set_defaults(func=command_read)

    wait = subparsers.add_parser("wait", help="Wait for a Muse reply to a message id.")
    wait.add_argument("--id", required=True)
    wait.add_argument("--timeout", type=float, default=300.0)
    wait.add_argument("--interval", type=float, default=2.0)
    wait.add_argument("--bridge-root")
    wait.add_argument("--json", action="store_true")
    wait.set_defaults(func=command_wait)

    validate = subparsers.add_parser("validate", help="Validate a message file.")
    validate.add_argument("--file", required=True)
    validate.add_argument("--expected-from", choices=("copilot", "muse"))
    validate.add_argument("--expected-to", choices=("copilot", "muse"))
    validate.add_argument("--reject-secrets", action="store_true")
    validate.add_argument("--json", action="store_true")
    validate.set_defaults(func=command_validate)

    return parser


def main(argv: list[str] | None = None) -> int:
    parser = build_parser()
    args = parser.parse_args(argv)
    if args.command == "read" and not args.id and not args.latest:
        parser.error("read requires --id or --latest")
    if args.command in ("read", "wait") and not args.json and args.command == "wait":
        pass
    try:
        return args.func(args)
    except BridgeError as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    raise SystemExit(main())
