import io,os,re,html,json
root=r"D:\Games\CMO\game\Scenarios"
tot=0;files=0;blocks=[]
SKIP={"script","style","title"}
for dp,dn,fn in os.walk(root):
    for f in fn:
        if not f.lower().endswith('.scen'): continue
        p=os.path.join(dp,f)
        t=io.open(p,encoding='utf-8-sig',errors='ignore').read()
        m=re.search(r'<ScenDescription>(.*?)</ScenDescription>',t,re.S)
        if not m: continue
        raw=html.unescape(m.group(1))
        if re.search(r'[\u4e00-\u9fff]',raw): continue
        files+=1
        tot+=len(raw)
        for mm in re.finditer(r'(<([a-zA-Z][a-zA-Z0-9]*)(?:\s[^<>]*)?>)([^<>]+)(</\2>)',raw):
            if mm.group(2).lower() in SKIP: continue
            s=re.sub(r'\s+',' ',mm.group(3)).replace('\xa0',' ').strip()
            if len(s)<3 or not re.search(r'[A-Za-z]',s): continue
            blocks.append({"file":os.path.relpath(p,root),"text":s})
seen=set();uniq=[]
for b in blocks:
    if b["text"] in seen: continue
    seen.add(b["text"]);uniq.append(b)
print("scen files with desc",files,"raw chars",tot)
print("blocks",len(blocks),"unique",len(uniq),"uniq chars",sum(len(b["text"]) for b in uniq))
io.open(r"D:\Games\CMO\tools\scen_en.json","w",encoding="utf-8").write(json.dumps(uniq,ensure_ascii=False,indent=1))
