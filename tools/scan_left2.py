import io,os,re,html
ROOT=r"D:\Games\CMO\game\Scenarios"
DESC=re.compile(r'<ScenDescription>(.*?)</ScenDescription>',re.S)
INNER=re.compile(r'(<([a-zA-Z][a-zA-Z0-9]*)(?:\s[^<>]*)?>)([^<>]+)(</\2>)')
SKIP={"script","style","title"}
tot=0; pending=[]
for dp,dn,fn in os.walk(ROOT):
    for f in fn:
        if not f.lower().endswith(".scen"): continue
        p=os.path.join(dp,f)
        t=io.open(p,encoding="utf-8-sig",errors="ignore").read()
        m=DESC.search(t)
        if not m: continue
        body=html.unescape(m.group(1))
        for mm in INNER.finditer(body):
            if mm.group(2).lower() in SKIP: continue
            s=re.sub(r'\s+',' ',mm.group(3).replace('\xa0',' ')).strip()
            if len(s)<15 or not re.search(r'[A-Za-z]',s): continue
            if re.search(r'[\u4e00-\u9fff]',s): continue
            if s.startswith('[LOADDOC]') or s.startswith('&nbsp') or len(s.strip('&nbsp; '))<10: continue
            tot+=1; pending.append((os.path.relpath(p,ROOT),s))
print("real remaining:",tot)
for x in pending: print("  ",x[0],"|",x[1][:110])
