# -*- coding: utf-8 -*-
"""把 tools/*.py 里硬编码的本地路径换成 _paths 引用。"""
import io, os, re

TOOLS = os.path.dirname(os.path.abspath(__file__))

# 长串在前，避免被短串先吃掉
SUBS = [
    (r'D:\Games\CMO\game\Scenarios', 'P.SCEN'),
    (r'D:\Games\CMO\cn\simple\exact.tsv', 'P.DICT'),
    (r'D:\Games\CMO\cn\simple', 'P.BUILD'),
    (r'D:\Games\CMO\backup_scenarios_html', 'P.BACKUP_HTML'),
    (r'D:\Games\CMO\backup_scen', 'P.BACKUP_SCEN'),
    (r'D:\Games\CMO\game', 'P.GAME'),
    (r'D:\Games\CMO\tools', 'P.WORK'),
    (r'D:\Games\CMO', 'P.WORK'),
]

changed = []
for fn in sorted(os.listdir(TOOLS)):
    if not fn.endswith('.py') or fn in ('_paths.py', '_fix_paths.py'):
        continue
    p = os.path.join(TOOLS, fn)
    s = io.open(p, encoding='utf-8', errors='surrogateescape').read()
    if 'D:\\Games\\CMO' not in s:
        continue
    orig = s
    for a, b in SUBS:
        s = s.replace(a, b)
        s = s.replace(a.replace('\\', '\\\\'), b)  # 双反斜杠写法
    # 加 import
    if 'import _paths as P' not in s:
        lines = s.split('\n')
        ins = 0
        for i, ln in enumerate(lines[:15]):
            if ln.startswith('import ') or ln.startswith('from '):
                ins = i + 1
        lines.insert(ins, 'import _paths as P')
        s = '\n'.join(lines)
    if s != orig:
        io.open(p, 'w', encoding='utf-8', newline='').write(s)
        changed.append(fn)

print('changed %d: %s' % (len(changed), ', '.join(changed)))
