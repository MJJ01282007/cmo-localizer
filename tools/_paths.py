# -*- coding: utf-8 -*-
"""统一路径配置。

改这里，或者用环境变量覆盖，不要改各个脚本里的硬编码路径。

环境变量：
    CMO_GAME   游戏安装目录（Command-main.exe 所在目录）
    CMO_WORK   工作目录（默认本仓库根目录）
    CMO_DICT   词典文件路径（默认 <WORK>/dict/exact.tsv）
"""
import os

DEFAULT_GAME = r"C:\Program Files (x86)\Steam\steamapps\common\Command - Modern Operations"

WORK = os.environ.get("CMO_WORK") or os.path.abspath(
    os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
)
GAME = os.environ.get("CMO_GAME") or DEFAULT_GAME
DICT = os.environ.get("CMO_DICT") or os.path.join(WORK, "dict", "exact.tsv")

SCEN = os.path.join(GAME, "Scenarios")
BUILD = os.path.join(WORK, "build")
BACKUP = os.path.join(WORK, "backup")
BACKUP_SCEN = os.path.join(BACKUP, "scen")
BACKUP_HTML = os.path.join(BACKUP, "html")


def check(verbose=True):
    """检查关键路径是否存在，打印一份体检表。"""
    rows = [("GAME", GAME), ("SCEN", SCEN), ("DICT", DICT), ("WORK", WORK)]
    ok = True
    for name, p in rows:
        exists = os.path.exists(p)
        if verbose:
            print("%-10s %s  %s" % (name, "OK " if exists else "MISS", p))
        if not exists and name in ("GAME", "SCEN"):
            ok = False
    if verbose and not ok:
        print("\n请设置环境变量 CMO_GAME 指向游戏安装目录，例如：")
        print(r'  set CMO_GAME=D:\Games\Command - Modern Operations')
    return ok


if __name__ == "__main__":
    check()
