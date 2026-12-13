# var browser 中文版

VaM（Virt-A-Mate）的 BepInEx 插件，在游戏内浏览与安装 `.var` 包、加载场景/预设、管理 Hub 下载与缺失依赖。

本仓库是对上游 [sFisherE/var_browser](https://github.com/sFisherE/var_browser) `v0.15` 的持续维护分支，当前版本 **0.18.26**，面向中文用户。

## 安装

1. 关闭 VaM。
2. 把 `release/v0.18.26/BepInEx` 与 `release/v0.18.26/Custom` 覆盖到 VaM 根目录；已装过旧版的，只覆盖 `BepInEx/plugins/var_browser.dll` 即可。
3. 启动游戏，按 `Ctrl+Shift+V` 打开主窗口。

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
| `release/v0.18.26/` | 当前发布包（dll、I18N 语言包、README、CHANGELOG） |
| `release/v0.18.25/` | 上一版发布包 |
| `release/v0.18.24/` | 更早的发布包 |
| `src/` | 插件源码（C#），基于上游 v0.15 |
| `build/compile.rsp` | Roslyn 编译响应文件（需本机 VaM 的 Managed 程序集） |
| `tools/` | 构建/语法检查脚本；`tools/csc` 未随仓库提供，见 `tools/fetch-roslyn.sh` |

## 构建

本项目不包含 VaM 的闭源程序集（`Assembly-CSharp.dll`、UnityEngine 模块等）。完整编译需要：

1. 本机安装 VaM；
2. 按实际路径修改 `build/compile.rsp` 里的 `/r:` 引用与 `/out:` 输出；
3. 准备 Roslyn 编译器（`tools/fetch-roslyn.sh` 或自备 `csc.dll`）：

```
dotnet <path-to-csc.dll> @build/compile.rsp
```

## 已知限制

- 包全部放进 `AddonPackages` 时，VaM 启动扫描与场景加载会明显变慢。后续版本计划引入「工作集 / 按需挂载」，让 `AddonPackages` 只保留本次要玩的包。
- 部分功能依赖 VaM 内部方法签名，VaM 大版本更新时可能降级为「部分功能不可用」（窗口标题下会提示）。

## 贡献者

- [mx1700](https://github.com/mx1700)：PR #1，UI 缩放修复（窗口不漂移、不越界、拖动跟手）与分辨率自适应（0.18.26）。

## 许可

GPL-3.0，继承上游。二进制与对应源码在同一仓库分发。
