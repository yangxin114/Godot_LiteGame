"""天隙美术基准及 PNG 检查。Python 3.9+ 和 Pillow。只读。"""
import argparse
import hashlib
import json
import sys
from pathlib import Path

from PIL import Image

sys.dont_write_bytecode = True
from check_sheets import check_sheet

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
STYLE = json.loads((HERE / "style.json").read_text(encoding="utf-8"))


def baseline():
    for key, item in STYLE["anchors"].items():
        path = ROOT / item["path"]
        if hashlib.sha256(path.read_bytes()).hexdigest() != item["sha256"]:
            raise ValueError(f"基准不匹配 {key} {path}，请核对版本和变更记录")
        with Image.open(path) as im:
            im.verify()
    for key, profile in STYLE["profiles"].items():
        if profile["anchor"] not in STYLE["anchors"]:
            raise ValueError(f"{key} 无基准")
    print(STYLE["version"], len(STYLE["anchors"]), "张基准图摘要一致")


def brief(p):
    print("风格参考", STYLE["anchors"][p["anchor"]]["path"])
    if p["sample"]:
        print("同类结构示例，另附目标对象原图", p["sample"])
    print(STYLE["shared"])
    print("基准色", " ".join(k + "#" + v for k, v in STYLE["palette"].items()))
    print(p["rule"], "透明底" if p["alpha"] else "满铺不透明")
    print("最终导出", p["size"] or "按使用位置另定", "。补充章节、对象、状态、构图及禁止变化项。")


def tones(im):
    # 只统计可见像素的灰度，透明画布面积不影响结果
    mask = im.getchannel("A").point(lambda n: 255 if n >= 128 else 0)
    hist = im.convert("L").histogram(mask)
    count = sum(hist)
    if not count:
        return "无 alpha≥128 的像素"
    out, acc = [], 0
    for gray, n in enumerate(hist):
        acc += n
        while len(out) < 3 and 100 * acc >= (10, 50, 90)[len(out)] * count:
            out.append(gray)
    return out


def check(kind, p, path):
    with Image.open(path) as source:
        if source.format != "PNG":
            raise ValueError("必须为 PNG")
        im = source.convert("RGBA")
    if p["size"] and list(im.size) != p["size"]:
        raise ValueError(f"实际 {im.size}，需要 {p['size']}")
    if not p["size"]:
        print("未固定宽高，请按交付卡核对", im.size)
    low, high = im.getchannel("A").getextrema()
    if p["alpha"] and (low != 0 or high == 0):
        raise ValueError("透明分件须同时包含透明背景和可见内容")
    if not p["alpha"] and low != 255:
        raise ValueError("满铺底图不得有透明区域")
    if kind in ("player", "enemy"):
        errors, warnings, notes = check_sheet(path, kind)
        for line in notes:
            print(line)
        for line in warnings:
            print("警告", line)
        if errors:
            raise ValueError(" / ".join(errors))
    with Image.open(ROOT / STYLE["anchors"][p["anchor"]]["path"]) as ref:
        print("灰度 P10/50/90（仅供观察）", tones(im), p["anchor"], tones(ref.convert("RGBA")))
    print("已通过上述格式检查。画风、动作和实机效果需另验。")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(dest="action", required=True)
    sub.add_parser("baseline")
    for action in ("brief", "check"):
        cmd = sub.add_parser(action)
        cmd.add_argument("kind", choices=STYLE["profiles"])
        if action == "check":
            cmd.add_argument("png", type=Path)
    args = parser.parse_args()
    baseline()
    if args.action == "brief":
        brief(STYLE["profiles"][args.kind])
    elif args.action == "check":
        check(args.kind, STYLE["profiles"][args.kind], args.png)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    try:
        main()
    except (OSError, ValueError, SyntaxError) as exc:
        print("未通过", exc)
        sys.exit(1)
