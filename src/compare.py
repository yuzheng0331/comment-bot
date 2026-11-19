#!/usr/bin/env python3
"""对比两组评论文本：长度、句式重复、两两相似度、对帖子实体的贴合度。"""

import itertools
import re
import sys
from pathlib import Path

try:
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
except Exception:
    pass

ENTITIES = ["宋雨琦", "雨琦", "Reno", "OPPO", "义乌", "万达", "实况", "奇遇"]


def grams(s: str, n: int = 3) -> set[str]:
    s = re.sub(r"[\s，。！？、,.!?~]", "", s)
    return {s[i:i + n] for i in range(max(0, len(s) - n + 1))} or {s}


def jac(a: str, b: str) -> float:
    ga, gb = grams(a), grams(b)
    return len(ga & gb) / len(ga | gb) if ga | gb else 1.0


def report(name: str, lines: list[str]) -> None:
    lens = [len(x) for x in lines]
    pairs = [jac(a, b) for a, b in itertools.combinations(lines, 2)]
    heads = [x[:4] for x in lines]
    hits = sum(1 for x in lines if any(e in x for e in ENTITIES))
    print(f"--- {name}（{len(lines)} 条）---")
    print(f"  平均长度 {sum(lens) / len(lens):.1f} 字（最短 {min(lens)}，最长 {max(lens)}）")
    print(f"  最长两两相似度 {max(pairs):.2f}，>0.6 的对数 {sum(1 for p in pairs if p > 0.6)}")
    print(f"  前 4 字不重复 {len(set(heads))}/{len(heads)}")
    print(f"  提到帖子实体 {hits}/{len(lines)}")
    print(f"  长度标准差 {stat(lens):.1f}")


def stat(v: list[int]) -> float:
    m = sum(v) / len(v)
    return (sum((x - m) ** 2 for x in v) / len(v)) ** 0.5


def load(p: str) -> list[str]:
    return [x for x in Path(p).read_text(encoding="utf-8").splitlines() if x.strip()]


if __name__ == "__main__":
    a = load(sys.argv[1])
    b = load(sys.argv[2])
    report(Path(sys.argv[1]).stem, a)
    report(Path(sys.argv[2]).stem, b)
