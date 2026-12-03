# -*- coding: utf-8 -*-
"""Build missing_zh.tsv from missing_blocks.json + zh_p*.json translation parts."""
import json, os, re, glob, sys
import _paths as P

BASE = r"P.WORK"
SRC = os.path.join(BASE, "missing_blocks.json")
OUT = os.path.join(BASE, "missing_zh.tsv")

def esc(s):
    return (s.replace("\\", "\\\\")
             .replace("\t", "\\t")
             .replace("\n", "\\n")
             .replace("\r", "\\r"))

data = json.load(open(SRC, encoding="utf-8"))
n = len(data)

zh = {}
for f in sorted(glob.glob(os.path.join(BASE, "zh_p*.json"))):
    part = json.load(open(f, encoding="utf-8"))
    for k, v in part.items():
        k = int(k)
        if k in zh and zh[k] != v:
            print("CONFLICT idx", k)
        zh[k] = v

missing = [i for i in range(n) if i not in zh]
if missing:
    print("MISSING IDX:", missing)
    sys.exit(1)

lines = []
for i, item in enumerate(data):
    en = item["en"]
    t = zh[i]
    lines.append(esc(en) + "\t" + esc(t))

with open(OUT, "w", encoding="utf-8", newline="\n") as f:
    f.write("\n".join(lines) + "\n")

# ---- self check ----
raw = open(OUT, "rb").read()
print("BOM:", raw[:3] == b"\xef\xbb\xbf")
txt = raw.decode("utf-8")
rows = txt.split("\n")
if rows and rows[-1] == "":
    rows = rows[:-1]
print("LINES:", len(rows), "EXPECTED:", n)
bad_tab = [i for i, r in enumerate(rows) if r.count("\t") != 1]
print("BAD_TAB_ROWS:", len(bad_tab), bad_tab[:5])
cjk = re.compile(r"[\u4e00-\u9fff]")
no_cjk = [i for i, r in enumerate(rows) if not cjk.search(r.split("\t")[1])]
# 纯符号分隔线 / 纯 ASCII 标识行（舰名、番号、引用出处）不属于需汉化的正文
ident = []
for i in no_cjk:
    zh_side = rows[i].split("\t")[1].strip()
    if re.fullmatch(r"[-–—\s]+", zh_side) or re.fullmatch(r"[\x20-\x7e，、]+", zh_side):
        ident.append((i, zh_side))
print("NO_CJK_ROWS:", len(no_cjk), no_cjk)
print("  of which pure-identifier/symbol rows:", len(ident))
for i, s in ident:
    print("    ", i, repr(s[:60]))
print("NO_CJK_UNEXPLAINED:", len(no_cjk) - len(ident))
real_nl = [i for i, r in enumerate(rows) if "\r" in r]
print("CR_ROWS:", len(real_nl))
# english sentence leakage check: 4+ consecutive ascii words in translation
word = re.compile(r"[A-Za-z][A-Za-z\-']*(?:\s+[A-Za-z][A-Za-z\-']*){3,}")
leak = [(i, word.search(rows[i].split("\t")[1]).group(0)) for i in range(len(rows))
        if word.search(rows[i].split("\t")[1])]
print("EN_RUN_ROWS:", len(leak))
for i, s in leak[:15]:
    print("   ", i, s)
print("BYTES:", len(raw))
print("FIRST3:")
for r in rows[:3]:
    print("   " + r[:160])
