# -*- coding: utf-8 -*-
import re, os, glob, shutil, sys

DICT = r"D:\Games\CMO\cn\simple\exact.tsv"
ROOT = r"D:\Games\CMO\game\Scenarios"
BAK  = r"D:\Games\CMO\backup_scenarios_html"

d = {}
with open(DICT, encoding="utf-8") as f:
    for line in f:
        if line.startswith("#"): continue
        line = line.rstrip("\n")
        if "\t" not in line: continue
        k, v = line.split("\t", 1)
        d[k.replace("\\n","\n")] = v.replace("\\n","\n")

CJK = re.compile(r'[\u4e00-\u9fa5]')
TAG = re.compile(r'<[^>]+>')
BLOCK = re.compile(r'<(p|li|h[1-6])(\s[^<>]*)?>(.*?)</\1>', re.I | re.S)

def tr(text):
    n = re.sub(r'\s+', ' ', text).strip()
    if len(n) < 3 or CJK.search(n): return None
    return d.get(n)

def rep(m):
    tag, attrs, body = m.group(1), m.group(2) or "", m.group(3)
    if CJK.search(body): return m.group(0)
    if body.count("<") > 6: return m.group(0)
    plain = TAG.sub(" ", body)
    zh = tr(plain)
    if zh: return "<%s%s>%s</%s>" % (tag, attrs, zh, tag)
    return m.group(0)

files = glob.glob(os.path.join(ROOT, "**", "*.html"), recursive=True)
nfiles = nhits = 0
for p in files:
    try: s = open(p, encoding="utf-8-sig").read()
    except: continue
    c = [0]
    def repc(m):
        r = rep(m)
        if r != m.group(0): c[0] += 1
        return r
    ns = BLOCK.sub(repc, s)
    if c[0]:
        nfiles += 1; nhits += c[0]
        rel = os.path.relpath(p, ROOT)
        dst = os.path.join(BAK, rel)
        os.makedirs(os.path.dirname(dst), exist_ok=True)
        if not os.path.exists(dst): shutil.copy2(p, dst)
        if "--apply" in sys.argv:
            open(p, "w", encoding="utf-8-sig").write(ns)
print("pass2 files=%d hits=%d" % (nfiles, nhits))
