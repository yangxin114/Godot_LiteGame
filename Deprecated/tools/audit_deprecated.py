"""Audit resource references to decide which files are safe to archive.

Usage (from repo root):  python -I Deprecated/tools/audit_deprecated.py
Scans every text file outside .git/.godot/.gpt-test/Deprecated for four kinds of
reference per resource: res:// path, bare relative path, uid, and file name.
"""
import hashlib
import os
import re
import sys

ROOT = os.getcwd()
SKIP_DIRS = {".git", ".godot", ".gpt-test", ".gpt-test-old", "Deprecated", ".qoder", ".superpowers", ".worktrees", "bin", "obj"}
RESOURCE_EXT = {".png", ".wav", ".ogg", ".mp3", ".ttf", ".otf", ".svg", ".tres", ".tscn", ".gdshader", ".po", ".json"}
SIDECAR_EXT = {".import", ".uid"}
TEXT_EXT = {".tscn", ".tres", ".cs", ".gd", ".gdshader", ".godot", ".cfg", ".json", ".po", ".pot", ".md", ".txt", ".py", ".ps1", ".bat", ".sh", ".import", ".uid", ".yml", ".yaml", ".toml", ".ts", ".js"}


def walk(skip):
    for dp, dns, fns in os.walk(ROOT):
        dns[:] = [d for d in dns if not (dp == ROOT and d in skip) and d not in {".git", ".godot"}]
        for fn in fns:
            yield os.path.join(dp, fn)


def read(p):
    try:
        with open(p, "r", encoding="utf-8", errors="ignore") as f:
            return f.read()
    except OSError:
        return ""


def uid_of(path, sidecars):
    imp = path + ".import"
    if os.path.exists(imp):
        m = re.search(r'uid="(uid://[a-z0-9]+)"', read(imp))
        if m:
            return m.group(1), "import"
    u = path + ".uid"
    if os.path.exists(u):
        m = re.search(r'(uid://[a-z0-9]+)', read(u))
        if m:
            return m.group(1), "uid"
    return None, None


def main():
    resources = []
    for p in walk(SKIP_DIRS):
        ext = os.path.splitext(p)[1].lower()
        if ext in RESOURCE_EXT and not p.endswith(".import"):
            resources.append(p)
    resources.sort()

    corpus = {}
    for p in walk(SKIP_DIRS):
        if os.path.splitext(p)[1].lower() in TEXT_EXT:
            corpus[p] = read(p)
    # git-tracked doc list, used only for reporting; corpus already includes .md

    rows = []
    for r in resources:
        rel = os.path.relpath(r, ROOT).replace("\\", "/")
        uid, uidsrc = uid_of(r, None)
        hits_path, hits_uid, hits_name = [], [], []
        base = os.path.basename(r)
        sidecars = [s for s in (r + ".import", r + ".uid") if os.path.exists(s)]
        own = {os.path.abspath(s) for s in sidecars}
        for t, txt in corpus.items():
            if os.path.abspath(t) in own:
                continue
            trel = os.path.relpath(t, ROOT).replace("\\", "/")
            if os.path.abspath(t) == os.path.abspath(r):
                continue
            if rel in txt or rel.replace("/", "\\") in txt:
                hits_path.append(trel)
            elif uid and uid in txt:
                hits_uid.append(trel)
            elif base in txt:
                hits_name.append(trel)
        sidecars = [s for s in (r + ".import", r + ".uid") if os.path.exists(s)]
        rows.append((rel, uid, uidsrc, sidecars, hits_path, hits_uid, hits_name))

    clean, review, used = [], [], []
    for rel, uid, uidsrc, sidecars, hp, hu, hn in rows:
        if hp or hu:
            used.append((rel, hp, hu))
        elif hn:
            review.append((rel, hn))
        else:
            clean.append((rel, sidecars))

    # Pass 2: a hit coming from a file that is itself unreferenced does not count as a live reference.
    live = {}
    used = [(rel, hp, hu, 0) for rel, hp, hu in used]
    for _ in range(3):
        clean_set = {rel for rel, hp, hu, _ in used if not hp and not hu} | {rel for rel, _ in clean}
        for rel, hp, hu, _ in list(used):
            hp2 = [h for h in hp if h not in clean_set]
            hu2 = [h for h in hu if h not in clean_set]
            if (hp2, hu2) != (hp, hu):
                live[rel] = (hp2, hu2)
        used = [(rel, live.get(rel, (hp, hu))[0], live.get(rel, (hp, hu))[1], 0) for rel, hp, hu, _ in used]
        used.sort()

    print(f"resources={len(rows)} text_corpus={len(corpus)}")
    print(f"\n== CLEAN (no path/uid/name refs): {len(clean)}")
    for rel, sc in clean:
        print(f"  {rel}  sidecars={[os.path.basename(s).split('.',1)[1] for s in sc]}")
    print(f"\n== NAME-ONLY (needs manual review): {len(review)}")
    for rel, hn in review:
        print(f"  {rel}  <- {sorted(set(hn))[:6]}")
    print(f"\n== REFERENCED: {len(used)}")
    for rel, hp, hu, _ in used:
        print(f"  {rel}  <- {sorted(set(hp + hu))[:5]}")
    return 0


def dangling():
    """List res:// paths in text resources/config/code that no longer exist on disk."""
    pat = re.compile(r'res://[A-Za-z0-9_ \-.+]+')
    seen = {}
    for p in walk(SKIP_DIRS):
        if os.path.splitext(p)[1].lower() in {".tscn", ".tres", ".json", ".godot", ".cfg", ".po"}:
            for m in pat.finditer(read(p)):
                seen.setdefault(m.group(0), os.path.relpath(p, ROOT).replace("\\", "/"))
    bad = [(k, v) for k, v in sorted(seen.items()) if not os.path.exists(os.path.join(ROOT, k[len("res://"):]))]
    moved = [b for b in bad if b[0].split("res://")[1].split("/")[0] in {"Asserts", "UI", "Data"}]
    print(f"dangling_total={len(bad)} dangling_in_resource_dirs={len(moved)}")
    for k, v in moved:
        print(f"  {k}  <- {v}")
    return 1 if moved else 0


if __name__ == "__main__":
    sys.exit(dangling() if len(sys.argv) > 1 and sys.argv[1] == "dangling" else main())
