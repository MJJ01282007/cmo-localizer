# -*- coding: utf-8 -*-
p = r"D:\Games\CMO\cn\simple\exact.tsv"
add = [
    ("Manual Engage Target", "手动交战目标"),
    ("Unit / Group Doctrine", "单位/编组条令"),
    ("Unit/Group Doctrine", "单位/编组条令"),
    ("Auto Engage\nTarget", "自动交战\n目标"),
]
s = open(p, encoding="utf-8").read()
if not s.endswith("\n"):
    s += "\n"
n = 0
for k, v in add:
    if k + "\t" in s:
        continue
    s += k.replace("\n", "\\n") + "\t" + v.replace("\n", "\\n") + "\n"
    n += 1
open(p, "w", encoding="utf-8", newline="\n").write(s)
print("appended", n)
