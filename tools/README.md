# tools

词典与想定的处理脚本。全部是裸 Python 3，只依赖标准库，路径写在脚本顶部，改一下就能跑。

## 词典

| 脚本 | 作用 |
|---|---|
| `export_dict.py` | 从 `CMOLocalizer.json`（上游 CMO_CN 的数据）导出 `exact.tsv`，处理 `\\` `\t` `\n` `\r` 转义 |
| `merge_dict.py` | 把一批 TSV 追加进 `exact.tsv` 并去重 |
| `build_tsv.py` | 把分片翻译结果拼成一份 TSV，带自检（空行数、原文回环比对） |
| `add_words.py` | 手补少量词条 |
| `analyze_dict.py` | 统计单字/多字词条，列出「有风险」的单词（这些会被池层黑名单挡住） |

`exact.tsv` 格式：

```
#CMODICT	1
Auto Engage Target	自动交战目标
Throttle & Altitude	油门与高度
#W	stop	停止
```

首行是标记，之后是 `英文<TAB>中文`，`#W\t` 前缀的是词级条目。

## 想定

| 脚本 | 作用 |
|---|---|
| `scen_scan.py` | 扫全部 `.scen` 的 `<ScenDescription>`，输出待翻文本 JSON |
| `split_scen.py` | 把待翻文本切片，方便丢给多个翻译作业并行 |
| `apply_scen.py` | 把译文写回 `<ScenDescription>`（`H.unescape` → 替换 → `H.escape`），备份到 `backup_scen/` |
| `scan_missing.py` | 扫出还没翻的块 |
| `scan_left2.py` | 同上，但排掉 `[LOADDOC]` 引用标记与纯 `&nbsp;` |
| `check_xml.py` | 校验写回后 264 个 XML 是否全部可解析 |

**`apply_scen.py` 里 `norm()` 必须带 `.replace("\xa0", " ")`**，
否则含 `&nbsp;` 的段落 key 对不上，命中率会从 1487 掉到 1。

## HTML

| 脚本 | 作用 |
|---|---|
| `tr_html.py` | 替换 HTML 文本节点（`<tag>text</tag>`），跳过 script/style/title/meta/link，写回保留 BOM |
| `tr_html2.py` | 对含内层标签的 block（p/li/h1-6）做整块纯文本匹配 |
| `tr_html3.py` | 先把 block 内部换行压平再匹配，解决段落跨行导致漏翻 |
| `tr_rest_html.py` | 兜底：专治前面三个脚本漏掉的「无中文」文件 |

建议顺序：`tr_html.py` → `tr_html2.py` → `tr_html3.py` → 重扫 → `tr_rest_html.py`。

## 部署

| 脚本 | 作用 |
|---|---|
| `deploy_loc.py` | 复制 DLL 与词典进游戏目录，并给 `Command-main.exe.config` 插入 `appDomainManager` 两行 |

`deploy_loc.py` 只做静态部署；**进程在跑的时候要先 kill**，否则文件被占。
提权场景（游戏 `requireAdministrator`）参考 `docs/踩坑记录.md` 第 7 节。
