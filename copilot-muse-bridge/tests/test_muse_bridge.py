"""Dry-run tests for the Copilot-Muse file and UI bridges."""
from __future__ import annotations

import contextlib
import io
import json
import sys
import tempfile
import unittest
from pathlib import Path

BRIDGE_ROOT = Path(__file__).resolve().parents[1]
SCRIPTS = BRIDGE_ROOT / "scripts"
sys.path.insert(0, str(SCRIPTS))

import muse_bridge  # noqa: E402
import muse_winapp  # noqa: E402


def run_bridge(argv: list[str]) -> tuple[int, str, str]:
    stdout = io.StringIO()
    stderr = io.StringIO()
    with contextlib.redirect_stdout(stdout), contextlib.redirect_stderr(stderr):
        code = muse_bridge.main(argv)
    return code, stdout.getvalue(), stderr.getvalue()


def run_winapp(argv: list[str]) -> tuple[int, str, str]:
    stdout = io.StringIO()
    stderr = io.StringIO()
    with contextlib.redirect_stdout(stdout), contextlib.redirect_stderr(stderr):
        code = muse_winapp.main(argv)
    return code, stdout.getvalue(), stderr.getvalue()


class FileBridgeTests(unittest.TestCase):
    def test_send_dry_run_does_not_write(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            code, stdout, _ = run_bridge(
                [
                    "send",
                    "--bridge-root",
                    temp,
                    "--subject",
                    "Dry run",
                    "--body",
                    "No file should be created.",
                    "--dry-run",
                    "--json",
                ]
            )
            self.assertEqual(code, 0)
            payload = json.loads(stdout)
            self.assertTrue(payload["dryRun"])
            self.assertFalse(payload["written"])
            self.assertEqual(list((Path(temp) / "outbox").glob("*.json")), [])

    def test_send_writes_valid_message_and_refuses_secret(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            code, stdout, _ = run_bridge(
                [
                    "send",
                    "--bridge-root",
                    temp,
                    "--subject",
                    "Hello Muse",
                    "--body",
                    "Please review the synthetic fixture.",
                    "--json",
                ]
            )
            self.assertEqual(code, 0)
            payload = json.loads(stdout)
            self.assertTrue(payload["written"])
            message_path = Path(payload["path"])
            self.assertTrue(message_path.exists())
            message = json.loads(message_path.read_text(encoding="utf-8"))
            self.assertEqual(message["from"], "copilot")
            self.assertEqual(message["to"], "muse")
            self.assertEqual(message["project"], "MTM_WinUI3_Library")

            bad_code, _, stderr = run_bridge(
                [
                    "send",
                    "--bridge-root",
                    temp,
                    "--subject",
                    "Secret test",
                    "--body",
                    "password: super-secret-value-123",
                    "--json",
                ]
            )
            self.assertEqual(bad_code, 2)
            self.assertIn("possible secret", stderr)
            self.assertNotIn("super-secret-value-123", stderr)
            self.assertEqual(len(list((Path(temp) / "outbox").glob("*.json"))), 1)

    def test_one_project_at_a_time_blocks_other_pending_request(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            first_code, first_out, _ = run_bridge(
                [
                    "send",
                    "--bridge-root",
                    temp,
                    "--project",
                    "ProjectA",
                    "--subject",
                    "A request",
                    "--body",
                    "Work for project A.",
                    "--json",
                ]
            )
            self.assertEqual(first_code, 0)
            first_id = json.loads(first_out)["message"]["id"]

            blocked_code, _, blocked_err = run_bridge(
                [
                    "send",
                    "--bridge-root",
                    temp,
                    "--project",
                    "ProjectB",
                    "--subject",
                    "B request",
                    "--body",
                    "Work for project B.",
                    "--json",
                ]
            )
            self.assertEqual(blocked_code, 2)
            self.assertIn("One project at a time", blocked_err)

            inbox = Path(temp) / "inbox"
            inbox.mkdir(parents=True, exist_ok=True)
            reply = {
                "schemaVersion": 1,
                "id": "20261231T104500Z-muse-reply0001",
                "createdAt": "2026-12-31T10:45:00Z",
                "from": "muse",
                "to": "copilot",
                "project": "ProjectA",
                "kind": "reply",
                "replyTo": first_id,
                "status": "answered",
                "subject": "Re: A request",
                "body": "Completed A.",
                "requiresApproval": False,
            }
            (inbox / f"{reply['id']}.json").write_text(json.dumps(reply), encoding="utf-8")

            allowed_code, _, _ = run_bridge(
                [
                    "send",
                    "--bridge-root",
                    temp,
                    "--project",
                    "ProjectB",
                    "--subject",
                    "B request",
                    "--body",
                    "Work for project B after A replied.",
                    "--json",
                ]
            )
            self.assertEqual(allowed_code, 0)

    def test_check_read_and_wait_redact_and_find_replies(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            inbox = root / "inbox"
            inbox.mkdir(parents=True, exist_ok=True)
            secret = "ghp_" + "A" * 24
            reply = {
                "schemaVersion": 1,
                "id": "20261231T104500Z-muse-reply0002",
                "createdAt": "2026-12-31T10:45:00Z",
                "from": "muse",
                "to": "copilot",
                "project": "MTM_WinUI3_Library",
                "kind": "reply",
                "replyTo": "20261231T103000Z-copilot-a1b2c3d4",
                "status": "answered",
                "subject": "Re: Hello",
                "body": f"Done. token={secret}",
                "requiresApproval": False,
            }
            (inbox / f"{reply['id']}.json").write_text(json.dumps(reply), encoding="utf-8")

            check_code, check_out, _ = run_bridge(["check", "--bridge-root", temp, "--json"])
            self.assertEqual(check_code, 0)
            summary = json.loads(check_out)
            self.assertEqual(summary["counts"]["inbox"], 1)
            self.assertNotIn("body", summary["inbox"][0])

            read_code, read_out, read_err = run_bridge(
                ["read", "--bridge-root", temp, "--latest", "--json"]
            )
            self.assertEqual(read_code, 0)
            display = json.loads(read_out)
            self.assertIn("[REDACTED:github-token]", display["body"])
            self.assertNotIn(secret, read_out)
            self.assertIn("redacted", read_err)

            wait_code, wait_out, _ = run_bridge(
                [
                    "wait",
                    "--bridge-root",
                    temp,
                    "--id",
                    "20261231T103000Z-copilot-a1b2c3d4",
                    "--timeout",
                    "0.1",
                    "--json",
                ]
            )
            self.assertEqual(wait_code, 0)
            self.assertTrue(json.loads(wait_out)["found"])

    def test_templates_validate(self) -> None:
        templates = BRIDGE_ROOT / "templates"
        message = muse_bridge.load_message(
            templates / "message.template.json",
            expected_from="copilot",
            expected_to="muse",
            reject_secrets=True,
        )
        reply = muse_bridge.load_message(
            templates / "reply.template.json",
            expected_from="muse",
            expected_to="copilot",
            reject_secrets=True,
        )
        self.assertEqual(message["kind"], "request")
        self.assertEqual(reply["kind"], "reply")
        self.assertEqual(reply["replyTo"], message["id"])


class WinAppDryRunTests(unittest.TestCase):
    def _make_message(self, temp: Path) -> Path:
        code, stdout, _ = run_bridge(
            [
                "send",
                "--bridge-root",
                str(temp),
                "--subject",
                "Live prompt dry-run",
                "--body",
                "Please inspect the synthetic fixture.",
                "--json",
            ]
        )
        self.assertEqual(code, 0)
        return Path(json.loads(stdout)["path"])

    def test_send_dry_run_has_no_ui_calls_or_body_echo(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            message_path = self._make_message(Path(temp))
            code, stdout, stderr = run_winapp(
                ["send", "--message-file", str(message_path), "--dry-run", "--json"]
            )
            self.assertEqual(code, 0, stderr)
            payload = json.loads(stdout)
            self.assertTrue(payload["dryRun"])
            self.assertFalse(payload["executed"])
            self.assertNotIn("Please inspect the synthetic fixture", stdout)
            self.assertTrue(any("list_desktop_windows" in call for call in payload["plannedCalls"]))

    def test_execute_requires_explicit_john_approval(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            message_path = self._make_message(Path(temp))
            code, _, stderr = run_winapp(
                ["send", "--message-file", str(message_path), "--execute", "--json"]
            )
            self.assertEqual(code, 2)
            self.assertIn("explicit approval", stderr)
            self.assertIn("--john-approved", stderr)

            code_watch, _, stderr_watch = run_winapp(
                ["watch-approvals", "--execute", "--json"]
            )
            self.assertEqual(code_watch, 2)
            self.assertIn("explicit approval", stderr_watch)

    def test_parsers(self) -> None:
        windows = muse_winapp.parse_windows(
            '  "New notification" | PID=39032 | AutomationId="  '
            '"Muse" | PID=24624 | AutomationId="  '
            '"Visual Studio Code" | PID=45692 | AutomationId='
        )
        self.assertEqual(
            windows,
            [
                {"title": "New notification", "pid": 39032},
                {"title": "Muse", "pid": 24624},
                {"title": "Visual Studio Code", "pid": 45692},
            ],
        )
        elements = muse_winapp.parse_elements(
            'Found 2 element(s):\n'
            '  [Edit] name="Message" class="text"\n'
            '  [Button] id="Accept" name="Accept" [DISABLED]\n'
        )
        self.assertEqual(elements[0]["controlType"], "Edit")
        self.assertEqual(elements[0]["name"], "Message")
        self.assertTrue(elements[1]["disabled"])

    def test_secret_refused_in_ui_text(self) -> None:
        code, _, stderr = run_winapp(
            ["send", "--text", "token=ghp_" + "B" * 24, "--dry-run", "--json"]
        )
        self.assertEqual(code, 2)
        self.assertIn("possible secret", stderr)

    def test_approval_candidates_are_exact_and_enabled_only(self) -> None:
        class FakeClient:
            def call(self, tool: str, arguments: dict[str, object]) -> str:
                self.tool = tool
                label = arguments["name"]
                if label == "accept":
                    return (
                        "Found 2 matching element(s):\n"
                        '  [Button] name="Accept"\n'
                        '  [Button] name="Accept all" [DISABLED]\n'
                    )
                return "No matching elements found."

        candidates = muse_winapp.find_approval_candidates(
            FakeClient(), "app_test", {"accept", "approve"}
        )
        self.assertEqual([item["name"] for item in candidates], ["Accept"])

    def test_pane_focus_is_expected_and_verified_text_queues(self) -> None:
        class FakeClient:
            def __init__(self, observed_text: str) -> None:
                self.calls: list[str] = []
                self.observed_text = observed_text

            def call(self, tool: str, arguments: dict[str, object] | None = None) -> str:
                self.calls.append(tool)
                if tool == "get_focused_element":
                    return (
                        '[Pane] AutomationId="" Name="" '
                        'Class="Microsoft.UI.Content.DesktopChildSiteBridge"'
                    )
                if tool == "type_text":
                    return 'Set text to "Hello Muse" in [Edit] "Message"'
                if tool == "read_element":
                    return (
                        "ControlType: Edit\n"
                        "AutomationId: \n"
                        "Name: Message\n"
                        "IsEnabled: True\n"
                        "IsOffscreen: False\n"
                        f"Text: {self.observed_text}\n"
                    )
                if tool == "press_key_combo":
                    return "Pressed combo: ALT+RETURN"
                raise AssertionError(f"Unexpected tool call: {tool}")

        good = FakeClient("Hello Muse")
        result = muse_winapp.type_verify_and_queue(good, "app_test", "Hello Muse", ["ALT", "RETURN"])
        self.assertIn("DesktopChildSiteBridge", result["focused"])
        self.assertEqual(
            good.calls, ["get_focused_element", "type_text", "read_element", "press_key_combo"]
        )

        mismatch = FakeClient("Different text")
        with self.assertRaises(muse_winapp.TypedMessageNotQueuedError) as raised:
            muse_winapp.type_verify_and_queue(mismatch, "app_test", "Hello Muse", ["ALT", "RETURN"])
        self.assertIn("Typed text verification failed", str(raised.exception))
        self.assertNotIn("press_key_combo", mismatch.calls)


if __name__ == "__main__":
    unittest.main()
