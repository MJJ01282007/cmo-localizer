# -*- coding: utf-8 -*-
import io,os,re,sys
DICT=r"D:\Games\CMO\cn\simple\exact.tsv"
ROOT=r"D:\Games\CMO\game\Scenarios"
ex={}
for ln in io.open(DICT,encoding="utf-8"):
    ln=ln.rstrip("\n")
    if not ln or ln.startswith("#") or "\t" not in ln: continue
    k,v=ln.split("\t",1)
    def un(s):
        return s.replace("\\t","\t").replace("\\n","\n").replace("\\r","\r").replace("\\\\","\\")
    ex[un(k)]=un(v)
INNER=re.compile(r'(<([a-zA-Z][a-zA-Z0-9]*)(?:\s[^<>]*)?>)([^<>]+)(</\2>)')
SKIP={"script","style","title","meta","link"}
def norm(s): return re.sub(r'\s+',' ',s).strip()
def tr(s):
    t=norm(s)
    if not t: return None
    if re.search(r'[\u4e00-\u9fff]',t): return None
    v=ex.get(t)
    if v is None: return None
    if v==t: return None
    lead=len(s)-len(s.lstrip()); trail=len(s)-len(s.rstrip())
    return s[:lead]+v+(s[len(s)-trail:] if trail else "")
files=0; hits=0; changed=[]
for dp,dn,fn in os.walk(ROOT):
    for f in fn:
        if not f.lower().endswith(".html"): continue
        p=os.path.join(dp,f)
        raw=io.open(p,encoding="utf-8-sig",errors="ignore").read()
        if re.search(r'[\u4e00-\u9fff]',raw): continue
        files+=1
        n=[0]
        def rep(m):
            if m.group(2).lower() in SKIP: return m.group(0)
            v=tr(m.group(3))
            if v is None: return m.group(0)
            n[0]+=1
            return m.group(1)+v+m.group(4)
        out=INNER.sub(rep,raw)
        if n[0]>0:
            io.open(p,"w",encoding="utf-8-sig",newline="").write(out)
            hits+=n[0]; changed.append((os.path.relpath(p,ROOT),n[0]))
print("scanned-noCJK",files,"hits",hits)
for c in changed[:20]: print("  ",c)
