# -*- coding: utf-8 -*-
import re, os, glob, json
DICT = r"D:\Games\CMO\cn\simple\exact.tsv"
ROOT = r"D:\Games\CMO\game\Scenarios"
d = set()
with open(DICT, encoding="utf-8") as f:
    for line in f:
        if line.startswith("#"): continue
        k = line.split("\t",1)[0]
        d.add(k.replace("\\n","\n"))
CJK = re.compile(r'[\u4e00-\u9fa5]')
BLOCK = re.compile(r'<(p|li|h[1-6]|td|div)(\s[^<>]*)?>(.*?)</\1>', re.I|re.S)
TAG = re.compile(r'<[^>]+>')
missing = {}
files = glob.glob(os.path.join(ROOT,"**","*.html"), recursive=True)
for p in files:
    try: s = open(p, encoding="utf-8-sig").read()
    except: continue
    for m in BLOCK.finditer(s):
        body = m.group(3)
        if re.search(r'<(script|style)', body, re.I): continue
        plain = re.sub(r'\s+',' ', TAG.sub(" ", body)).strip()
        plain = plain.replace("&nbsp;"," ").strip()
        if len(plain) < 8 or CJK.search(plain): continue
        if plain in d: continue
        missing[plain] = missing.get(plain, 0) + 1
lst = sorted(missing.items(), key=lambda x: -len(x[0]))
print("unique missing blocks:", len(lst))
tot = sum(len(k) for k,_ in lst)
print("total chars:", tot)
out = r"D:\Games\CMO\tools\missing_blocks.json"
json.dump([{"en":k,"n":v} for k,v in lst], open(out,"w",encoding="utf-8"), ensure_ascii=False, indent=1)
print("written", out)
for k,v in lst[:10]: print("  [%d] %s" % (len(k), k[:110]))
