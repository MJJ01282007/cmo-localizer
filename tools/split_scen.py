import io,json
p=r"D:\Games\CMO\tools\scen_en.json"
d=json.load(io.open(p,encoding="utf-8"))
n=len(d); parts=4; per=(n+parts-1)//parts
for i in range(parts):
    seg=d[i*per:(i+1)*per]
    if not seg: continue
    out=r"D:\Games\CMO\tools\scen_p%d.json"%i
    io.open(out,"w",encoding="utf-8").write(json.dumps(seg,ensure_ascii=False,indent=1))
    print(out,len(seg),sum(len(x["text"]) for x in seg))
