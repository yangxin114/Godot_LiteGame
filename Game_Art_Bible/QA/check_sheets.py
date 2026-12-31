#!/usr/bin/env python3
"""《天隙》动作图集只读格式验证。

用法:
    python check_sheets.py --kind player <sheet.png> [<sheet.png> ...]
    python check_sheets.py --kind enemy  <sheet.png> [<sheet.png> ...]

规则:
    单格 64x64, 4 列, 必须带 alpha 通道。
    玩家 (scavenger, hunter): 6 行 256x384。
    敌人 (archer, bloater, guard, hundred_bones, husk, runner): 5 行 256x320。
    两类通用: 第 5 行只允许第一格 (头像) 非空, 其余 3 格必须为空; 其他行每格
    都必须有内容 (alpha>=128) 且含全透明像素。保留格所有像素 alpha 必须为 0。
    仅玩家: 第 6 行为待机帧, 以第一帧脚底基线为参考, 偏差超过 2 像素输出警告。
    格式错误退出码 1; 警告不影响退出码。
"""
import argparse
import os
import sys

from PIL import Image

CELL = 64
COLS = 4
SHEET_SIZE = {
    "player": (256, 384),
    "enemy": (256, 320),
}
PORTRAIT_ROW = 4  # 0 基索引: 第 5 行
IDLE_ROW = 5      # 0 基索引: 第 6 行, 仅玩家
BASELINE_TOL = 2


def cell_stats(sheet, col, row):
    alpha = sheet.crop((col * CELL, row * CELL, (col + 1) * CELL, (row + 1) * CELL)).getchannel("A")
    data = alpha.tobytes()
    opaque = sum(1 for v in data if v >= 128)
    return opaque, data.count(0), data


def baseline(data):
    for y in range(CELL - 1, -1, -1):
        if any(v >= 128 for v in data[y * CELL:(y + 1) * CELL]):
            return y
    return None


def check_sheet(path, kind):
    errors, warnings, notes = [], [], []
    if kind not in SHEET_SIZE:
        return [f"未知类型: {kind}"], [], []
    try:
        sheet = Image.open(path)
    except (OSError, ValueError) as exc:
        return [f"无法读取图片: {exc}"], [], []
    if "A" not in sheet.getbands():
        return [f"缺少 alpha 通道 (mode={sheet.mode})"], [], []
    sheet = sheet.convert("RGBA")
    notes.append(f"{os.path.basename(path)}: {sheet.width}x{sheet.height} {sheet.mode} kind={kind}")
    expected = SHEET_SIZE[kind]
    if sheet.size != expected:
        return errors + [f"尺寸 {sheet.width}x{sheet.height} 不等于 {expected[0]}x{expected[1]}"], warnings, notes
    rows = expected[1] // CELL

    for row in range(rows):
        for col in range(COLS):
            opaque, transparent, pixels = cell_stats(sheet, col, row)
            pos = f"第{row + 1}行第{col + 1}列"
            if row == PORTRAIT_ROW and col > 0:
                if any(pixels):
                    errors.append(f"{pos} 应为空, 实际有 {len(pixels) - transparent} 个非透明像素")
                continue
            if opaque == 0:
                errors.append(f"{pos} 为空")
            elif transparent == 0:
                errors.append(f"{pos} 无透明像素")

    if kind != "player":
        return errors, warnings, notes

    ref = None
    devs = []
    for col in range(COLS):
        base = baseline(cell_stats(sheet, col, IDLE_ROW)[2])
        if base is None:
            devs.append("无内容")
            continue
        if ref is None:
            ref = base
        dev = base - ref
        devs.append(f"{dev:+d}")
        if abs(dev) > BASELINE_TOL:
            warnings.append(f"待机第{col + 1}帧基线偏差 {dev:+d} 像素 (参考 {ref}, 实际 {base})")
    notes.append("待机基线偏差(像素): " + " ".join(f"帧{i + 1}={d}" for i, d in enumerate(devs)))
    return errors, warnings, notes


def main(argv=None):
    sys.stdout.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(description="《天隙》动作图集格式验证 (只读)")
    parser.add_argument("--kind", required=True, choices=("player", "enemy"))
    parser.add_argument("files", nargs="+")
    args = parser.parse_args(argv)

    total_errors = total_warnings = 0
    for name in args.files:
        errors, warnings, notes = check_sheet(name, args.kind)
        for line in notes:
            print(line)
        for line in warnings:
            print("  警告: " + line)
        for line in errors:
            print("  错误: " + line)
        total_errors += len(errors)
        total_warnings += len(warnings)
        print("  结果: " + (f"失败 ({len(errors)} 错误, {len(warnings)} 警告)" if errors else f"通过 ({len(warnings)} 警告)"))
    print(f"合计: {len(args.files)} 个文件, {total_errors} 错误, {total_warnings} 警告")
    return 1 if total_errors else 0


if __name__ == "__main__":
    sys.exit(main())
