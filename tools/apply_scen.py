# -*- coding: utf-8 -*-
"""把 exact.tsv 里的译文写回 .scen 的 <ScenDescription>（HTML 实体转义区）。"""
import io, os, re, sys, html as H, shutil

DICT = r"D:\Games\CMO\cn\simple\exact.tsv"
ROOT = r"D:\Games\CMO\game\Scenarios"
BAK  = r"D:\Games\CMO\backup_scen"

INNER = re.compile(r'(<([a-zA-Z][a-zA-Z0-9]*)(?:\s[^<>]*)?>)([^<>]+)(</\2>)')
SKIP = {"script", "style", "title", "meta", "link"}
DESC = re.compile(r'(<ScenDescription>)(.*?)(</ScenDescription>)', re.S)


def unesc(s):
    return (s.replace("\\t", "\t").replace("\\n", "\n")
             .replace("\\r", "\r").replace("\\\\", "\\"))


def load_dict():
    d = {}
    for ln in io.open(DICT, encoding="utf-8"):
        ln = ln.rstrip("\n")
        if not ln or ln.startswith("#") or "\t" not in ln:
            continue
        k, v = ln.split("\t", 1)
        d[unesc(k)] = unesc(v)
    return d


def norm(s):
    return re.sub(r"\s+", " ", s.replace("\xa0", " ")).strip()


def translate_text(s, d):
    t = norm(s)
    if not t or re.search(r"[\u4e00-\u9fff]", t):
        return None
    v = d.get(t)
    if v is None or v == t:
        return None
    lead = len(s) - len(s.lstrip())
    trail = len(s) - len(s.rstrip())
    tail = s[len(s) - trail:] if trail else ""
    return s[:lead] + v + tail


def main(apply=False):
    d = load_dict()
    total_files = 0
    total_hits = 0
    changed = []
    for dp, dn, fn in os.walk(ROOT):
        for f in fn:
            if not f.lower().endswith(".scen"):
                continue
            p = os.path.join(dp, f)
            raw = io.open(p, encoding="utf-8-sig", errors="ignore").read()
            m = DESC.search(raw)
            if not m:
                continue
            body = H.unescape(m.group(2))

            cnt = [0]

            def rep(mm):
                if mm.group(2).lower() in SKIP:
                    return mm.group(0)
                v = translate_text(mm.group(3), d)
                if v is None:
                    return mm.group(0)
                cnt[0] += 1
                return mm.group(1) + v + mm.group(4)

            newbody = INNER.sub(rep, body)
            if cnt[0] == 0:
                continue
            total_files += 1
            total_hits += cnt[0]
            changed.append((os.path.relpath(p, ROOT), cnt[0]))
            if apply:
                esc = H.escape(newbody, quote=False)
                out = raw[:m.start(2)] + esc + raw[m.end(2):]
                dst = os.path.join(BAK, os.path.relpath(p, ROOT))
                os.makedirs(os.path.dirname(dst), exist_ok=True)
                if not os.path.exists(dst):
                    shutil.copy2(p, dst)
                io.open(p, "w", encoding="utf-8-sig", newline="").write(out)

    print("files_changed", total_files, "hits", total_hits)
    for c in changed[:15]:
        print("  ", c)
    if len(changed) > 15:
        print("   ...", len(changed) - 15, "more")


if __name__ == "__main__":
    main("--apply" in sys.argv)
