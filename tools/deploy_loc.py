import shutil, os, re
game = r"D:\Games\CMO\game"
simple = r"D:\Games\CMO\cn\simple"
shutil.copy2(os.path.join(simple,"CMOSimpleLoc.dll"), os.path.join(game,"CMOSimpleLoc.dll"))
shutil.copy2(os.path.join(simple,"exact.tsv"), os.path.join(game,"exact.tsv"))

src = os.path.join(game,"Command.exe.config")
dst = os.path.join(game,"Command-main.exe.config")
cfg = open(src, encoding="utf-8-sig").read()
inject = '''  <runtime>
    <appDomainManagerAssembly value="CMOSimpleLoc, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null" />
    <appDomainManagerType value="CMOSimpleLoc.LocalizerDM" />
'''
# 插到第一个 <runtime> 之后
idx = cfg.find("<runtime>")
cfg2 = cfg[:idx+len("<runtime>")] + "\n" + inject.split("<runtime>")[1] if False else cfg[:idx+len("<runtime>")] + "\n    <appDomainManagerAssembly value=\"CMOSimpleLoc, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null\" />\n    <appDomainManagerType value=\"CMOSimpleLoc.LocalizerDM\" />\n" + cfg[idx+len("<runtime>"):]
open(dst, "w", encoding="utf-8").write(cfg2)
print("config written", os.path.getsize(dst))
print(cfg2[:600])
