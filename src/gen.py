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


def is_meta_line(s: str) -> bool:
    """豆包偶尔在正文后附一行「（统计：…）」，那不是评论，必须丢掉。

    判据：整行被括号包住，或含统计/说明之类的元信息词。宁可多丢一条正常评论，
    也不要把这种说明发到评论区——它一眼就看出是机器生成的。
    """
    t = s.strip()
    if not t:
        return True
    if re.fullmatch(r"[（(].*[）)]", t):
        return True
    if t in ("已完成", "完成", "好的"):
        return True
    # 豆包拒答/元信息（实测 250 条时出现过）
    if re.search(r"我先说明|不能批量|批量编造|编造|冒充真实|素材草稿|你要哪种|可参考的评论方向|换个方式帮你|换一种方式|很抱歉|无法完成|不能帮你|用这些留言去|我先按|创意示例|格式写好|字数分布|以下是|我来写|已按|字以内|字以上|字数区间|无编号|条在|写法要求|口语化|我暂时没法|暂时没法|没法直接读取|打不开这个|看不到视频|简单说下|核心看点|口播文字|条评论示例|个关键词|篇资料|已完成搜索|才能写出|我就能按要求|麻烦你|也可以把视频里|我这边打不开|暂时不方便|写满|搜索 1 个|打不开|看不到内容|无法打开|解析不了|没法看到", t):
        return True
    return bool(re.search(r"统计[:：]|说明[:：]|以上\d+条|共计\d+条|按要求|无emoji", t))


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


def length_bucket(s: str) -> str:
    n = len(re.sub(r"[\s，。！？、,.!?~]", "", s))
    if n <= 10:
        return "短"
    if n <= 20:
        return "中"
    return "长"


def apply_mix(pool: list[str], count: int, mix: str) -> tuple[list[str], dict[str, int]]:
    """按 短:中:长 配比从 pool（已去重）取 count 条，某档不够用其它档补。"""
    w_short, w_mid, w_long = (int(x) for x in mix.split(":"))
    total_w = w_short + w_mid + w_long
    t_short = round(count * w_short / total_w)
    t_mid = round(count * w_mid / total_w)
    t_long = max(0, count - t_short - t_mid)
    targets = {"短": t_short, "中": t_mid, "长": t_long}

    tags = [length_bucket(s) for s in pool]
    taken = [False] * len(pool)
    got = {"短": 0, "中": 0, "长": 0}
    for i, tag in enumerate(tags):
        if got[tag] < targets[tag]:
            taken[i] = True
            got[tag] += 1

    need = count - sum(got.values())
    for i in range(len(pool)):
        if need <= 0:
            break
        if not taken[i]:
            taken[i] = True
            got[tags[i]] += 1
            need -= 1

    selected = [s for i, s in enumerate(pool) if taken[i]]
    dist = {"短": 0, "中": 0, "长": 0}
    for s in selected:
        dist[length_bucket(s)] += 1
    return selected, dist


HUMANIZE_TYPOS = [("的", "得"), ("在", "再"), ("那", "哪"), ("看", "刊"), ("买", "卖"), ("是", "事")]
_TYPO_MAP = {a: b for a, b in HUMANIZE_TYPOS} | {b: a for a, b in HUMANIZE_TYPOS}
HUMANIZE_EMOTICONS = ["(๑•̀ㅂ•́)و✧", "(｡･ω･｡)", "orz", "233", "awa", "QAQ"]
_PUNCT_END = "。！？，、~…"
HUMANIZE_ORDER = ["颜文字", "缺标点", "多标点", "断句", "重复字", "错字"]
HUMANIZE_PROB = {"颜文字": 0.10, "缺标点": 0.25, "多标点": 0.08, "断句": 0.10, "重复字": 0.05, "错字": 0.04}


def tighten_cjk_ascii_spaces(s: str) -> str:
    """T-119：删除中日韩字符与 ASCII 字母/数字之间的空格（含全角空格），双向。不动两个拉丁词之间的空格。"""
    s = re.sub(r"(?<=[一-鿿])[ 　]+(?=[A-Za-z0-9])", "", s)
    s = re.sub(r"(?<=[A-Za-z0-9])[ 　]+(?=[一-鿿])", "", s)
    return s


def humanize_sentence(s: str, rnd: random.Random, stats: dict[str, int]) -> str:
    """T-116：固定顺序掷骰，命中即应用，最多应用 2 条。T-119：先删中英/数字间的空格，再走噪声链。"""
    s = tighten_cjk_ascii_spaces(s)
    applied = 0
    for name in HUMANIZE_ORDER:
        if applied >= 2:
            break
        if name == "颜文字":
            if length_bucket(s) == "短" and rnd.random() < HUMANIZE_PROB[name]:
                s += rnd.choice(HUMANIZE_EMOTICONS)
            else:
                continue
        elif name == "缺标点":
            if s and s[-1] in _PUNCT_END and rnd.random() < HUMANIZE_PROB[name]:
                s = s[:-1]
            else:
                continue
        elif name == "多标点":
            if rnd.random() < HUMANIZE_PROB[name]:
                if s.endswith("！"):
                    s += "！"
                elif s.endswith("？"):
                    s += "？"
                elif not s.endswith("。"):
                    s += "……"
            else:
                continue
        elif name == "断句":
            idx = s.find("，")
            if idx == -1:
                idx = s.find(",")
            if idx != -1 and rnd.random() < HUMANIZE_PROB[name]:
                s = s[:idx] + "\n" + s[idx + 1:]
            else:
                continue
        elif name == "重复字":
            positions = [i for i, ch in enumerate(s) if "一" <= ch <= "鿿"]
            if positions and rnd.random() < HUMANIZE_PROB[name]:
                i = rnd.choice(positions)
                s = s[:i + 1] + s[i] + s[i + 1:]
            else:
                continue
        else:  # 错字
            plain_len = len(re.sub(r"[\s，。！？、,.!?~]", "", s))
            cands = [i for i, ch in enumerate(s) if ch in _TYPO_MAP] if plain_len >= 15 else []
            if cands and rnd.random() < HUMANIZE_PROB[name]:
                i = rnd.choice(cands)
                s = s[:i] + _TYPO_MAP[s[i]] + s[i + 1:]
            else:
                continue
        stats[name] += 1
        applied += 1
    return s


STICKER_PUNCT_END = "。！？…，、,.!?~～　"


def load_stickers() -> list[str]:
    text = (ROOT / "src" / "douyin_stickers.txt").read_text(encoding="utf-8")
    return [x.strip() for x in text.splitlines() if x.strip()]


def sticker_sentence(s: str, rnd: random.Random, stickers: list[str], rate: float) -> tuple[str, bool]:
    """T-120/T-121：按 rate 掷骰，命中则句末追加 1 个短码；先去掉句末**整段连续**标点（含全角空格）再拼接。"""
    if rnd.random() >= rate:
        return s, False
    pick = rnd.choice(stickers)
    s = s.rstrip(STICKER_PUNCT_END) + pick
    return s, True


def main() -> int:
    ap = argparse.ArgumentParser(
        formatter_class=argparse.RawDescriptionHelpFormatter,
        epilog=(
            "示例：\n"
            "  生成多少条：--count 60\n"
            "  从哪来：--from-file out/a.txt --from-file out/b.txt（可重复；或 --llm；不给则用内置模板）\n"
            "  发送：python send.js --limit 60\n"
        ),
    )
    ap.add_argument("--count", type=int, default=100)
    ap.add_argument("--keyword", default="")
    ap.add_argument("--seed", type=int, default=int(time.time()))
    ap.add_argument("--threshold", type=float, default=0.6)
    ap.add_argument("--mix", default="3:5:2", help="长度配比 短:中:长，按去标点后字符数分档，off 关闭")
    ap.add_argument("--humanize", choices=["on", "off"], default="on", help="加人味噪声（错字/重复字/标点/断句/颜文字），off 关闭")
    ap.add_argument("--sticker", choices=["on", "off"], default="on", help="句末随机加抖音表情短码，off 关闭")
    ap.add_argument("--sticker-rate", type=float, default=0.10, help="命中率，默认 0.10")
    ap.add_argument("--llm", action="store_true")
    ap.add_argument("--from-file", action="append", default=[], help="从文本文件读候选（每行一条），可重复给出以合并多个文件")
    ap.add_argument("--base-url", default="")
    ap.add_argument("--key", default="")
    ap.add_argument("--model", default="")
    a = ap.parse_args()

    if a.from_file:
        backend = "file"
        pool = []
        for fp in a.from_file:
            raw = Path(fp).read_text(encoding="utf-8", errors="replace")
            lines = [re.sub(r"^\s*[\d.、)\-]+\s*", "", x).strip() for x in raw.splitlines()]
            pool.extend(x for x in lines if x and not is_meta_line(x))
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

    mix_on = a.mix.strip().lower() != "off"
    deduped, dropped = dedup(pool, a.threshold, len(pool) if mix_on else a.count)
    kept = deduped
    dist = None
    if mix_on:
        kept, dist = apply_mix(deduped, a.count, a.mix)

    if len(kept) < a.count:
        print(f"候选 {len(pool)} 条，去重后 {len(deduped)} 条，少于要求的 {a.count} 条，实际 {len(kept)} 条")

    hstats = {name: 0 for name in HUMANIZE_ORDER}
    if a.humanize == "on":
        hrnd = random.Random(a.seed)
        kept = [humanize_sentence(s, hrnd, hstats) for s in kept]

    sticker_hits = 0
    if a.sticker == "on":
        stickers = load_stickers()
        srnd = random.Random(a.seed)
        new_kept = []
        for s in kept:
            s, hit = sticker_sentence(s, srnd, stickers, a.sticker_rate)
            sticker_hits += hit
            new_kept.append(s)
        kept = new_kept

    OUT.mkdir(exist_ok=True)
    path = OUT / f"comments-{time.strftime('%Y%m%d-%H%M%S')}.jsonl"
    with path.open("w", encoding="utf-8") as f:
        for s in kept:
            f.write(json.dumps({"text": s}, ensure_ascii=False) + "\n")

    print(f"生成 {len(pool)} 条，去重丢弃 {dropped} 条，保留 {len(kept)} 条")
    print(f"阈值 {a.threshold}  后端 {backend}  seed {a.seed}")
    print(f"写入 {path}")
    if dist is not None:
        print(f"长度分布 短 {dist['短']} / 中 {dist['中']} / 长 {dist['长']}")
    if a.humanize == "on":
        print(
            f"人味 颜文字 {hstats['颜文字']} / 缺标点 {hstats['缺标点']} / "
            f"多标点 {hstats['多标点']} / 断句 {hstats['断句']} / "
            f"重复 {hstats['重复字']} / 错字 {hstats['错字']}"
        )
    if a.sticker == "on":
        print(f"表情 {sticker_hits}/{len(kept)}")
    for s in kept[:5]:
        print("  ·", s)
    return 0


if __name__ == "__main__":
    sys.exit(main())
