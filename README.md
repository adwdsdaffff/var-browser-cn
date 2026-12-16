# var browser 中文版

VaM（Virt-A-Mate）的 BepInEx 插件，在游戏内浏览与安装 `.var` 包、加载场景/预设、管理 Hub 下载与缺失依赖。

本仓库是对上游 [sFisherE/var_browser](https://github.com/sFisherE/var_browser) `v0.15` 的持续维护分支，当前版本 **0.18.30**，面向中文用户。

## 安装

1. 关闭 VaM。
2. 把 `release/v0.18.30/BepInEx` 与 `release/v0.18.30/Custom` 覆盖到 VaM 根目录；已装过旧版的，只覆盖 `BepInEx/plugins/var_browser.dll` 即可。
3. 启动游戏，按 `Ctrl+Shift+V` 打开主窗口。

## 0.18.30 改了什么

- **修复游戏自带 Hub 的列表缩略图空白**：VaM 原生 `ImageLoaderThreaded` 读的纹理缓存 meta 是 `.vamcachemeta`（数据文件路径 + `meta`）。之前 var_browser 改成 `.vamcache.meta` 并在启动时删除旧 `.vamcachemeta`，原生加载器看到 `.vamcache` 数据文件却找不到 meta，报 `Missing cache meta file`/贴图无效。现在改回原生命名，读取时兼容两种；启动时一次性把旧的 `.vamcache.meta` 复制成 `.vamcachemeta`（不删除任何文件，后台线程执行）。
- **按包（场景）清理缓存**：包从扫描根删除、被“清理无效包”或“清理旧版本”移走时，后台只清该包条目对应的贴图缓存（`Cache/Textures`）、AssetBundle 缓存（`Cache/var_browser_cache/ab`）和包缓存 json（`Cache/AllPackagesJSON/v2/<uid>.json`）。不打开 zip（用包缓存里的条目名称/大小/时间）；不碰依赖包、Hub URL 图、配置和 VaM 自身缓存。普通卸载/移动（uid 仍注册）不清；无删除时零开销。
- **图片加载诊断**：图片加载失败会写 Verbose 日志 `image load failed: <URL> - <错误>`。
- **超时修复**：队首图片重试时新建的 `UnityWebRequest` 也设置 15 秒超时，避免连接挂住阻塞整个缩略图队列。
- 其余历史改动见 [CHANGELOG.md](CHANGELOG.md)。

## 0.18.29 改了什么

- **修复 Hub 详情页“货不对板”**：Hub 列表项用了对象池，刷新/翻页后旧列表项的按钮监听没有解绑，同一个“打开详情”按钮上叠了旧资源和新资源两个回调，点一次会发两次详情请求，两个响应谁后到谁把网页地址写进共享面板，于是点进去的网页和点击的资源对不上。现在列表项销毁和放回池时都会解绑 `openDetail` / `payTypeAndCategorySelect` / `creatorSelect` 三个按钮监听。
- Hub 详情路径补了 Verbose 日志（`OpenDetail` / `navigate web` / `detail received` 的 resource_id），方便排查。

## 0.18.28 改了什么

本版没有新功能，全部是稳定性与性能修复：

- **异常处理**：安装、卸载、全部卸载、移入 InvalidPackages 的 `File.Move` 都加了异常处理，文件被占用时记录日志后继续，不再中断整批操作。
- **索引同步**：安装/卸载移动后更新 `packagesByPath`，同路径重复 uid 警告消失。
- **包指纹**：改为所有 `.var` 的「相对路径 + 大小 + mtime」哈希，子目录里替换包不再被跳过扫描。
- **重复 uid 规则**：AutoInstall > AddonPackages > 外观 > 插件 > 姿势 > 资产 > mtime。
- **线程安全**：后台纹理/资源加载与扫描共用索引锁；包内流每次打开独立 `ZipFile`，不再与主线程共用同一个 zip。
- **性能**：按需单条构造条目、列表查询结果缓存、「全部卸载」放后台线程。

## 0.18.27 改了什么

- **不再每次全量重扫**：旧缓存的时间戳存成了本地 FileTime（比 UTC 多 8 小时），原来每次刷新都判定过期、重扫全部包。现在按「缓存文件比 .var 新 + 大小一致」判断，包更新会自动失效，其余直接复用。
- **按钮状态不再串**：安装/卸载后立即更新包路径并刷新按钮，点一次就变蓝；列表查询不再改写按钮自己的路径，避免点 A 影响 B；扫描期间查不到条目时保留原状态，不再刷白。
- **已安装数量稳定**：改为按文件系统统计 `AddonPackages` 下的 `.var` 数量，不再随扫描中间态来回跳。
- **重复包保险**：同 uid 重复包不再自动注销替换（保留先注册的一份并记警告），避免包对象反复重建导致状态乱跳。

## 0.18.26 改了什么

- **UI 缩放修复**（合并 PR #1）：缩放支点改到窗口左上角，点 `+`/`-` 不再让窗口跳位；窗口始终夹在屏幕内；顶到上限时 `+` 置灰；标题栏拖动与鼠标 1:1。
- **分辨率自适应**：新增 `[UI] ScaleWithResolution`（默认 `true`），按 1920×1080 基准等比放大（4K → 2.0x，1440p → 1.33x，1080p/720p 不变）；`Scale` 改为相对倍率，硬上限放宽到 6.0x。
- 升级提示：手工把 `Scale` 设成 >1 补偿过分辨率的用户，升级后把 `Scale` 改回 1 即可；`Position` 改为屏幕像素，第一次启动位置可能偏一点。

## 0.18.25 新增

- **场景列表单独卸载**：场景选择页里，每个包内、已安装的场景多一个「卸载」按钮，点两次确认后把该场景所属的 `.var` 从 `AddonPackages` 移回 `AllPackages`。
- 包正在被当前场景使用时，按钮显示「正在使用」并禁用，避免卸载后当前场景丢资源。
- 本地场景文件（`Saves/scene` 下的真实 json）不显示卸载按钮。

## 0.18.24 改了什么

- **AssetBundle 缓存重构**（0.18.23 / 0.18.24）：首次加载场景不再同步写 `.ab` 缓存（原来一个复杂场景要写 1–3 GB，机械盘/杀软环境下表现为“打开场景一直未响应”）；缓存 key 改为带包标识、包内路径、大小和 zip 条目时间戳，修掉“不同包同名同大小互相命中”和“包原地重打包后仍读旧缓存”；损坏缓存自动删除重建。
- **容量管理**：新增 `AssetBundleCacheLimitMB`（默认 4096，0 = 不限），启动 60 秒后按最后写入时间修剪到上限的 90%，之后每写入 512 MB 再修剪一次。
- **修复**：`LoadFromMemoryAsync` 对部分压缩块失败时自动回退为文件加载；`creator.name.latest:/...` 别名路径用包索引解析成实际版本。
- **Hub 缩略图**（0.18.22）：最多 3 路并发 + 15 秒超时 + 2 次重试；Hub 详情页“返回”统一回到列表。
- 其余改动见 [CHANGELOG.md](CHANGELOG.md)。

## 仓库结构

| 路径 | 内容 |
|---|---|
| `release/v0.18.30/` | 当前发布包（dll、I18N 语言包、README、CHANGELOG） |
| `release/v0.18.29/` | 上一版发布包 |
| `release/v0.18.28/` | 更早的发布包 |
| `release/v0.18.27/` | 更早的发布包 |
| `src/src/` | 插件源码（C#），基于上游 v0.15 |
| `src/build/compile.rsp` | Roslyn 编译响应文件（需本机 VaM 的 Managed 程序集） |
| `src/tools/` | 构建/语法检查脚本；`tools/csc` 未随仓库提供，见 `src/tools/fetch-roslyn.sh` |

## 构建

本项目不包含 VaM 的闭源程序集（`Assembly-CSharp.dll`、UnityEngine 模块等）。完整编译需要：

1. 本机安装 VaM；
2. 按实际路径修改 `src/build/compile.rsp` 里的 `/r:` 引用与 `/out:` 输出；
3. 准备 Roslyn 编译器（`src/tools/fetch-roslyn.sh` 或自备 `csc.dll`）：

```
dotnet <path-to-csc.dll> @src/build/compile.rsp
```

## 已知限制

- 包全部放进 `AddonPackages` 时，VaM 启动扫描与场景加载会明显变慢。后续版本计划引入「工作集 / 按需挂载」，让 `AddonPackages` 只保留本次要玩的包。
- 部分功能依赖 VaM 内部方法签名，VaM 大版本更新时可能降级为「部分功能不可用」（窗口标题下会提示）。

## 贡献者

- [mx1700](https://github.com/mx1700)：PR #1，UI 缩放修复（窗口不漂移、不越界、拖动跟手）与分辨率自适应（0.18.26）。

## 许可

GPL-3.0，继承上游。二进制与对应源码在同一仓库分发。
