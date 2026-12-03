# 踩坑记录

按遇到的问题类型整理，都是实际撞出来的。

## 1. 注入器加载不到

`suf_launch`/`InstallShield` 那套无关，这里是 .NET 注入。

- **游戏真正的宿主进程是 `Command-main.exe`，不是 `Command.exe`。**
  `Command.exe`（338,432 字节）只是个 loader，起完就退，`Command-main.exe`（40,499,376 字节）才是本体。
  只改 `Command.exe.config` 的话，`AppDomainManager` 不会生效，模块列表里看不到 `CMOSimpleLoc`。
  必须复制成 **`Command-main.exe.config`**。
- 直接 `Start-Process Command.exe` 能起来；直接 `Start-Process Command-main.exe` 也行，
  但后者拿不到 loader 传递的环境，日志可能为空。

## 2. 启动崩溃：`Error in Application_Startup! 未将对象引用设置到对象的实例`

三个不同原因都能触发同一个报错，要分开排除：

1. **池注入太早**。稳定判定写成「连续 12 次 500ms 无增长」时，游戏加载早期池只到 1400 条就误判稳定，
   注入后破坏了后续加载的关键字符串。改成 **连续 40 次（20 秒）无增长且 `size > 4000`** 才安全。
2. **`Config\steam_api.ini` 是只读**。游戏启动要写这个文件，只读就抛拒绝访问。
   注意路径是 `Config\` 子目录下那个，不是根目录那个。
   `attrib -R -S -H` 清掉即可。
3. **根目录 `steam_api.ini` 缺失**。SKIDROW 的 `steam_api.dll` 需要它，缺了同样崩。
   `Config\` 和根目录两处都得有。

## 3. WPF 一碰就崩

`TranslateWpf` 里如果用 `LogicalTreeHelper.GetChildren` 兜底递归，游戏启动必崩。
**只走 `VisualTreeHelper`**，并且用 `BeginInvoke(DispatcherPriority.Background)`，
不要用 `Invoke`（会阻塞 UI 线程，表现为「加载中...」卡死）。

## 4. 战役列表、想定列表全空

日志里出现：

```
Function:ScenEdit_AddUnit (0) Error:列"类型"不属于表 。
Function:ScenEdit_AddUnit (0) Error:列"名称"不属于表 。
```

这是 .NET `DataTable` 的列名被翻译了。游戏内部按列名查表，`Type` 变成「类型」就查不到。

**修复**：池层对**单个单词**一律跳过（`s.IndexOf(' ') < 0` 直接 return），
再加一份约 60 词的 `PoolBlock` 黑名单（`type/name/class/id/status/value/count/...`），
单词翻译全部交给控件层按控件文本处理。

同样的原因会让 `playerCVA`、`PlayerAirfield` 变成 nil，
`QuickBattle` 的 Lua 报 `attempt to index a nil value`。

## 5. 想定正文翻译后不影响游戏，但 `<ScenDescription>` 不是界面看到的那份

`.scen` 的结构：

```xml
<ScenTitle>...</ScenTitle>
<ScenDescription>&lt;BODY&gt;&lt;FONT face=Calibri&gt;...</ScenDescription>
<Scenario_Compressed>EAAAABtR/+TODgp2a8MV6f/jMpKcis5FqNoNtEbBQwHe...</Scenario_Compressed>
```

`ScenDescription` 是外层明文（约 2KB），只够放「阵营 vs 阵营 / 时间 / 地图」这种抬头。
**「阵营选择与简报」窗口里那段完整简报在 `Scenario_Compressed` 里面**，是私有压缩格式。

实测过、**全部失败**的猜法（省得别人再试）：

| 猜测 | 结果 |
|---|---|
| Base64 → 跳过前 4 字节 → zlib / raw deflate / gzip / lzma | 全 fail |
| 同上，偏移 0/4/8 各试一遍 | 全 fail |
| 纯 Python 手写 LZ4 block 解码，偏移 0/4/8 | `zero offset` / `bad offset` |
| 7-Zip 26.03 直接开（含去 4 字节、8 字节） | `Cannot open the file as archive` |
| 偏移 0~200 暴力扫 raw-deflate / zlib / gzip / bz2 / lzma | 零命中 |

数据头是 `10 00 00 00 1b 51 ff e4 ce 0e 0a 76 6b c3 15 e9`，
`10 00 00 00` 像是 `.NET BinaryWriter.Write(int)` 写的 16，后面 `1b 51` 不是任何标准容器的 magic。
`Command-main.exe` 里 `SharpZipLib` 出现 60 次、`LZ4` 15 次、`SevenZip` 5 次、`Deflate` 18 次，
说明用的是其中之一，但头部被包了一层，没逆出来。

**可行方向**（未完成）：
用反射加载 `Command-main.exe`，找参数 `byte[]`、返回 `string` 的静态方法直接调；
或者进游戏打开 Scenario Editor 另存，看能否吐明文。

## 6. 按钮图改了半天不生效

工具栏那 13~15 个大按钮是 **WPF 的 `GameControlBar`**，控件 `DisplayStyle = Image`，
`Text` 全空、`Tag` 全空，`ToolTipText` 是英文提示。

真身图片在：

```
Symbols\Menu\Shortcuts\Large Buttons Bright\LgButtons_200_Bright-01..15.png
```

不是 `Symbols\Menu\Btn_*.png`，也不是 `Symbols\Menu\EngageAuto_large.png`
（那批是另一套，尺寸 100×36 或 200×72 混着，游戏读的是 `Shortcuts\` 下面那套 200×72）。

编号顺序跟界面顺序**不一致**，实测映射：

| NN | 原文 |
|---|---|
| 01 | Auto Engage Target |
| 02 | Throttle & Altitude |
| 03 | Magazines |
| 04 | Mounts & Weapons |
| 05 | Mission Editor |
| 06 | Manual Engage Target |
| 07 | Plot Course |
| 08 | Aircraft Operations |
| 09 | Sensors |
| 10 | Unit / Group Doctrine |
| 11 | Bearing Only Launch |
| 12 | Formation Editor |
| 13 | Boat Operations |
| 14 | Systems & Damage |
| 15 | Side Doctrine |

换图后**必须重启游戏**，图片是启动时加载的。

## 7. 进程杀不掉

游戏 `Command.exe` 的 manifest 是 `requireAdministrator`，进程起来就是提权状态。
普通权限下 `taskkill /F`、`Stop-Process -Force` 一律 `Access is denied`。

做法：写个 bat，再用 UAC 提权跑它：

```powershell
Start-Process -FilePath 'deploy.bat' -Verb RunAs -WindowStyle Hidden -Wait
```

## 8. 其它

- `aria2c` 对非自己下载的文件做 `-C -` 续传会把 ZIP 写坏（`7z t` 报 `CRC Failed` + `Headers Error`），
  宁可从头下。`aria2` 连某些 CDN 还会 `SSL/TLS handshake failure (80090308)`，换 `curl.exe` 就好。
- `PowerShell` 的 `ConvertFrom-Json` 读不了大小写重复 key 的 JSON，会报「字典包含重复的键」，
  处理中文词典这类数据请用 Python。
- `HtmlElementCollection` 里改 `InnerText` 只对叶子节点安全，有子节点的元素改了会吞掉子结构。
- `SAPI`/`HtmlDocument` 那套在游戏内嵌的 `WebBrowser` 上不一定有 `Body`，
  要判 null；简报窗口用的到底是不是 `WebBrowser` 还在确认中。
