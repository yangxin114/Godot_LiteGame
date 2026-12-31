"""Archive confirmed-deprecated game resources under Deprecated/ (same relative path).

Usage (repo root):
  python -I Deprecated/tools/archive_deprecated.py plan      # list what would move
  python -I Deprecated/tools/archive_deprecated.py apply     # move + write manifest
  python -I Deprecated/tools/archive_deprecated.py verify    # re-hash manifest against disk
  python -I Deprecated/tools/archive_deprecated.py restore   # move everything back

Only files listed in TARGETS are touched. Sidecar .import/.uid files move with their owner.
"""
import hashlib
import json
import os
import shutil
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
ARCHIVE = "Deprecated"
MANIFEST_JSON = os.path.join(ARCHIVE, "RESTORE_MANIFEST.json")
MANIFEST_MD = os.path.join(ARCHIVE, "RESTORE_MANIFEST.md")

REASON_PROTOTYPE = (
    "2026-02 原型期资源；全仓（场景/动态加载/UID/配置/工具/文档）零引用；"
    "当前主场景 Chapter/Crossing.tscn 与默认角色均不使用"
)
REASON_TRES_CHAIN = REASON_PROTOTYPE + "；仅被同批归档的 UI/DefaultPlayerSpriteFrames.tres 引用"
REASON_TRES_V1 = REASON_PROTOTYPE + "；已被 Player.tscn 内联 CapsuleShape2D 取代"
REASON_TRES_STAT = REASON_PROTOTYPE + "；StatDef 已由 Scripts/Numerical/StatDefDataLoader.cs 代码生成"

# (path or directory, reason)
TARGETS = [
    ("Asserts/Enemy/Kitsune", REASON_PROTOTYPE),
    ("Asserts/Enemy/Knight_2", REASON_PROTOTYPE),
    ("Asserts/Enemy/Knight_3", REASON_PROTOTYPE),
    ("Asserts/Players/Wanderer Magican", REASON_PROTOTYPE),
    ("Asserts/Players/Lightning Mage", REASON_TRES_CHAIN),
    ("UI/DefaultPlayerSpriteFrames.tres", REASON_PROTOTYPE),
    ("UI/DefaultPlayerShape.tres", REASON_TRES_V1),
    ("Data/Stat1.tres", REASON_TRES_STAT),
]


def sha256(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def collect():
    entries = []
    for target, reason in TARGETS:
        src = os.path.join(ROOT, target)
        if not os.path.exists(src):
            continue
        files = []
        if os.path.isdir(src):
            for dp, _, fns in os.walk(src):
                files += [os.path.join(dp, fn) for fn in fns]
        else:
            files = [src] + [src + ext for ext in (".import", ".uid") if os.path.exists(src + ext)]
        for f in sorted(files):
            rel = os.path.relpath(f, ROOT).replace("\\", "/")
            entries.append({
                "original": rel,
                "archived": ARCHIVE + "/" + rel,
                "sha256": sha256(f),
                "bytes": os.path.getsize(f),
                "reason": reason,
            })
    return entries


def write_manifest(entries):
    with open(os.path.join(ROOT, MANIFEST_JSON), "w", encoding="utf-8", newline="\n") as f:
        json.dump({"archive_root": ARCHIVE, "file_count": len(entries), "files": entries}, f, ensure_ascii=False, indent=2)
        f.write("\n")
    lines = [
        "# Deprecated 资源还原清单",
        "",
        f"共 {len(entries)} 个文件，由 `Deprecated/tools/archive_deprecated.py apply` 移入，保持原相对路径。",
        "还原：在仓库根执行 `python -I Deprecated/tools/archive_deprecated.py restore`。",
        "`Deprecated/.gdignore` 使 Godot 忽略本目录；归档前已确认全仓零引用（见各条依据）。",
        "",
        "| 原路径 | 归档路径 | SHA-256 | 依据 |",
        "|---|---|---|---|",
    ]
    for e in entries:
        lines.append(f"| `{e['original']}` | `{e['archived']}` | `{e['sha256'][:16]}…` | {e['reason']} |")
    lines += ["", "完整哈希见 `RESTORE_MANIFEST.json`。", ""]
    with open(os.path.join(ROOT, MANIFEST_MD), "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines))


def load_manifest():
    with open(os.path.join(ROOT, MANIFEST_JSON), "r", encoding="utf-8") as f:
        return json.load(f)["files"]


def cmd_plan():
    entries = collect()
    for e in entries:
        print(f"{e['original']}  ->  {e['archived']}")
    print(f"total={len(entries)}")
    return 0


def cmd_apply():
    if os.path.exists(os.path.join(ROOT, MANIFEST_JSON)):
        print("manifest already exists; refusing to apply twice", file=sys.stderr)
        return 1
    entries = collect()
    for e in entries:
        dst = os.path.join(ROOT, e["archived"])
        os.makedirs(os.path.dirname(dst), exist_ok=True)
        shutil.move(os.path.join(ROOT, e["original"]), dst)
    write_manifest(entries)
    print(f"moved={len(entries)}")
    return cmd_verify()


def cmd_verify():
    bad = 0
    for e in load_manifest():
        dst = os.path.join(ROOT, e["archived"])
        if not os.path.exists(dst) or sha256(dst) != e["sha256"]:
            print(f"MISMATCH {e['archived']}", file=sys.stderr)
            bad += 1
        if os.path.exists(os.path.join(ROOT, e["original"])):
            print(f"STILL AT SOURCE {e['original']}", file=sys.stderr)
            bad += 1
    print(f"verify: files={len(load_manifest())} problems={bad}")
    return 1 if bad else 0


def cmd_restore():
    bad = 0
    for e in load_manifest():
        src = os.path.join(ROOT, e["archived"])
        dst = os.path.join(ROOT, e["original"])
        if not os.path.exists(src):
            print(f"MISSING {e['archived']}", file=sys.stderr)
            bad += 1
            continue
        if os.path.exists(dst):
            print(f"TARGET EXISTS {e['original']}", file=sys.stderr)
            bad += 1
            continue
        os.makedirs(os.path.dirname(dst), exist_ok=True)
        shutil.move(src, dst)
    print(f"restore: problems={bad}")
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit({"plan": cmd_plan, "apply": cmd_apply, "verify": cmd_verify, "restore": cmd_restore}[sys.argv[1]]())
