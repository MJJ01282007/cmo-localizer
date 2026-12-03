# -*- coding: utf-8 -*-
"""合并 scen_p0..p3.tsv 到 exact.tsv（去重），并复制到游戏目录。"""
import io, os, shutil, sys

SRC = r"D:\Games\CMO\cn\simple\exact.tsv"
GAME = r"D:\Games\CMO\game\exact.tsv"
PARTS = [r"D:\Games\CMO\tools\scen_p%d.tsv" % i for i in range(4)]


def unesc(s):
    return (s.replace("\\t", "\t").replace("\\n", "\n")
             .replace("\\r", "\r").replace("\\\\", "\\"))


exist = set()
lines = io.open(SRC, encoding="utf-8").read().split("\n")
for ln in lines:
    if "\t" in ln:
        exist.add(ln.split("\t", 1)[0])

added = 0
skipped = 0
missing = []
for p in PARTS:
    if not os.path.exists(p):
        missing.append(os.path.basename(p))
        continue
    for ln in io.open(p, encoding="utf-8").read().split("\n"):
        ln = ln.rstrip("\r")
        if not ln or "\t" not in ln:
            continue
        k, v = ln.split("\t", 1)
        if not k or not v:
            continue
        if k in exist:
            skipped += 1
            continue
        exist.add(k)
        with io.open(SRC, "a", encoding="utf-8", newline="\n") as f:
            f.write(k + "\t" + v + "\n")
        added += 1

if missing:
    print("MISSING PARTS:", missing)
print("added", added, "skipped_dup", skipped)
shutil.copy2(SRC, GAME)
print("exact.tsv bytes", os.path.getsize(GAME))
