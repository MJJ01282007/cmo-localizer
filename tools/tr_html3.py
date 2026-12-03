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
BLOCK = re.compile(r'<(p|li|h[1-6]|td|div)(\s[^<>]*)?>(.*?)</\1>', re.I | re.S)
INNER = re.compile(r'(<([a-zA-Z][a-zA-Z0-9]*)(?:\s[^<>]*)?>)([^<>]+)(</\2>)')
def tr(t):
    n = re.sub(r'\s+', ' ', t).strip()
    if len(n) < 2 or CJK.search(n): return None
    return d.get(n)
def flatten(m):
    tag, attrs, body = m.group(1), m.group(2) or "", m.group(3)
    if re.search(r'<(script|style)', body, re.I): return m.group(0)
    body = re.sub(r'\s*\r?\n\s*', ' ', body)
    body = re.sub(r'\s{2,}', ' ', body)
    return "<%s%s>%s</%s>" % (tag, attrs, body, tag)
files = glob.glob(os.path.join(ROOT,"**","*.html"), recursive=True)
nf = nh = 0
for p in files:
    try: s = open(p, encoding="utf-8-sig").read()
    except: continue
    s2 = BLOCK.sub(flatten, s)
    c = [0]
    def rep(m):
        ot, tag, body, ct = m.group(1), m.group(2), m.group(3), m.group(4)
        if tag.lower() in ("script","style","title","meta","link"): return m.group(0)
        if body.strip() in ("&nbsp;",): return m.group(0)
        zh = tr(body)
        if zh is None: return m.group(0)
        c[0] += 1
        return ot + zh + ct
    s2 = INNER.sub(rep, s2)
    if c[0]:
        nf += 1; nh += c[0]
        rel = os.path.relpath(p, ROOT); dst = os.path.join(BAK, rel)
        os.makedirs(os.path.dirname(dst), exist_ok=True)
        if not os.path.exists(dst): shutil.copy2(p, dst)
        if "--apply" in sys.argv: open(p,"w",encoding="utf-8-sig").write(s2)
print("pass3 files=%d hits=%d" % (nf, nh))
