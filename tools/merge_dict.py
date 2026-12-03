import _paths as P
# -*- coding: utf-8 -*-
src = r"P.WORK\missing_zh.tsv"
dst = r"P.DICT"
ex = open(dst, encoding="utf-8").read()
keys = set()
for line in ex.split("\n"):
    if line.startswith("#") or "\t" not in line: continue
    keys.add(line.split("\t",1)[0])
add = []
for line in open(src, encoding="utf-8"):
    line = line.rstrip("\n")
    if "\t" not in line: continue
    k = line.split("\t",1)[0]
    if k in keys: continue
    add.append(line); keys.add(k)
if add:
    if not ex.endswith("\n"): ex += "\n"
    ex += "\n".join(add) + "\n"
open(dst, "w", encoding="utf-8", newline="\n").write(ex)
print("appended", len(add))
