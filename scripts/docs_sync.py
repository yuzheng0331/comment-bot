#!/usr/bin/env python3
"""文档一致性检查（本项目的版本，比 phone-agent 少几项，因为这里没有 Kotlin 事实）。

  F0 docs/*.md 是否都在 docs/INDEX.md 登记
  F1 本次提交新增的决定，其「落点」列声明的文件是否都在暂存区
"""

import os
import re
import subprocess
import sys
from pathlib import Path

try:
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
except Exception:
    pass

ROOT = Path(__file__).resolve().parent.parent
DOCS = ROOT / "docs"
INDEX = DOCS / "INDEX.md"

problems: list[str] = []


def read(p: Path) -> str:
    return p.read_text(encoding="utf-8") if p.exists() else ""


def git(*args: str) -> str:
    r = subprocess.run(
        ["git", *args], cwd=ROOT, capture_output=True, text=True,
        encoding="utf-8", errors="replace",
    )
    return r.stdout or ""


def check_index() -> None:
    idx = read(INDEX)
    for f in sorted(DOCS.glob("*.md")):
        if f.name == "INDEX.md":
            continue
        if f.name not in idx:
            problems.append(f"[F0] {f.name} 未在 docs/INDEX.md 登记")


def check_decision_landing() -> None:
    diff = git("diff", "--cached", "--unified=0", "--", "docs/DECISIONS.md")
    staged = set(git("diff", "--cached", "--name-only").split())
    for line in diff.splitlines():
        if not line.startswith("+"):
            continue
        row = line[1:].strip()
        if not row.startswith("| 20"):
            continue
        cells = [c.strip() for c in row.strip("|").split("|")]
        if len(cells) < 6:
            problems.append("[F1] 新决定缺「落点」列（应为 6 列）: " + row[:40])
            continue
        for path in re.findall(r"`([^`]+)`", cells[5]):
            if path in staged or any(s.endswith(path) for s in staged):
                continue
            problems.append(f"[F1] 决定声明的落点 {path} 不在本次提交里")


def main() -> int:
    if os.environ.get("DOCS_SYNC_SKIP"):
        print("[docs-sync] 跳过（DOCS_SYNC_SKIP 已设置）")
        return 0
    check_index()
    check_decision_landing()
    if not problems:
        print("[docs-sync] 通过")
        return 0
    print(f"[docs-sync] 发现 {len(problems)} 处不一致：")
    for p in problems:
        print("  " + p)
    print("\n改文档，或在 DECISIONS 的「落点」列里写清；紧急提交可 DOCS_SYNC_SKIP=1。")
    return 1


if __name__ == "__main__":
    sys.exit(main())
