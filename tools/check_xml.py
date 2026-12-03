# -*- coding: utf-8 -*-
import os, glob, xml.etree.ElementTree as ET
ROOT = r"D:\Games\CMO\game\Scenarios"
bad = []
for p in glob.glob(os.path.join(ROOT, "**", "*.campaign"), recursive=True) + glob.glob(os.path.join(ROOT, "**", "*.scen"), recursive=True):
    try:
        ET.parse(p)
    except Exception as e:
        bad.append((os.path.relpath(p, ROOT), str(e)[:90]))
print("total parsed:", len(glob.glob(os.path.join(ROOT,"**","*.campaign"),recursive=True)) + len(glob.glob(os.path.join(ROOT,"**","*.scen"),recursive=True)))
print("BAD:", len(bad))
for b in bad[:10]:
    print("  ", b[0], "|", b[1])
