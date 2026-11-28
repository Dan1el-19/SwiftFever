"""Unit tests for SwiftFever upstream sync helpers and workflow structure.

Run: python tests/test_sync.py
"""

from __future__ import annotations

import pathlib
import sys
import tempfile

ROOT = pathlib.Path(__file__).resolve().parent.parent
if str(ROOT) not in sys.path:
    sys.path.insert(0, str(ROOT))

from tools.swiftfever_sync import (  # noqa: E402
    apply_sync_version,
    compute_next_version,
    format_conflict_issue,
    parse_version,
    read_version_from_text,
)

fails: list[str] = []


def check(cond: bool, what: str, detail: str = "") -> None:
    print(("ok   " if cond else "FAIL ") + what + (f" ({detail})" if detail and not cond else ""))
    if not cond:
        fails.append(what)


def test_version_helpers() -> None:
    check(parse_version("0.9.8") == (0, 9, 8), "parse_version parses 3-part version")
    check(parse_version("0.9.7.2") == (0, 9, 7, 2), "parse_version parses 4-part version")

    v1 = compute_next_version("0.9.8", "0.9.7.2")
    check(v1 == "0.9.8.1", "compute_next_version bumps base to .1 on new upstream release", f"got {v1!r}")

    v2 = compute_next_version("0.9.7", "0.9.7.2")
    check(v2 == "0.9.7.3", "compute_next_version increments 4th segment on same upstream base", f"got {v2!r}")

    v3 = compute_next_version("0.9.7", "0.9.7")
    check(v3 == "0.9.7.1", "compute_next_version adds .1 when fork had 3-part version", f"got {v3!r}")

    v4 = compute_next_version("0.9.7", "0.9.8.1")
    check(v4 == "0.9.8.2", "compute_next_version keeps newer fork base and increments patch", f"got {v4!r}")


def test_read_version_from_text() -> None:
    sample_crlf = '@echo off\r\nset "VERSION=0.9.8"\r\necho ok\r\n'
    sample_lf = '@echo off\nset "VERSION=0.9.7.2"\necho ok\n'
    check(read_version_from_text(sample_crlf) == "0.9.8", "read_version_from_text handles CRLF build.bat")
    check(read_version_from_text(sample_lf) == "0.9.7.2", "read_version_from_text handles LF build.bat")

    raised = False
    try:
        read_version_from_text("@echo off\necho no version here\n")
    except ValueError:
        raised = True
    check(raised, "read_version_from_text raises ValueError when VERSION is absent")


def test_apply_sync_version_tempdir() -> None:
    with tempfile.TemporaryDirectory() as tmp:
        root = pathlib.Path(tmp)
        (root / "launcher").mkdir(parents=True)
        (root / "mod" / "mpfever_1" / "content").mkdir(parents=True)
        (root / "docs").mkdir(parents=True)

        (root / "build.bat").write_bytes(b'@echo off\r\nset "VERSION=0.9.7.2"\r\n')
        (root / "launcher" / "MainForm.cs").write_bytes(
            b'\xef\xbb\xbfclass MainForm { public const string Version = "0.9.7.2"; }\r\n'
        )
        (root / "mod" / "mpfever_1" / "content" / "mpfever_common.lua").write_bytes(
            b'local C = {}\nC.MODVERSION = "0.9.7.2"\nreturn C\n'
        )
        (root / "docs" / "CHANGELOG.txt").write_bytes(
            b"MPFever - Changelog\r\n===================\r\n\r\n0.9.7.2 - 2026-11-28: Previous release\r\n"
        )

        apply_sync_version(
            "0.9.8.1",
            ["Fix crash on bus stop placement", "Improve relay reconnect"],
            "0.9.8",
            root=root,
        )

        bat = (root / "build.bat").read_bytes()
        cs = (root / "launcher" / "MainForm.cs").read_bytes()
        lua = (root / "mod" / "mpfever_1" / "content" / "mpfever_common.lua").read_bytes()
        chg = (root / "docs" / "CHANGELOG.txt").read_bytes()

        check(b'set "VERSION=0.9.8.1"' in bat and b"\r\n" in bat, "apply_sync_version updates build.bat keeping CRLF")
        check(
            cs.startswith(b"\xef\xbb\xbf") and b'Version = "0.9.8.1";' in cs,
            "apply_sync_version updates MainForm.cs keeping UTF-8 BOM",
        )
        check(
            b'C.MODVERSION = "0.9.8.1"' in lua and b"\r\n" not in lua,
            "apply_sync_version updates mpfever_common.lua keeping LF",
        )
        chg_text = chg.decode("utf-8")
        check(
            "0.9.8.1 - " in chg_text
            and "Sync with upstream MPFever 0.9.8" in chg_text
            and "  - Fix crash on bus stop placement" in chg_text
            and chg_text.index("0.9.8.1 - ") < chg_text.index("0.9.7.2 - "),
            "apply_sync_version prepends sync entry at top of docs/CHANGELOG.txt",
        )


def test_format_conflict_issue() -> None:
    body = format_conflict_issue(
        "abc1234..def5678",
        ["abc1234 Fix street piece handling", "def5678 Update build 40444 sigs"],
        ["mod/mpfever_1/content/mpfever_ui.script.lua", "launcher/MainForm.cs"],
    )
    check("abc1234..def5678" in body, "format_conflict_issue includes commit range")
    check("abc1234 Fix street piece handling" in body, "format_conflict_issue includes commits")
    check("mod/mpfever_1/content/mpfever_ui.script.lua" in body, "format_conflict_issue includes conflicting files")
    check("git rebase" in body and "dkdknight/MPFever.git" in body, "format_conflict_issue includes git rebase instructions")


def test_workflow_structure() -> None:
    wf_path = ROOT / ".github" / "workflows" / "swiftfever-upstream-sync.yml"
    check(wf_path.is_file(), "swiftfever-upstream-sync.yml exists")
    if not wf_path.is_file():
        return
    raw = wf_path.read_text(encoding="utf-8")
    check("\t" not in raw, "swiftfever-upstream-sync.yml contains no tab indentation")
    check("private-fast" not in raw, "swiftfever-upstream-sync.yml contains no private-fast references")

    for required in (
        "name: SwiftFever Upstream Sync",
        'cron: "0 */6 * * *"',
        "publish_mode:",
        "pr_or_draft",
        "auto_release",
        "detect-and-rebase:",
        "verify:",
        "publish:",
        "tools/swiftfever_sync.py",
        "cmd /c build.bat",
    ):
        check(required in raw, f"swiftfever-upstream-sync.yml contains {required!r}")

    try:
        import yaml  # type: ignore
    except ImportError:
        yaml = None

    if yaml is not None:
        parsed = yaml.safe_load(raw)
        # Note: PyYAML parses unquoted `on:` as boolean True in YAML 1.1
        on_block = parsed.get("on") if "on" in parsed else parsed.get(True)
        check(
            isinstance(parsed, dict)
            and parsed.get("name") == "SwiftFever Upstream Sync"
            and isinstance(on_block, dict)
            and "jobs" in parsed
            and set(["detect-and-rebase", "verify", "publish"]).issubset(parsed["jobs"].keys()),
            "swiftfever-upstream-sync.yml parses cleanly with PyYAML",
        )


def main() -> int:
    test_version_helpers()
    test_read_version_from_text()
    test_apply_sync_version_tempdir()
    test_format_conflict_issue()
    test_workflow_structure()
    print(f"\n{len(fails)} failure(s)" if fails else "\nall passed")
    return 1 if fails else 0


if __name__ == "__main__":
    sys.exit(main())
