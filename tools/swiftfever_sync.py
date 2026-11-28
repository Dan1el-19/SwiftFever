#!/usr/bin/env python3
"""Upstream sync version calculation, changelog update, and conflict issue formatting."""

from __future__ import annotations

import argparse
from datetime import date
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parent.parent

RE_BUILD_BAT = re.compile(r'^(set "VERSION=)([^"]+)(")', re.M)
RE_MAINFORM = re.compile(r'(public const string Version = ")([^"]+)(";)')
RE_MODCOMMON = re.compile(r'^(C\.MODVERSION = ")([^"]+)(")', re.M)
RE_CHANGELOG_TOP = re.compile(r"^(\d+\.\d+\.\d+\S*) - ", re.M)
RE_VALID_VER = re.compile(r"^\d+\.\d+\.\d+(?:\.\d+)?$")


def parse_version(s: str) -> tuple[int, ...]:
    """Parse a 3- or 4-part dotted version string into an integer tuple."""
    cleaned = s.strip()
    if not RE_VALID_VER.match(cleaned):
        raise ValueError(f"Invalid version '{s}' (expected X.Y.Z or X.Y.Z.W)")
    return tuple(int(part) for part in cleaned.split("."))


def read_version_from_text(build_bat_text: str) -> str:
    """Extract the VERSION value from build.bat file text."""
    normalized = build_bat_text.replace("\r\n", "\n")
    match = RE_BUILD_BAT.search(normalized)
    if not match:
        raise ValueError("Could not find VERSION in build.bat text")
    return match.group(2).strip()


def compute_next_version(upstream_ver: str, current_fork_ver: str) -> str:
    """Compute the next 4-part SwiftFever version from upstream and fork versions."""
    u_parts = parse_version(upstream_ver)
    f_parts = parse_version(current_fork_ver)
    u_base = u_parts[:3]
    f_base = f_parts[:3]
    if u_base > f_base:
        return f"{u_base[0]}.{u_base[1]}.{u_base[2]}.1"
    patch = (f_parts[3] if len(f_parts) >= 4 else 0) + 1
    return f"{f_base[0]}.{f_base[1]}.{f_base[2]}.{patch}"


def _read_text_preserve(path: Path) -> tuple[str, bool, str]:
    raw = path.read_bytes()
    eol = "\r\n" if b"\r\n" in raw else "\n"
    return raw.decode("utf-8-sig").replace("\r\n", "\n"), raw.startswith(b"\xef\xbb\xbf"), eol


def _write_text_preserve(path: Path, text: str, bom: bool, eol: str) -> None:
    out = text.replace("\n", eol).encode("utf-8")
    if bom:
        out = b"\xef\xbb\xbf" + out
    path.write_bytes(out)


def _replace_once(path: Path, pattern: re.Pattern[str], new_ver: str, label: str) -> None:
    txt, bom, eol = _read_text_preserve(path)
    updated, count = pattern.subn(rf"\g<1>{new_ver}\g<3>", txt, count=1)
    if count != 1:
        raise RuntimeError(f"Failed to update {label} in {path}")
    _write_text_preserve(path, updated, bom, eol)


def _build_sync_changelog_entry(new_ver: str, upstream_commits: list[str], upstream_ver: str) -> str:
    today = date.today().isoformat()
    cleaned = [c.strip() for c in upstream_commits if c and c.strip()]
    lines = [f"{new_ver} - {today}: Sync with upstream MPFever {upstream_ver.strip()}"]
    if cleaned:
        max_items = 8
        for commit in cleaned[:max_items]:
            lines.append(f"  - {commit}")
        if len(cleaned) > max_items:
            lines.append(f"  - ... and {len(cleaned) - max_items} more upstream commit(s).")
    else:
        lines.append("  - Merge latest upstream MPFever changes.")
    return "\n".join(lines) + "\n\n"


def _verify_versions(expected: str, root: Path) -> None:
    checks = {}
    targets = [
        ("build.bat", root / "build.bat", RE_BUILD_BAT, 2),
        ("launcher/MainForm.cs", root / "launcher/MainForm.cs", RE_MAINFORM, 2),
        ("mod/mpfever_1/content/mpfever_common.lua", root / "mod/mpfever_1/content/mpfever_common.lua", RE_MODCOMMON, 2),
        ("docs/CHANGELOG.txt", root / "docs/CHANGELOG.txt", RE_CHANGELOG_TOP, 1),
    ]
    for label, path, pattern, group_idx in targets:
        text, _, _ = _read_text_preserve(path)
        match = pattern.search(text)
        checks[label] = match.group(group_idx) if match else None
    if any(val != expected for val in checks.values()):
        raise RuntimeError(f"Version mismatch after update (expected {expected}): {checks}")


def apply_sync_version(
    new_ver: str,
    upstream_commits: list[str],
    upstream_ver: str,
    root: Path = ROOT,
) -> None:
    """Apply new_ver across all 4 synchronized files and prepend an upstream sync changelog entry."""
    parse_version(new_ver)
    parse_version(upstream_ver)

    _replace_once(root / "build.bat", RE_BUILD_BAT, new_ver, "VERSION")
    _replace_once(root / "launcher/MainForm.cs", RE_MAINFORM, new_ver, "Version")
    _replace_once(root / "mod/mpfever_1/content/mpfever_common.lua", RE_MODCOMMON, new_ver, "C.MODVERSION")

    changelog_path = root / "docs/CHANGELOG.txt"
    txt, bom, eol = _read_text_preserve(changelog_path)
    marker = "===================\n\n"
    idx = txt.find(marker)
    if idx < 0:
        raise RuntimeError("Could not find changelog header marker in docs/CHANGELOG.txt")
    insert_at = idx + len(marker)
    if not txt[insert_at:].startswith(f"{new_ver} - "):
        entry = _build_sync_changelog_entry(new_ver, upstream_commits, upstream_ver)
        txt = txt[:insert_at] + entry + txt[insert_at:]
        _write_text_preserve(changelog_path, txt, bom, eol)

    _verify_versions(new_ver, root)


def format_conflict_issue(
    upstream_range: str,
    commits: list[str],
    conflict_files: list[str],
) -> str:
    """Format a Markdown GitHub Issue body describing an upstream rebase conflict."""
    cleaned_commits = [c.strip() for c in commits if c and c.strip()]
    cleaned_files = [f.strip() for f in conflict_files if f and f.strip()]

    commit_lines = "\n".join(f"- `{c}`" for c in cleaned_commits) if cleaned_commits else "- _(none listed)_"
    file_lines = "\n".join(f"- `{f}`" for f in cleaned_files) if cleaned_files else "- _(none listed)_"

    return (
        "## Upstream Sync Conflict\n\n"
        f"Automated rebase of `swift` onto `dkdknight/MPFever` (`main`) hit merge conflicts "
        f"for upstream range `{upstream_range.strip()}`.\n\n"
        "The `swift` branch was **not** modified.\n\n"
        "### Upstream Commits\n"
        f"{commit_lines}\n\n"
        "### Conflicting Files\n"
        f"{file_lines}\n\n"
        "### Local Rebase Instructions\n"
        "```bash\n"
        "git fetch https://github.com/dkdknight/MPFever.git main && git checkout swift && git rebase FETCH_HEAD\n"
        "```\n\n"
        "After resolving conflicts:\n"
        "```bash\n"
        "git add <resolved-files>\n"
        "git rebase --continue\n"
        "git push origin HEAD:refs/heads/swift --force-with-lease\n"
        "```\n"
    )


def _read_lines(path_str: str | None) -> list[str]:
    if not path_str:
        return []
    text = Path(path_str).read_text(encoding="utf-8-sig").replace("\r\n", "\n")
    return [line.strip() for line in text.splitlines() if line.strip()]


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__)
    sub = ap.add_subparsers(dest="command", required=True)

    p_next = sub.add_parser("next-version", help="Compute next 4-part fork version")
    p_next.add_argument("--upstream-ver", required=True, help="Upstream version from build.bat")
    p_next.add_argument("--fork-ver", required=True, help="Current SwiftFever version from build.bat")

    p_apply = sub.add_parser("apply-version", help="Update all 4 version files and docs/CHANGELOG.txt")
    p_apply.add_argument("version", help="Target 4-part version")
    p_apply.add_argument("--upstream-ver", required=True, help="Upstream version synced against")
    p_apply.add_argument("--commits-file", help="Path to newline-delimited upstream commit subjects")

    p_conflict = sub.add_parser("format-conflict", help="Generate Markdown issue body for rebase conflicts")
    p_conflict.add_argument("--range", required=True, help="Upstream commit range")
    p_conflict.add_argument("--files-file", help="Path to newline-delimited conflicting file paths")
    p_conflict.add_argument("--commits-file", help="Path to newline-delimited upstream commits")
    p_conflict.add_argument("--out", help="Optional output file path (defaults to stdout)")

    args = ap.parse_args(argv)

    if args.command == "next-version":
        print(compute_next_version(args.upstream_ver, args.fork_ver))
        return 0

    if args.command == "apply-version":
        commits = _read_lines(args.commits_file)
        apply_sync_version(args.version.strip(), commits, args.upstream_ver.strip())
        return 0

    if args.command == "format-conflict":
        commits = _read_lines(args.commits_file)
        files = _read_lines(args.files_file)
        body = format_conflict_issue(args.range, commits, files)
        if args.out:
            Path(args.out).write_text(body, encoding="utf-8")
        else:
            sys.stdout.write(body)
        return 0

    return 1


if __name__ == "__main__":
    sys.exit(main())
