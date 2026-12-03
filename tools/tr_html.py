# -*- coding: utf-8 -*-
import re, os, glob, shutil, sys

DICT = r"D:\Games\CMO\cn\simple\exact.tsv"
ROOT = r"D:\Games\CMO\game\Scenarios"
BAK  = r"D:\Games\CMO\backup_scenarios_html"

d = {}
with open(DICT, encoding="utf-8") as f:
    for line in f:
        if line.startswith("#"):
            continue
        line = line.rstrip("\n")
        if "\t" not in line:
            continue
        k, v = line.split("\t", 1)
        k = k.replace("\\n", "\n").replace("\\t", "\t").replace("\\\\", "\\")
        v = v.replace("\\n", "\n").replace("\\t", "\t").replace("\\\\", "\\")
        d[k] = v
print("dict:", len(d))

INNER = re.compile(r'(<([a-zA-Z][a-zA-Z0-9]*)(?:\s[^<>]*)?>)([^<>]+)(</\2>)')
CJK = re.compile(r'[\u4e00-\u9fa5]')

def tr(text):
    n = re.sub(r'\s+', ' ', text).strip()
    if not n or len(n) < 2:
        return None
    if CJK.search(n):
        return None
    if n in d:
        return d[n]
    return None

files = glob.glob(os.path.join(ROOT, "**", "*.html"), recursive=True)
print("files:", len(files))

total_hit = 0
total_texts = 0
hit_files = 0
report = []

for p in files:
    try:
        s = open(p, encoding="utf-8-sig").read()
    except Exception as e:
        continue
    hits = [0]
    texts = [0]
    def rep(m):
        open_tag, tag, body, close_tag = m.group(1), m.group(2), m.group(3), m.group(4)
        if tag.lower() in ("script", "style", "title", "meta", "link"):
            return m.group(0)
        texts[0] += 1
        zh = tr(body)
        if zh is None:
            return m.group(0)
        hits[0] += 1
        return open_tag + zh + close_tag
    ns = INNER.sub(rep, s)
    total_hit += hits[0]
    total_texts += texts[0]
    if hits[0]:
        hit_files += 1
        report.append((os.path.relpath(p, ROOT), hits[0], texts[0]))
        if "--apply" in sys.argv:
            os.makedirs(BAK, exist_ok=True)
            rel = os.path.relpath(p, ROOT)
            dst = os.path.join(BAK, rel)
            os.makedirs(os.path.dirname(dst), exist_ok=True)
            if not os.path.exists(dst):
                shutil.copy2(p, dst)
            open(p, "w", encoding="utf-8-sig").write(ns)

print("texts=%d hit=%d files_with_hit=%d" % (total_texts, total_hit, hit_files))
for r in sorted(report, key=lambda x: -x[1])[:15]:
    print("  %-60s %d/%d" % (r[0][:60], r[1], r[2]))
