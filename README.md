# CMO 简体中文本地化引擎（CMOSimpleLoc）

针对 **Command: Modern Operations**（《指挥：现代行动》）的**非侵入式**简体中文注入器。
不改游戏主程序、不依赖特定构建号的偏移表，靠运行时反射定位字符串池做就地替换。

> 当前验证版本：**v1.07 – Build 1567 + 26 DLC**（SKIDROW repack / FitGirl repack 装出来的那份）。
> 理论上对 v1.08 / v1.10 同样可用，因为定位靠结构特征而不是硬编码偏移。

---

## 为什么不用现成的 CMO_CN

[mj8724/CMO_CN](https://github.com/mj8724/CMO_CN) 是目前质量最高的 CMO 汉化，但它的核心是**硬编码二进制偏移表**，
只适配 **Build 1900.24（v1.10）**。项目从 2026 年上线起第一个版本就只吃 v1.10，不存在适配 Build 1567 的历史版本。

在 v1.07 上强装它的结果：状态文件报 `outOfRange=355`，启动直接崩在 `Application_Startup`。

本项目换了个思路：**不去猜偏移，直接遍历运行时真实存在的字符串池**，所以跟构建号解耦。

---

## 原理

游戏把界面文本、想定描述、数据库词条统一存进一个静态三件套：

```csharp
static List<string> strList;   // 全部台词
static List<int>    offList;   // 每条在 buf 里的偏移
static byte[]       buf;       // 索引表（存 strList 的下标）
```

注入点用 .NET 官方的 `AppDomainManager` 机制，在游戏程序集加载前拿到控制权：

```xml
<!-- Command-main.exe.config -->
<runtime>
  <appDomainManagerAssembly value="CMOSimpleLoc, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null" />
  <appDomainManagerType value="CMOSimpleLoc.LocalizerDM" />
</runtime>
```

`InitializeNewDomain` 里起一个后台线程，走三步：

1. **找池** —— 反射扫全部已加载程序集，找同时具备 `List<string>` + `List<int>` + `byte[]` 三个静态字段的类，
   校验 `strList.Count == offList.Count`、`buf.Length > 10000`、抽样非控制字符占比过半。
   实测池类型名是 `SG9KiyIbtdgGDf12qr.z2jc63fLkugS1X8Q9N` 这种混淆名，**每次构建都可能变，所以只能靠结构认**。
2. **等稳定** —— 启动阶段池会从 900 多条涨到 4900 条左右。连续 20 秒不增长且已过 4000 才动手，
   过早注入会破坏启动关键串，导致 `Error in Application_Startup!`。
3. **就地替换** —— 遍历 `strList`，命中的条目直接改成中文。游戏所有引用点自动跟着变。

池翻译只做**多词短语**，单词一律放行给控件层处理。原因：游戏内部用 `DataTable` 的列名查表，
把 `Type` 翻成「类型」会让 `Error:列"类型"不属于表` 直接把战役列表打空。

控件层另走三条路：WinForms 控件树 / ToolStrip 菜单项、WPF 可视化树（`VisualTreeHelper`，不碰逻辑树，否则崩）、
`WebBrowser` 的 DOM 遍历。

---

## 目录

```
src/   CMOSimpleLoc.cs        注入器源码（单文件，C# 5 语法，.NET Framework 4.0 编译器可编）
dict/  exact.tsv              英中对照词典，74k+ 条（制表符分隔，首行 #CMODICT	1）
tools/ 词典导出 / 想定翻译 / html 翻译 / 部署脚本
docs/  技术细节与已知问题
```

---

## 编译

只用系统自带的 .NET Framework 编译器，不需要 VS / MSBuild / dotnet SDK：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

等价于：

```powershell
$wpf = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF'
& 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' `
  /nologo /target:library /optimize+ /platform:anycpu `
  /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Xaml.dll /r:System.Data.dll `
  "/r:$wpf\WindowsBase.dll" "/r:$wpf\PresentationCore.dll" "/r:$wpf\PresentationFramework.dll" `
  "/r:$wpf\WindowsFormsIntegration.dll" "/r:$wpf\UIAutomationClient.dll" "/r:$wpf\UIAutomationTypes.dll" `
  /out:build\CMOSimpleLoc.dll src\CMOSimpleLoc.cs
```

---

## 安装

1. 把 `CMOSimpleLoc.dll` 和 `exact.tsv` 丢进游戏根目录。
2. 找根目录下的 `Command.exe.config`，复制一份改名 `Command-main.exe.config`
   （游戏真正的宿主进程叫 `Command-main.exe`，`Command.exe` 只是个 loader，改错文件注入器不会加载）。
3. 在 `Command-main.exe.config` 的第一个 `<runtime>` 后面插入上面那两行 `appDomainManager*`。
4. 启动游戏。日志落在游戏根目录 `CMOSimpleLoc.log`。

一键化：改 `tools/deploy_loc.py` 里的路径后运行，或参考 `build.ps1` 末尾的部署段。

---

## 已覆盖

- 主界面、菜单栏、工具栏、右键菜单、全部窗口标题
- 消息日志区、右侧单位/编队面板（WPF）
- 快速交战生成器 HTML、数据库模板 HTML（`DB/Templates/*.html`）
- 全部 254 个想定的 `<ScenDescription>` 与其中 362 个附带 html 简报
- 快捷按钮图片（`Symbols/Menu/Shortcuts/Large Buttons Bright/LgButtons_200_Bright-01..15.png`）

## 未覆盖 / 已知问题

- `.scen` 里的 `<Scenario_Compressed>` 是同人私有压缩格式（`CompressVersion=5`），
  里面的**阵营简报正文**解不开。目前靠 `WebBrowser` DOM 翻译兜，但简报窗口的控件类型还没确认。
- 数据库装备名（`.db3`）未动，仍是英文。
- `QuickBattle` 的 Lua 脚本会报 `attempt to index a nil value (global 'PlayerAirfield')`，与汉化无关，是脚本环境缺对象。
- 想定文件里的英文文件名（剧本列表里的 `A Helping Hand, 1979`）未翻译。

---

## 数据来源

词典中的想定描述、界面词条派生自 [mj8724/CMO_CN](https://github.com/mj8724/CMO_CN) 的公开数据，
本仓库只提供另一条与之互补的实现路径（适配旧构建号）。如果上游愿意合并，欢迎直接取用。

本项目不包含任何游戏本体文件。
