#!/usr/bin/env python
"""Ghép before/X.jpg (uGUI) + after/X.jpg (UITK) thành compare/X.jpg (hai cột, nhãn, cùng chiều cao) và cập nhật compare/index.md.

Chạy (cần Pillow):  python -I compare.py [--group 01,P3c,07a] [--root <thư mục uitk-mainline>]
  --group  tiền tố ảnh (StartsWith) hoặc vùng P3a..P3i, cách nhau dấu phẩy; bỏ trống = mọi ảnh có đủ cả hai bên.
Cột "đạt / lệch" của index.md được giữ nguyên qua các lần chạy (P3 điền tay); dòng mới mặc định "chưa xét - P3x".
"""
import argparse
import os
import re
import sys

from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
DEFAULT_ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
MAX_WIDTH = 2600
BAR = 64
GAP = 16
BG = (24, 26, 32)


def load_states(path):
    """areas.tsv: id, vùng chính, mọi vùng, stub, ghi chú."""
    states = []
    with open(path, encoding="utf-8") as f:
        for line in f:
            cols = line.rstrip("\n").split("\t")
            if len(cols) >= 5:
                states.append({"id": cols[0], "area": cols[1], "areas": cols[2], "stub": cols[3], "note": cols[4]})
    return states


def state_of(name, states):
    """Trạng thái dài nhất khớp tiền tố của tên ảnh (13a2 thắng 13a)."""
    head = name.split("-")[0]
    best = None
    for s in states:
        if head == s["id"]:
            return s
        if head.startswith(s["id"]) and (best is None or len(s["id"]) > len(best["id"])):
            best = s
    return best


def wanted(name, tokens, states):
    if not tokens:
        return True
    s = state_of(name, states)
    for t in tokens:
        if t.upper().startswith("P3"):
            if s and t.upper() in [a.upper() for a in s["areas"].split(",")]:
                return True
        elif name.startswith(t):
            return True
    return False


def font(size):
    for candidate in ("segoeuib.ttf", "arialbd.ttf", "DejaVuSans-Bold.ttf"):
        try:
            return ImageFont.truetype(candidate, size)
        except OSError:
            pass
    return ImageFont.load_default()


def combine(before_path, after_path, out_path):
    a = Image.open(before_path).convert("RGB")
    b = Image.open(after_path).convert("RGB")
    height = a.height
    if b.height != height:
        b = b.resize((round(b.width * height / b.height), height), Image.LANCZOS)
    total = a.width + b.width + GAP
    sheet = Image.new("RGB", (total, height + BAR), BG)
    sheet.paste(a, (0, BAR))
    sheet.paste(b, (a.width + GAP, BAR))
    draw = ImageDraw.Draw(sheet)
    f = font(40)
    for text, x0, w in (("uGUI", 0, a.width), ("UITK", a.width + GAP, b.width)):
        box = draw.textbbox((0, 0), text, font=f)
        draw.text((x0 + (w - (box[2] - box[0])) // 2, (BAR - (box[3] - box[1])) // 2 - box[1]), text, fill=(235, 235, 240), font=f)
    if total > MAX_WIDTH:
        scale = MAX_WIDTH / total
        sheet = sheet.resize((MAX_WIDTH, round((height + BAR) * scale)), Image.LANCZOS)
    sheet.save(out_path, "JPEG", quality=85)
    return sheet.size


def read_verdicts(index_path):
    verdicts = {}
    if os.path.exists(index_path):
        with open(index_path, encoding="utf-8") as f:
            for line in f:
                m = re.match(r"\|\s*([^|]+?\.jpg)\s*\|[^|]*\|\s*(.*?)\s*\|\s*$", line)
                if m:
                    verdicts[m.group(1)] = m.group(2)
    return verdicts


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    ap = argparse.ArgumentParser()
    ap.add_argument("--root", default=DEFAULT_ROOT)
    ap.add_argument("--group", default="")
    ap.add_argument("--states", default=os.path.join(HERE, "areas.tsv"))
    args = ap.parse_args()
    root = args.root
    before, after, out = (os.path.join(root, d) for d in ("before", "after", "compare"))
    os.makedirs(out, exist_ok=True)
    states = load_states(args.states)
    tokens = [t for t in re.split(r"[,; ]+", args.group) if t and t.lower() != "all"]

    names = sorted(n for n in os.listdir(before) if n.lower().endswith(".jpg"))
    made, missing = 0, []
    for name in names:
        if not wanted(name, tokens, states):
            continue
        if not os.path.exists(os.path.join(after, name)):
            missing.append(name)
            continue
        combine(os.path.join(before, name), os.path.join(after, name), os.path.join(out, name))
        made += 1
    print(f"ghép {made} ảnh; thiếu bên after: {len(missing)}")
    for m in missing:
        print("  thiếu:", m)

    # index.md: mọi ảnh có file compare, giữ cột kết luận cũ.
    index_path = os.path.join(out, "index.md")
    old = read_verdicts(index_path)
    rows = []
    for name in names:
        if not os.path.exists(os.path.join(out, name)):
            continue
        s = state_of(name, states)
        area = s["areas"].replace(",", ", ") if s else "?"
        stub = ""
        if s and s["stub"] != "no":
            stub = f" ({'stub' if s['stub'] == 'yes' else 'stub một phần'}: {s['note']})"
        first = s["area"] if s else "P3x"
        verdict = old.get(name) or f"chưa xét - {first}"
        rows.append(f"| {name} | {area}{stub} | {verdict} |")
    with open(index_path, "w", encoding="utf-8", newline="\n") as f:
        f.write("# So ảnh uGUI (before) với UITK (after) - mục 7.3 của plan uitk-mainline\n\n")
        f.write("Mỗi ảnh `X.jpg` là hai cột: trái uGUI (`../before/X.jpg`), phải UITK (`../after/X.jpg`). Không đòi khớp pixel; đòi đúng bố cục, chữ, trạng thái, màu nghĩa. ")
        f.write("Cột cuối do P3 điền: `đạt` hoặc `lệch: ...`. Cột vùng ghi rõ trạng thái còn là stub ở thời điểm chụp ban đầu (P2).\n\n")
        f.write("| file | vùng P3 | đạt / lệch |\n|---|---|---|\n")
        f.write("\n".join(rows) + "\n")
    print(f"index.md: {len(rows)} dòng")


if __name__ == "__main__":
    sys.exit(main())
