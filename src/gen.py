#!/usr/bin/env python3
"""生成评论文本；两种后端，产出都一样：out/comments-<时间>.jsonl

后端 A（template，离线、无依赖）：词库组合 + 确定性随机，同 seed 同结果。
后端 B（llm，OpenAI 兼容接口）：把口令/标题丢给模型，要求它按行输出短评。

两种后端都会做字符 3-gram 去重：相似度 > --threshold 的丢弃，并如实记下丢了多少。

用法：
  python src/gen.py --count 200 --keyword "秋天第一杯" --seed 7
  python src/gen.py --count 50 --llm --base-url https://api.example.com/v1 --key sk-xxx --model glm-4-flash
"""

import argparse
import json
import random
import re
import sys
import time
from pathlib import Path

try:
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
except Exception:
    pass

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "out"

OPEN = ["这也太好看了吧", "终于等到", "被种草了", "看着就舒服", "谁懂啊", "有点绝", "说实话有点心动", "这个真的可以"]
MID = ["颜色和质感都在线", "细节处理得不错", "性价比挺高", "看着很显干净", "搭配起来不费劲", "实物应该更好看", "这个价位算良心"]
TAIL = ["", "蹲一个", "已下单", "回头试试", "先收藏了", "有链接吗", "求个尺码", "谢谢分享"]


def template_words(seed: int, count: int, keyword: str) -> list[str]:
    rnd = random.Random(seed)
    out: list[str] = []
    for _ in range(count * 3):
        parts = [rnd.choice(OPEN)]
        if keyword:
            parts.append(f"{keyword}")
        parts.append(rnd.choice(MID))
        tail = rnd.choice(TAIL)
        if tail:
            parts.append(tail)
        out.append("，".join(parts).replace("，，", "，"))
    return out


def llm_words(base_url: str, key: str, model: str, keyword: str, count: int) -> list[str]:
    import urllib.request

    prompt = (
        f"写 {count} 条中文短评论，主题：{keyword}。要求：每条 8-25 字，口语化，"
        "不要 emoji，不要编号，不要引号，不要重复句式，每行一条。"
    )
    body = json.dumps({
        "model": model,
        "messages": [{"role": "user", "content": prompt}],
        "temperature": 1.0,
    }).encode()
    req = urllib.request.Request(
        base_url.rstrip("/") + "/chat/completions",
        data=body,
        headers={"Content-Type": "application/json", "Authorization": f"Bearer {key}"},
        method="POST",
    )
    with urllib.request.urlopen(req, timeout=120) as r:
        data = json.loads(r.read().decode("utf-8"))
    text = data["choices"][0]["message"]["content"]
    lines = [re.sub(r"^\s*[\d.、)\-]+\s*", "", x).strip() for x in text.splitlines()]
    return [x for x in lines if x]


def grams(s: str, n: int = 3) -> set[str]:
    s = re.sub(r"[\s，。！？、,.!?~]", "", s)
    return {s[i:i + n] for i in range(max(0, len(s) - n + 1))} or {s}


def jaccard(a: str, b: str, n: int = 3) -> float:
    ga, gb = grams(a, n), grams(b, n)
    return len(ga & gb) / len(ga | gb) if ga | gb else 1.0


def dedup(items: list[str], threshold: float, limit: int) -> tuple[list[str], int]:
    kept: list[str] = []
    dropped = 0
    for s in items:
        if any(jaccard(s, k) > threshold for k in kept):
            dropped += 1
            continue
        kept.append(s)
        if len(kept) >= limit:
            break
    return kept, dropped


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--count", type=int, default=100)
    ap.add_argument("--keyword", default="")
    ap.add_argument("--seed", type=int, default=int(time.time()))
    ap.add_argument("--threshold", type=float, default=0.6)
    ap.add_argument("--llm", action="store_true")
    ap.add_argument("--from-file", default="", help="从文本文件读候选（每行一条），例如从豆包复制出来的结果")
    ap.add_argument("--base-url", default="")
    ap.add_argument("--key", default="")
    ap.add_argument("--model", default="")
    a = ap.parse_args()

    if a.from_file:
        backend = "file"
        raw = Path(a.from_file).read_text(encoding="utf-8", errors="replace")
        pool = [re.sub(r"^\s*[\d.、)\-]+\s*", "", x).strip() for x in raw.splitlines()]
        pool = [x for x in pool if x]
        if not pool:
            print(f"{a.from_file} 里没有可用行")
            return 2
    elif a.llm:
        backend = "llm"
        if not (a.base_url and a.key and a.model):
            print("--llm 需要 --base-url --key --model")
            return 2
        pool = llm_words(a.base_url, a.key, a.model, a.keyword or "好物分享", a.count * 2)
    else:
        backend = "template"
        pool = template_words(a.seed, a.count, a.keyword)

    kept, dropped = dedup(pool, a.threshold, a.count)
    OUT.mkdir(exist_ok=True)
    path = OUT / f"comments-{time.strftime('%Y%m%d-%H%M%S')}.jsonl"
    with path.open("w", encoding="utf-8") as f:
        for s in kept:
            f.write(json.dumps({"text": s}, ensure_ascii=False) + "\n")

    print(f"生成 {len(pool)} 条，去重丢弃 {dropped} 条，保留 {len(kept)} 条")
    print(f"阈值 {a.threshold}  后端 {backend}  seed {a.seed}")
    print(f"写入 {path}")
    for s in kept[:5]:
        print("  ·", s)
    return 0


if __name__ == "__main__":
    sys.exit(main())
