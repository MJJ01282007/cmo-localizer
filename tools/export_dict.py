import json, os
src = r"D:\Games\CMO\cn\pack\CMOLocalizer.json"
j = json.load(open(src, encoding="utf-8"))
exact = j["exact"]; words = j["words"]

def esc(s):
    return s.replace("\\", "\\\\").replace("\t", "\\t").replace("\n", "\\n").replace("\r", "\\r")

out = r"D:\Games\CMO\cn\simple\exact.tsv"
os.makedirs(os.path.dirname(out), exist_ok=True)
n = 0
with open(out, "w", encoding="utf-8", newline="\n") as f:
    f.write("#CMODICT\t1\n")
    for k, v in exact.items():
        if not k or not v: continue
        if k == v: continue
        f.write(esc(k) + "\t" + esc(v) + "\n"); n += 1
    for k, v in words.items():
        if not k or not v or k == v: continue
        f.write("#W\t" + esc(k) + "\t" + esc(v) + "\n"); n += 1
print("lines", n, "bytes", os.path.getsize(out))
