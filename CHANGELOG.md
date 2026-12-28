# 更新记录

本文件记录相对上游 [`sFisherE/var_browser`](https://github.com/sFisherE/var_browser) v0.15 的改动。
上游 v0.15 的发布只替换了 `var_browser.dll`，`VarBrowserSessionPlugin.cs` 与 v0.14 完全相同，
因此这里的版本号只用于区分「哪一版 DLL」。

对外发布版本为 **0.16**，一次性包含下面三节的全部改动；`0.15.1 / 0.15.2 / 0.15.3` 是 0.16 的
内部迭代编号，保留下来便于按批次回溯问题。

## 0.20.2（修复 AssetBundle 缓存写到盘符根目录）

- 修复：插件初始化早期 VaM 的 `CacheManager.GetCacheDir()` 返回 `null` 时，`GetCacheRoot()` 直接拼接
  字符串得到 `/var_browser_cache/ab`，在 Windows 上会落到当前盘根目录（实际游戏出现 `E:\var_browser_cache`）。
  现在校验缓存目录：`CacheManager` 未就绪或返回无效路径时回退到 `<VaM安装目录>\Cache`，
  并拒绝空路径、相对路径和盘符根目录。
- 实际游戏验证：启动日志显示 `Loading [var_browser 0.20.2]`，启动后不再在 `E:\` 重建 `var_browser_cache`；
  已错误生成在根目录的 27 个 `.ab` 缓存文件（554,830,770 字节）已移回
  `<VaM>\Cache\var_browser_cache\ab` 继续复用。
- 0.20 的全部功能、皮肤、布局、右键选项面板与依赖预览不变。
- 版本号：`BepInPlugin` 0.20.2；AssemblyFileVersion 0.20.2.0；AssemblyInformationalVersion 0.20.2。
- 发布 DLL：377,856 字节，md5 `eeef2570a1625272fb10a2c184e3c9eb`；发布包目录 `var browser\v0.20.2`。

## 0.20（发布版：暖白皮肤 + 完整布局 + 依赖预览/卡片体验修复）

发布版本定为 0.20。把 0.20.1 开发期的布局、皮肤与修复全部并入插件源码，移除外部热加载脚本与
layout.cfg 配置机制；不再依赖 `_review\hot\HotLayout.cs`，性能与运行逻辑按发布版整理。
0.20.0 的缓存体检 / 清理预演 / 操作记录 / 依赖预览 / 筛选预设 / 启动清理审计日志，以及 0.19 功能全部保留。

### 皮肤与布局（原生 C#，`UiTheme` + `FileBrowser_Theme`）
- `UiTheme`：统一圆角半径 20 的暖白主题；主窗口/卡片区/左栏/右栏/依赖预览/按钮/卡片/开关全部走
  缓存 9-slice Sprite，不在每帧生成。
- 主窗口 2700 宽（原 2450 加宽 250，居中左移 210）；顶栏加高，搜索框 520，过滤开关胶囊、
  排序/右上角 × 关闭按钮重排。
- 左栏 420 宽并在左区域居中；作者/标签/路径 分段页签（浅灰轨道 + 选中白色圆角块），
  普通按钮白底圆角、选中行浅蓝底蓝字；分组间隔 13、按钮间隔 3 用预分配 SideGapRow 原生排版，
  不再有逐帧修正或切换页签跳动。
- 三条分割线（顶栏下/底栏上/左栏与内容区之间）暖灰细线；右栏新增深色圆角面板，导航按钮白色圆角，
  当前页面对应按钮蓝底白字；依赖预览白色圆角，状态胶囊「缺/需装/已装」恢复显示并统一圆角。
- 卡片默认 370×420，间距横向 25 / 纵向 15，自适应列数并居中（默认宽度下 5 列）；
  新增右上角「卡片大小」按钮，76%/86%/100%/114% 四档循环（只本次运行生效）。
- 标题颜色改深色；「N 项」跟随标题实际宽度自动右移，修复自定义场景等长标题重叠。

### 功能与修复
- 场景卡片两次点击确认加载并显示依赖预览；其他分类卡片点击安装并选中，已安装青蓝/自动安装/收藏
  状态色保留（皮肤只换卡片外框，不覆盖状态色）。
- 依赖预览字体整体放大（标题 28、场景名 24、摘要 19、依赖条目 21、胶囊 18、提示 18）；
  首次懒创建时直接使用 340×660 与右栏下的正确位置，修复有概率变成 200 宽窄条、文字截断的问题。
- 顶栏过滤开关选中/未选颜色同步；右栏 13 个入口按当前标题高亮；快捷键 Ctrl+Shift+1/2 打开
  自定义/分类场景、Ctrl+Shift+V 显示/隐藏保持不变。
- 卡片右键直接打开右上角齿轮的 OptionsPanel（与点击齿轮一致：编辑标签/后台安装/卸载/收藏/自动安装/隐藏）；「编辑标签」在面板左侧、自动安装开关上方；「编辑标签」与「后台安装」各占 160 宽不重叠，「添加到收藏」缩小字号自适应不截断。
- 移除 `VamHookPlugin_HotReload` 的运行调用与编译引用；发布 DLL 不含热加载宿主、不读写
  `_review\hot` 下任何文件，也不写运行日志文件；启动/交互路径无新增每帧扫描。

### 构建
- 版本号：`BepInPlugin` 0.20；AssemblyFileVersion 0.20.0.0；AssemblyInformationalVersion 0.20。
- 发布 DLL：377,344 字节，md5 `40f881567bee6a506e5fef9490f9b88b`；发布包目录 `var browser\v0.20`。

## 0.20.1（布局改版：原生 Unity 灰 + 主窗口分段 / 工具分组 / FileBrowser 顶栏·底栏·卡片角标）

只改界面布局与显隐，不改包 / 缓存 / 标签 / 预设数据与任何业务逻辑。样式保持 0.20.0 的 Unity 原生灰
（不引入圆角白卡、透明度、描边或蓝色标题；0.20.1 早期试做的 SwiftUI 皮肤已全部撤掉）。
0.20.0 的缓存体检 / 清理预演 / 操作记录 / 依赖预览 / 筛选预设 / 启动清理审计日志全部保留。

### 主窗口（`VamHookPlugin_MainWindow.cs`，IMGUI，Unity 默认皮肤）
- 标题行 `var browser` + 右侧 `− 1.0x +` 缩放；状态 `● 19/19` 单独一行放在标题下面（不再与缩放按钮挤一行）。
- 两页签「浏览 | 工具」（当前页签用 `GUI.backgroundColor` 浅蓝标出；切换时 `RequestToolWindowAutoFit()` 按内容重排窗口）：
  - 浏览：自定义（场景 / 已存人物 / 人物预设）→ 分类（场景 / 服装 / 头发 / 姿势）→ 预设（人物 / 服装 / 头发 / 其他）→
    杂项（资源包 / 全部）；分组标题 + 两列默认按钮；底部一行快捷键提示。
  - 工具：常规（刷新 / 清理内存 / 缩小纹理尺寸开关）→ 检查与记录（缓存体检 / 操作记录）→
    危险操作（清理无效包 / 清理旧版本 / 全部卸载，红字 +「只移动到 InvalidPackages，不删除文件」说明）→ 工具面板 → Hub 浏览。
- 迷你模式（同旧版两个场景按钮）、缩放、拖动、位置记忆不变；拖动区仍为顶部标题栏。

### 工具面板（`VamHookPlugin_Tools.cs` 绘制段，默认皮肤）
- 缓存体检 / 操作记录 / 确认框改回默认的 box / button / Toggle / ScrollView 绘制；`m_ToolMessage` 换行 Label；
  原有的体检 / 预演 / 确认 / 审计逻辑、字段与回调未动。

### 依赖预览面板（`FileBrowser_DependencyPreview.cs`，风格回到 0.20.0）
- 位置 / 尺寸 / 行为不变：200×660，右侧「全部」正下方（anchor(1,1)、pivot(0,1)、pos(0,-860)）；首点出现、常驻 5 秒、hover 保持、
  点行去 Hub 只搜包名（`DependencySearchKeyword` 去作者名）。
- 外观：平铺浅灰 `#EFEFF0`、标题「依赖预览」、摘要「依赖 N · 缺 K · 需装 J」、提示行「红=缺失 橙=需装 点条目→Hub搜」；
  行仍是纯文字（缺失红色无前缀 / 需装橙色 `↓ 包名` / 已装黑色 `√ 包名`），hover 灰底；早期版本的胶囊 / 圆点图标已隐藏。

### FileBrowser 布局（P2/P3，`FileBrowser_Layout.cs` 新增 + `FileButton.cs`，保持原生灰、不换贴图）
- 左侧栏：「作者 / 标签 / 路径」三个页签改横排（作者｜标签 一行、路径 半宽一行）。
- 顶栏排序：隐藏原生 `Sort By` 标签、按钮铺满整个 `UIPopup` → 一个整宽的原生下拉；
  下拉显示值中文化：从新到旧 / 从旧到新 / 名称 A→Z / 名称 Z→A / 按包：从新到旧 / 按包：从旧到新
  （只改 `setDisplayPopupValue` 的显示文字，底层 `popupValues` 枚举名与 `SetSortBy` 解析不变）。
- 顶栏过滤：仅自动安装 / 仅已安装 / 仅收藏 三个开关保持一行（原样，未动）。
- 底栏：新增「…」按钮（克隆原生取消按钮，原生灰底）；「限制」滑块整块（`Limit` 标签改为「限制」）默认收起，
  点「…」在 ShowingGroup 左侧展开 / 收起（固定在 300×50，关闭浏览器自动收起）。
  分页区去掉「跳到第一页」，只保留 计数 + 上一页 / 下一页；ShowingGroup 左移 70px 给「…」让位。
- 卡片角标：后台安装 / 卸载 / 收藏 / 自动安装 / 隐藏默认隐藏，鼠标悬停在卡片上时才显示（离开即隐藏）。
  `FileButton.Set()` / `RefreshInstallStatus()` / `RefreshUninstallButton()` 里原来的 `SetActive` 改为维护「允许显示」标记，
  真正显隐为「允许 && 鼠标在卡片上」；`OnEnable` 按鼠标坐标自检，避免列表刷新 / 池化复用（先 SetActive(false) 再 SetActive(true)）
  导致 EventSystem 不补发 OnPointerEnter 时角标不出现。

### mockup 骨架布局（2026-12-27，热重载 + 实机截图调数值后并入源码）
- 顶栏重排：搜索框挪到左上（anchor/pivot 左上，pos(15,-10)，宽 350→560），`SearchCancelButton` 跟到 (570,-17)；
  过滤开关中心 x=720/990/1260（各 260×50，锚左上）；`StatusText`（注意这个 fork 里 `statusField` 字段没被 InitUI 赋值，按节点 `MainPanel/StatusText` 找）改为 offsetMin(1400,-60)/offsetMax(-430,-10)；
  `SortByPopup` 锚右上 (-254,-5)；右上角新增 `TopCloseButton`（克隆原生取消按钮 64×50 pos(-10,-8)，文字「×」，点击 `cancelButton.onClick.Invoke()`）。
- 内容区：原生 `Title` 挪到 (610,-74)；新增右上灰字 `HeaderSortInfo`（`排序：<中文排序名> · <showingCountText>`）和标题右的灰字 `HeaderCountBadge`（`N 项`），在 `SyncDisplayed` / `SetSortBy` 时更新；
  `FilePanel` offsetMin=(595,80)、offsetMax=(-15,-130)；整个 FileBrowserWorld 根 RectTransform 左移 **110 单位**（实测居中，左右留白约 225/240 px）。
- 卡片：尺寸 / 间距仍原生 370×420、5（不拉伸）；`UpdateAdaptiveColumnCount()` 在 SyncDisplayed 开头按 `fileContent.rect.width` 算 `columnCount`（实测 1740 → 4 列），并把余量 `m_GridOffsetX=(width-used)/2` 加到每张卡的 x 上（网格居中）。`SyncDisplayed` 里 `anchoredPosition.x = m_GridOffsetX + num4*vector.x`。
- 左侧栏：`CreateUIContainer(15,-70,560,1540)`（原 -420,-10,420,1560）；行宽 preferredWidth 450→550（3 处）；
  `SideRow` 加 `Third`，三个页签合成三列一行；预设分组改成 footer 放到作者列表后（`预设 · N`），`maxContent` 扣掉 footer，`display.AddRange(footer)`；
  `BuildAuthorRows` 的「全部」不再塞 pinned 而是当内容第一行；`AddActiveFilterRows` 有筛选时先加 `当前筛选` 标题。
- 卡片齿轮：`FileButton.InitUI` 里 `transform.Find("OptionsButton")` 取到齿轮，挪到卡片右上角（anchor(1,1)/pivot .5/pos(-35,-35)），`m_AllowOptions=true` 纳入 `RefreshBadgeVisibility` → 仅 `m_PointerInside` 时显示（默认隐藏）。OptionsPanel 内选项继续 hover 门控。
- 开发用热重载宿主（`src/VamHookPlugin_HotReload.cs`，`Update` 里调用）：监听 `_review\hot\HotLayout.cs`，保存后编译并 `Assembly.Load(byte[])` 调 `HotReload.Hot.Apply(FileBrowser)`；来源 DLL 名必须每次唯一（HotLayout_<ticks>.dll）否则 Mono 返回旧程序集。`_review\hot\hot.rsp` 是它的编译参数。热重载只是开发工具（没有热脚本时不生效）。
- 调试小坑：`ShowFileBrowser` 在启动瞬间调用会因 m_HubBrowse 未创建而 NullReference，需等 3 秒再调用。

### 清理 / 版本
- 删除 0.20.1 试用过但已无调用的 SwiftUI 皮肤残留：`VamHookPlugin_UiTheme.cs`、`FileBrowser_Theme.cs`（已从 compile.rsp 移除），
  以及 `FileButton` 里的 `SwiftOutline` 字段 / 方法（顺带消掉对应的 CS0649 警告）。`UiSprites.cs` 仍被依赖面板使用，保留。
- 版本号 0.20.1（`BepInPlugin`、AssemblyFileVersion 0.20.1.0、AssemblyInformationalVersion 0.20.1）。
- 最终 DLL：364,032 字节，md5 `115ee958e51dea874d9a1f3114d19554`。

## 0.20.0（缓存体检 + 清理预演 + 操作记录 / 右下角依赖预览 / 筛选预设）

借鉴 VarFlat 的几处设计（预演/体检/审计、依赖索引、预设），不引入它的去重存储或 WinFsp 驱动；
全部在现有 C# 插件内实现，不改包格式、不改 VaM 文件。

- **缓存体检**（主窗口「缓存体检」按钮 → `PackageCacheCleaner.BuildAudit`）：
  - 统计 `Cache/Textures`（缩略图 .vamcache）、`var_browser_cache/ab`（AssetBundle）、`Cache/AllPackagesJSON/v2`（包索引）、`Cache/PackageJSON`（VaM 包缓存）的文件数与大小；
  - 孤儿判定：缩略图按「文件名去点 | 大小 | ToFileTime」与所有已注册包的缓存条目匹配，匹配不到算孤儿（可能含 VaM 原生缓存，**默认不勾**）；AB 按 `v2_<FNV1a64(uid:/条目|大小|ToFileTimeUtc)>_<大小>.ab`（含 `.latest`）匹配，对不上的可安全清理（默认勾）；包索引按 uid 是否还在注册表判断（默认勾）；
  - 勾选 →「清理所选（预演）」→ 显示将删除文件数 / 字节 →「确认执行」才删（`DeleteAuditItem`；缩略图连带删 `<file>meta`/`<file>.meta`）；可「重新体检」。只读分析，不打开 zip。
- **清理前预演 + 确认**（`VamHookPlugin_Tools.cs`）：主窗口「清理无效包 / 清理旧版本 / 全部卸载」改为先算影响面再确认：
  - 清理无效包（`FileManager.GetCleanInvalidPreview`）：扫 AllPackages+AddonPackages 的命名不合规（不是 `<creator>.<name>.<version>.var`）与重复 uid 多余份（保留优先级最高的一份，同扫描规则）；提示损坏包扫描时另算；
  - 清理旧版本（`FileManager.GetOldVersionCleanupPreview`）：同 `Refresh(removeOldVersion=true)` 判断（旧版本且未被引用），并给出「被引用而保留」的数量；
  - 全部卸载（`FileManager.GetUninstallAllPreview`）：AddonPackages 下除 AutoInstall 外、目标不存在的包；
  - 三个操作仍然只是移动到 InvalidPackages / InvalidPackages/OldVersion / AllPackages，不删除；确认后调用原来的 `RemoveInvalidVars` / `RemoveOldVersion` / `UninstallAll`。
- **操作记录 / 审计日志**（`src/hook/AuditLog.cs`）：`Custom/PluginData/sfishere/var_browser_audit.log`（TSV：时间、动作、数量、字节、说明；>256KB 自动裁掉一半旧记录）；主窗口「操作记录」看最近 20 条；记录：安装/卸载（FileButton）、清理无效包、清理旧版本、全部卸载、缓存清理。
  - **启动时自动清理（22:57 加）**：`VamHookPlugin.Start()` 调 `AuditLog.PruneOnStartup()` —— 每次 VaM 启动时把审计日志**只保留最近 7 天、且最多 200 条**（`StartupKeepDays=7`、`StartupKeepLines=200`）；有删旧时补记一条「清理日志」记录（数量=删了几条）并写一行普通日志；文件不存在/没旧记录则什么都不做；失败只警告不影响启动。只清 `var_browser_audit.log`，不动 VaM / BepInEx 日志。
- **依赖预览面板（右侧栏按钮列的下方）**（`FileBrowser_DependencyPreview.cs`）：
  - **出现/消失**：第一次点击场景时显示；**不再跟「确认加载?」同步消失**（确认态仍是自己的 3 秒超时）——改为**点击后常驻 5 秒**（`DepPanelAutoHide`：`CancelInvoke/Invoke("DepPanelAutoHide", 5f)`）；鼠标在面板上（`DependencyPanelHover`：面板根与每一行都挂 Enter/Exit）时刷新这 5 秒、面板不消失；鼠标移开后 5 秒消失。点击依赖行 / 关闭文件浏览器立即收起；换一个场景再点会切换内容并重置 5 秒。
  - **位置**：右侧栏按钮列是挂在窗口右边界之外的 200 宽列（`CreateRightUIElement`：anchor(1,1)、pivot(0,1)、anchoredPosition(0,yOffset)）。面板用同样的 anchor(1,1)/pivot(0,1)、`anchoredPosition=(0,-860)`、200×660 → 正好在「全部」按钮（y=-800..-850）正下方那一列，不再往左压场景网格（之前用 pivot(1,1) 挂在窗口右边界内侧，所以「只是变窄、没往右移」——已改）。
  - **内容**：小标题 `依赖预览`（15 号灰字）→ 场景名单独一行（17 号粗体，截到 9 字）→ 摘要 `依赖 N · 缺 K · 需装 J`（14 号）→ 提示 `红=缺失 橙=需装 点条目→Hub搜`（12 号灰，bestFit 9..12）→ 下面是一个 `ScrollRect`（Viewport 用 `RectMask2D` 裁剪，Content 用 `VerticalLayoutGroup` + `ContentSizeFitter`，鼠标滚轮/拖动可滚动）**纵向列出全部依赖**（不再截断「等 N 个」）：缺失在前（**红色，仅包名——22:51 起去掉 `× ` 前缀**，长包名不再把 × 挤到单独一行）、需安装其次（橙色 `↓ 包名`）、已安装最后（黑色 `√ 包名`）；行用 `UIDynamicButton` 预制体（复用池 `_depRowButtons`，宽 184、高 40、字号 16 自动缩小到 9、左对齐、可换行）。只有 1 个可选依赖时也可滚动；读不到/无依赖时显示空提示。
  - **点击行**：`OnDependencyRowClicked(keyword)` → `EndSceneLoadConfirm` + `Hide()` 关文件浏览器 → `VamHookPlugin.singleton.OpenHubBrowse()` → `hub.CreatorFilterOnly = "All"`（内部 ResetFilters，payType/category/creator/tags/hosted 归 All）→ `hub.SearchFilter = keyword` → `hub.RefreshResources()`。keyword = **只搜包名**：`Creator.Name.Version` 先去掉版本号/latest/minNNN、再去掉作者名（第一个 `.` 前）→ `Name`（`DependencySearchKeyword`，22:51 改）。
  - 数据：读场景文本（inGame `File.ReadAllText`，否则 `FileManager.OpenStream`）→ `VarNameParser.Parse` 直接引用 → `GetPackage` 解析（具体版本失败回退 `.latest`）→ 并入每包 `RecursivePackageDependencies` → 得到 缺失列表 + 已解析闭包；按 fullPath 缓存 `_depCache`（`RebuildSidebarData` / `PrepareSidebarForShow` / `Hide` 时清空）。
  - 原来的悬停触发（`OnFilePointerEnter/Exit`）已移除；包条目的依赖/反向引用预览不再显示（只保留场景首次点击的依赖面板）。
- **筛选预设**（`FileBrowser_Presets.cs` + 侧栏「预设」分组）：`FilterPresetStore` 存 `Custom/PluginData/sfishere/FilterPresets.tsv`（TSV，列表字段用 0x1F 分隔，写临时文件 + `.bak`）；预设 = `作者 + 路径(null/具体) + 用户标签 + 未打标签 + 匹配方式(any) + 原生/未知标签 + 搜索词`。
  - 侧栏「预设」标题 + 最多 3 个预设按钮（点击 `ApplyPreset`，当前命中带 `> `）+ `保存当前筛选…` / `预设管理（保存 / 删除）…`（`OpenPresetBar`）；
  - 底部编辑条复用 `_tagEditorBar` 容器（`RefreshTagEditorBar` 里 `_presetBarOpen` 时走 `BuildPresetBar`）：列出预设 `name ×` 点击删除（可翻页）、输入名称「保存」（同名覆盖）或回车提交；`CreateTagEditorInput` 参数化（placeholder/初值/onChanged/onSubmit）；
  - `ApplyPreset` 后调用 `RebuildSidebarData()`（按当前类别校验 `_pathFilter` 并刷新计数）→ `ResetDisplayedPage()` → `RefreshSidePanel()`。
- 版本号 0.20.0（`BepInPlugin`、AssemblyFileVersion/AssemblyInformationalVersion）。
- 修复：点「缓存体检」后主窗口变长，关闭体检/操作记录/确认框后窗口不会自动缩回原尺寸。
  原因：`GUILayout.Window` 只会随内容自动变大，不会自动变小。新增 `m_WindowResizePending`（`RequestToolWindowAutoFit()`），
  在展开/收起体检或操作记录、预演确认/取消、重新体检、关闭面板等状态变化时置位；`OnGUI` 在调用 `GUILayout.Window` 前
  把 `m_Rect.width/height` 重置为最小值（140×40），让这一帧按当前内容重新量一次，窗口即缩回正常大小。
  关闭「缓存体检」「操作记录」时同时清掉 `m_ToolMessage`，避免残留的一行提示继续把窗口撑宽。

## 0.19.0（左侧统一侧栏：Author / Tags / Path + 用户标签 + 通用搜索）

- 左侧原来的 Creator 下拉、服装/头发标签面板合并为一个统一的侧栏：顶部 `Author` / `Tags` / `Path` 三个页签（本地 Custom Scene 模式只显示 `Tags`）。
  - **Author**：当前类别的作者列表（带数量），点一下过滤；替代原来的 Creator 下拉。
  - **Path**：按 AllPackages / AddonPackages 合并后的包目录逐级展开：第一级实时读取 `AllPackages` 的实际文件夹名
    （改名后名字立刻跟着变，计数等下一次包刷新更新），点击某个目录才显示下一级子目录；`全部` 清除过滤，`← 上级` 返回上一级；
    每行显示当前类别属于该目录（含子目录）的条目数；计数为 0 的目录（空目录或当前类别下没有包的目录）不生成条目。数据来自包索引 + 目录名读取，无额外 zip IO。
  - **Tags**：服装/头发类别下保留原有原生标签（Region/Type/Other、Only Allow Single Filter、未知标签选项），
    外加新的**用户标签**：`Untagged`、`Match: All/Any`、按数量排序的标签列表；点击即可筛选。
  - 列表用固定按钮池 + 上下分页（每页约 23 项），不使用 popup 嵌进滚动区，没有裁剪/层级风险。
- **用户标签**：按「包组 Creator.Name」存（不带版本，升版本/重复份共享），存到 `Custom/PluginData/sfishere/UserTags.tsv`；
  修改时写临时文件后替换并留 `.bak`，读失败回退空表不影响启动。
  **右键点击包条目**直接打开底部内嵌标签编辑条：可点已有标签添加、点已应用的标签移除、输入新标签。
- **通用搜索**（顶部搜索框）：多词 AND、`-词` 排除、`"带空格 短语"`；匹配名称、完整路径、包名/作者/uid、包相对目录、原生标签和用户标签。
  查询词在输入时解析一次，每个条目的小写搜索串在首次需要时构建并缓存；`SearchChanged` 后再走原有 `ResetDisplayedPage`。
- 原有服装/头发标签的 `JSONStorableBool` 状态与回调逻辑原样保留，仅换成侧栏里的按钮行；搜索、Path、用户标签与它们、Creator、Only Installed、收藏都是 AND 关系。
- 修复：Path 目录过滤在当前类别下计数为 0（或目录已不存在）时自动退回上一级，直到落到有包的目录或「全部」；切换类别后不会再停在空目录过滤里。
- 修复：作者过滤改为只剥掉选项末尾的 `(数量)` 后缀，作者名本身含 `(` 时不再被截断过滤错。
- 修复「全部」类别（`format=var`）下侧栏不可用：该类别的列表项是 `SystemFileEntry`（`.var` 文件本身，包挂在 `package` 字段），
  原来路径/用户标签统计只认 `VarFileEntry`，导致「全部」的路径页签没有目录、用户标签过滤和右键标签编辑失效。
  现在两种条目都从所属 `VarPackage` 取路径和包组（`GetPackageFromInfo`）：路径按包计数、用户标签过滤/搜索/右键编辑在「全部」均可正常使用；
  搜索串在「全部」下也包含包级原生标签，标签编辑后立即重算「我的标签」计数。
- 路径页签明确计数口径：顶部显示 `当前类别：场景 / 服装 / 头发 / 姿势 / …`；
  目录行与 `全部` 行显示 `N 项 · M 包`（当前类别条目数 · 全部包数，包含 AllPackages 与 AddonPackages，按 uid 去重；两者相同时只显示一个数字）。
  例如「场景」类别下 `姿势 (19 项 · 101 包)`：19 个场景条目来自该目录 101 个包中的 16 个 AllPackages 包 + 3 个 AddonPackages 包。
- 标签编辑界面改为**固定在底部「取消」那一栏的内嵌编辑条**（原生 UI，不再用 IMGUI 浮动窗口，也不需要先点「添加标签」按钮）：
  右键包条目后直接出现。编辑条紧挨「取消」按钮右侧（`TagEditorBar`，锚在窗口左下角，约 1500×130），两行：
  第一行 `标签：Creator.Name` + `已打标签:` 标签按钮（点一下移除，`×`）+ `关闭`；
  第二行 `已有标签:` 标签按钮（点一下加上，`+`）+ 新标签输入框 + `添加`。标签多时各自分页（`◀` `▶`）。
  按钮克隆原生「取消」按钮、输入框克隆原生重命名输入框（`RenameCanvas/RenameField`），字体统一用中文字体；
  编辑条打开时右键另一个包直接切换目标；关闭浏览器（取消）时编辑条与目标一并清掉。右键目标同样兼容「全部」类别的 `SystemFileEntry`。
- 版本号 0.19.0。侧栏页签/按钮、标签编辑条、右侧分类导航、场景标题、Only Installed 等标签、搜索占位提示、分页计数已中文化。
- 场景条目改为**「确认加载?」两次点击**（防误触，像「确认卸载」一样）：`分类场景`（包内 `Saves/scene` 场景）与 `自定义场景`（本地 `Saves/scene` 场景）里，
  第一次点击**只把条目文字临时换成 `确认加载?`**、标题栏显示 `再次点击确认加载：<场景名>`（字号自适应），**不安装依赖也不加载**；
  3 秒内再点同一个条目才恢复文字/标题并继续原来的安装依赖 + 加载流程。超时 3 秒、点另一个条目、列表刷新/复用按钮、关闭浏览器都会取消确认并恢复文字。
  判断条件 `IsSceneClickToLoadContext()`（`fileFormat == "json" && defaultPath == "Saves/scene"`）；`FileButton.OnClick` 在原有 EnsureInstalled/EnsureInstalledByText/OnInstalled 与 `OnFileClick` 之前调用 `browser.BeginOrConfirmSceneLoad(this)`。
  其它类别保持原行为（`自定义已保存人物` 仍为单击加载）。
- 修复底部标签编辑条的两个显示问题：
  - 文字颜色：原生窗口（MainPanel）是浅灰底（0.897），编辑条里的标题/标签/提示原先是白色/浅灰看不清；统一改为黑色（`TagEditorTextColor` 0.06，提示深灰 0.32；克隆按钮的文字也显式设黑，输入框文字深色、占位符灰）。
  - 「输入新标签…」竖排：克隆的原生 `RenameField` 子文本 Placeholder/Text 靠 `sizeDelta=-185` 在原生宽输入框里撑开，缩到 212 宽后只剩 27px 宽，中文一个字一行。现在把两个子 Text 的 RectTransform 改成 anchor (0,0)-(1,1)、offsetMin=(10,0)、offsetMax=(-10,0)，并设 `horizontalOverflow=Overflow` / `verticalOverflow=Overflow`。
- 左侧栏改为「常驻区 + 二级列表」：
  - 页签（作者 / 标签 / 路径）与当前页签的固定入口——作者的 `全部 (N)`、路径的 `当前类别：xxx` / `全部 (N 项 · M 包)` / `← 上级 [xxx]`——不再随二级列表分页消失；中间加一个空行（`HeaderRow("")`）留出间隙。
  - 新增常驻的「当前筛选」条件行（`AddActiveFilterRows`）：切换页签、翻页都能看到当前生效条件，点一下 `×` 清除该项。包括 `作者：xxx ×`、`路径：xxx ×`、每个已选用户标签一行 `标签：<tag> ×`、`标签：未打标签 ×`，以及服装/头发原生标签（含未知标签）的汇总 `原生标签：a, b ×`；标签页签没有任何条件时显示 `当前筛选：全部`。
  - 二级列表（作者列表 / 标签列表 / 目录列表）在常驻区下方单独分页，页大小按常驻区占用行数自动调整。
- 左侧栏布局重做（仿原生右侧菜单的「分组标题 + 按钮」样式，右侧菜单不动）：
  - 分组标题改为**纯文字**（加粗黑字、左对齐，30 号，适配长文案 14..30），不再用灰色禁用按钮当标题；按钮统一行高 48（原预制体 80 太高，28 行放不下、下半部分会超出窗口），分组按钮宽 200（窄按钮，像原生右侧的「场景/服装/…」），其余列表行保持全宽。
  - 常驻区顺序：`筛选` 标题 → 窄按钮 `作者` / `标签` / `路径`（选中带 `> ` 前缀，点击切换左侧二级列表）→ `标签` 标题 → 我的用户标签窄按钮（按当前类别出现次数排序，最多 8 个，选中带 `[x] `，点一下开/关该用户标签过滤；超过 8 个给一行提示；没有标签时提示右键添加）→ 当前页签固定入口（作者 `全部 (N)`、路径 `当前类别 / 全部 / ← 上级`）→ 当前筛选条件行（`作者：.. ×` 等）→ 22px 空白间隙行（`SpacerRow`，纯文字空行，不是空白按钮）→ 二级列表。
  - `SideRow` 加 `Narrow` / `IsSpacer`；`RefreshSidePanel` 渲染：`Click == null` 的行渲染为 `Text`（`_sideHeaders` 池，高 40；spacer 高 22），可点击行渲染为 `_sideButtons` 池里的 `UIDynamicButton`，逐行设 `LayoutElement`（高 48；窄 200 / 全宽 450；flexibleWidth 0/1），再按显示顺序 `SetAsLastSibling` 排布。显示总行数（含标题、spacer、分页按钮）仍 ≤ 28，总高约 1400 < 1560，行不再超出窗口。
  - `inGame`（自定义场景）不显示 `筛选 / 标签` 组，直接显示标签二级列表。
- 路径页签：在二级列表（目录列表）正上方加一个和「筛选」同样式的分组标题 `目录`（纯文字粗黑字；在间隙行之后、目录列表之前，不随目录翻页消失）。
- 左侧三个筛选页签统一成同一套结构和逻辑（`作者` / `标签` / `路径`）：
  - 常驻区：`筛选` 标题 + 三个窄按钮 → 当前维度的 `全部` 行（作者页签 `全部 (N)`；标签页签 `全部 (N)`，清掉用户标签 / 未打标签 / 原生标签 / 未知标签过滤；路径页签 `当前类别：xxx` + `全部 (N 项 · M 包)` + `← 上级 [xxx]`）→ 当前生效的条件行 `作者：.. ×`、`路径：.. ×`、`标签：<tag> ×`、`标签：未打标签 ×`、`原生标签：.. ×`。三个 `全部` 行都表示「该维度未筛选」，选中时带 `> ` 前缀。
  - 间隙行 → 二级区标题（`作者` / `标签` / `目录`，都在间隙下面、二级列表正上方）→ 二级列表（作者列表 / 标签选项 / 目录列表，分页）。
  - 去掉上一版的顶部「标签」用户标签窄按钮分组和 `当前筛选：全部` 行；点 `标签` 页签时统一显示 `全部 (N)` 常驻行 + `标签` 标题 + 标签选项（`我的标签` 里的 `色 (1)` 等）。选中标签后通过常驻的 `标签：色 ×` 行显示条件，其它页签也看得到。
- 修复：点 `服装` / `头发` 分类时会默认选中一个原生标签。根因是「其它标签（来自包）」的未知标签选择器（`unknownClothingTagFilterChooser` / `unknownHairTagFilterChooser`）初始值取的是 `choices[0]`（按计数的第一个未知标签，如测试环境里的 `makeups` / `curl`），每次 `Show` 里的 `RefreshChooser` 在当前值为空时又把它重置成 `choices[0]`；于是第一个未知标签显示 `[x]`、常驻区出现 `原生标签：… ×`、`全部` 也变成未选中。现在选择器第一项固定为 `"" = (任意)`，默认不选任何未知标签；`RefreshChooser` 只在当前值有效时保留，否则回到 `(任意)`。选中 `unknown` 开关且为 `(任意)` 时仍按「任意未知标签」匹配。
- 左侧栏按钮长度统一：`作者` / `标签` / `路径` 页签不再单独用 200 宽窄按钮（`AddTabRow` 改用 `ButtonRow`），和 `全部` 行、条件行、列表行、`上一页/下一页` 一样撑满侧栏宽度（约 416）。
- 设置默认值调整：`[UI] ScaleWithResolution`（0.18.26 加入的“UI 随屏幕分辨率等比放大”）默认值由 `true` 改为 `false` —— 即默认保持原来的固定像素大小，不再在 2K/4K 等分辨率下自动变大（缩放逻辑未动；需要放大可手动设为 `true`）。`[UI] Scale` 仍是相对倍率（默认 1，与分辨率无关）。
- 左侧 `标签` 页签的标签选项改为**两列排布**：`部位 / 类型 / 其它 / 其它标签（来自包）` 的原生标签按钮（含 `(任意)`）和 `我的标签` 里的用户标签按钮两两并排一行（`SideRow.Half` + `BuildPairRows` + 横向行容器 `SidePairRow`，每个按钮约半宽 206，字体 24 号自动缩小），落单的按钮只占左半格；`仅允许单选`、`未打标签`、`匹配：全部` 等开关仍占整行；`作者 / 路径` 列表不变。行数约减半，分页按“并排后的行数”计算。
- 常驻的已选原生标签改为**逐个一行、单个删除**：`AddActiveFilterRows` 里原来把已选中的原生/未知标签合并成一行 `原生标签：a, b ×`（点一下全部清掉），现在每个选中的原生/未知标签各占一行 `原生标签：xxx ×`，点哪行只清哪一个（新增 `ClearNativeTagFilter(tag)` / `ClearSelectedBoolFilterByName`）；用户标签、未打标签、作者、路径的常驻行原本就是单个删除，不变。
- 0.19 功能复查后的修复 / 优化（性能、便捷优先）：
  - 修复：`其它标签（来自包）` 里点具体未知标签（如 `makeups`）但没勾 `unknown` 开关时，按钮显示选中、常驻行也出现，但列表并不过滤（原 `SyncDisplayed` 只在 bool `unknown` 选中时才走未知标签判断）。现在 `includeUnknownClothing/Hair` 把「选择器选了具体值」也算作未知标签过滤条件，`clothingFilterActive/hairFilterActive` 允许仅选择器有值时进入过滤块；`unknown` 开关 + `(任意)` 仍按任意未知标签匹配。
  - 搜索惰性索引：删掉 `EnsureSearchIndex()`（原来 `SearchChanged` 每次按键、`RebuildSidebarData` 搜索激活时都会给全部条目预建搜索串，最大类别 1.2 万条）。`MatchesSearch` 本来就按需 `BuildSearchBlob` 并缓存 `info.searchBlob`；现在只有通过路径/用户标签/原生标签/收藏/Only Installed 等前置过滤的条目才会建串。
  - `SyncDisplayed` 热循环提效：`CreatorNameFromFilter(_creatorFilter)`、`_creatorFilter != "All"`、`unknown` 选择器值、`no tag`/`unknown` 集合判断都提到循环外，逐条只做布尔判断；过滤仍全部在 `num++` 之前 `continue`。
  - `RebuildSidebarData` 缓存：`_pathPackageCounts` / `_knownPackageFoldersBase` 按 `FileManager.lastPackageRefreshTime` + 包数缓存（包索引没变时切类别/改筛选不再重扫 2836 个包、不再重新解析包路径）；目录键、包组键、用户标签按包缓存（服装类别 1.2 万条来自几百个包，避免逐条重复 `GetFolderKeyFromPackagePath` / `Creator+"."+Name` / 标签字典查询）。
  - 清理统一宽度后不再使用的 `NarrowButtonRow` / `SideRow.Narrow`。
  - 便捷：标签编辑条输入框按 **回车** 直接添加标签（`InputField.onEndEdit` 里判断 `Return` / `KeypadEnter`；鼠标点到别处失焦不触发）。
  - 健壮性：`UserTagStore.Save` 优先 `File.Replace(tmp, path, path + ".bak")` 原子替换（系统同时留下 `.bak`，少一次整文件复制、避免删除与重命名之间的空窗），不支持时回退旧的「复制→删除→移动」。

## 0.18.30（图片加载诊断 / 超时修复 / 原生 Hub 缩略图）

- Hub 缩略图等图片加载失败现在会写 Verbose 日志（`image load failed: URL - 错误`），
  方便确认是超时、SSL 还是 HTTP 错误。
- 修正队首图片重试时新建的 `UnityWebRequest` 没有设置超时的问题（原来用默认“不超时”，
  连接挂住会阻塞整个缩略图队列）。
- 纹理缓存 meta 改回 VaM 原生命名 `.vamcachemeta`（原生 `ImageLoaderThreaded` 读的是「数据文件 + meta」）。
  之前 var_browser 改用 `.vamcache.meta` 并删除旧 `.vamcachemeta`，导致游戏自带 Hub 等原生加载器
  看到 `.vamcache` 数据文件却找不到对应的 meta，报 `Missing cache meta file`、列表缩略图空白。
- 启动时把旧的 `.vamcache.meta` 迁移成 `.vamcachemeta`（只做一次，不删除任何文件）；读取时两种名字都兼容。
- 按包（场景）清理缓存：删除/移出扫描根的包、清理无效包、清理旧版本时，在后台清除**该包条目自己**对应的
  贴图缓存（`Cache\Textures`）、AssetBundle 缓存（`Cache\var_browser_cache\ab`）和包缓存 json
  （`Cache\AllPackagesJSON\v2\<uid>.json`）。不打开 zip（用包缓存里的条目名称/大小/时间），不碰依赖包、
  Hub URL 图、配置和 VaM 自身缓存；普通卸载（AddonPackages ↔ AllPackages 移动）不清。无删除时零开销。
- 修复：缓存清理只在移除后该 uid 不再注册时才执行（卸载/移动即使路径变化也不清）；
  纹理 meta 迁移改到后台线程执行，并在 CacheManager 就绪后重试（之前进入 Init 时目录还取不到）。
- 说明：Hub 的创作者头像 URL 带 `?0` 时 CDN 返回 403（浏览器同样打不开），属于 Hub/CDN 侧问题。

## 0.18.29（Hub 详情页“货不对板”修复）

- 修复 Hub 列表项对象池复用后按钮监听残留：刷新/翻页后同一个 OpenDetail 按钮上仍挂着旧资源的回调，
  点一次会发出两次详情请求（旧资源 + 新资源），两个响应谁后到谁把自己的 URL 写进 WebBrowser，
  表现为点进去的网页链接不对。
- 复用列表项前解绑 openDetail / payTypeAndCategorySelect / creatorSelect 三个 action 的按钮监听，
  放回对象池时再清空三个按钮的回调。
- Hub 详情相关路径补 Verbose 日志（OpenDetail / navigate web / detail received），便于以后排查。

## 0.18.28（稳定性与性能：异常处理 / 线程安全 / 按需条目）

本版没有新功能，全部是稳定性与性能修复：

- **文件操作异常处理**：`File.Move` 在安装、卸载、全部卸载、`SystemFileEntry`、移入 `InvalidPackages` 时都包 try/catch，失败写日志后继续，不再中断整批操作。
- **索引一致性**：包安装/卸载移动后同步更新 `packagesByPath`（`ReindexPackagePath`），消除同路径重复注册的警告。
- **包指纹**：改为所有 `.var` 的「相对路径 + 大小 + mtime(UTC)」FNV 哈希；子目录里替换包不再因顶层目录 mtime 不变而被跳过扫描。
- **重复 uid 选择**：按 AutoInstall > AddonPackages > 外观 > 插件 > 姿势 > 资产 > mtime 保留一份，旧文件不存在或新路径优先级更高时才替换。
- **线程安全**：后台线程（纹理/AssetBundle 加载）与扫描共用 `FileManager.IndexLock`；`VarFileEntryStream` 每次打开独立 `ZipFile`，不再与主线程共用同一个 zip。
- **按需条目构造**：`FindEntryFromCache` 只为访问到的 `internalPath` 建 `VarFileEntry`，打开列表/查询不再展开整包；`FindVarFilesRegex` 结果按目录+通配符缓存，Refresh/安装/卸载后失效。
- **全部卸载后台化**：遍历与文件移动放到后台线程，刷新回到主线程，避免 UI 整段卡住。
- **其他**：`ReadAllBytesCoroutine` 补线程异常捕获/`IsBackground`/动态容量；`OnDestroy` 保存加异常保护；`OnClick`/`OnInstalled` 日志降为 Verbose。

## 0.18.27（安装包数量显示修复）

- 已安装包数量改为直接按文件系统统计（`AddonPackages` 下的 `.var` 数量）：
  原来遍历 `packagesByUid`，而扫描是异步协程，字典在扫描中会变，
  点「全部卸载」后数量会来回跳。
- 「全部卸载」行为不变：只移走非 AutoInstall 的包，AutoInstall 的包和标记都保留。
  日志记录 `uninstall all: removed X, kept auto-install Y`。

## 0.18.26（UI 缩放修复 + 分辨率自适应）

合并 PR #1（贡献者 [mx1700](https://github.com/mx1700)）：修复缩放时窗口漂移/越界，并让界面尺寸跟随分辨率。

- 卸载入口从场景列表扩展到所有包列表：包列表（var 列表）里的已安装包也能直接卸载，
  同样有二次确认和「正在使用」保护。

### 缩放与拖动
- 缩放支点从「屏幕左上角」改成「窗口左上角」（矩阵平移量取 `pos*(1-scale)`），
  缩放只改变尺寸、不再让窗口往右下跳；`scale==1` 时与原实现完全等价。
- 窗口位置每帧夹进屏幕，拖动时也夹；位置来源改成 `m_DesiredPos`（用户放的位置），
  放大被临时推回后、缩回去能回到原处，不再累积漂移。
- 新增 `MaxFittingScale()`：倍率上限 = 当前窗口尺寸下屏幕能完整容下的最大倍率；
  顶满时 `+` 置灰。
- 标题栏拖动改为 `OnGUI` 开头自己处理（不再用 `GUI.DragWindow`）：拖动与鼠标 1:1，
  加 3px 位移阈值，避免点 `+`/`-` 时把窗口带跑。
- 位置保存改为 `m_DesiredPos`，不会把被夹回后的临时位置写进配置。

### 分辨率自适应
- 新增 `[UI] ScaleWithResolution`（默认 `true`）：按 1920×1080 基准等比放大，
  取宽、高比例中较小者，只放大不缩小（720p 保持原样）。4K → 2.0x，1440p → 1.33x。
- `[UI] Scale` 改为「相对分辨率基准的倍率」，默认 1 = 该分辨率下的默认大小；
  实际像素倍率 = `Scale × 分辨率基准`，标题栏显示相对值。
- 硬上限从 3.0x 放宽到 6.0x（各分辨率下相对缩放范围一致）。
- 升级提示：手工把 `Scale` 设成 >1 补偿过分辨率的用户，升级后界面会变大，
  把 `Scale` 改回 1 即可；`Position` 含义改为屏幕像素，第一次启动位置可能偏一点，拖回即可。

## 0.18.25（场景列表单独卸载）

- 场景选择页（游戏内列表）每个包内场景多了一个「卸载」按钮：点击两次确认后，
  把该场景所属的 `.var` 从 `AddonPackages` 移回 `AllPackages`，列表自动刷新。
- 只对包内、已安装的场景显示；本地场景文件不显示卸载按钮。
- 包正在被当前场景使用时，按钮显示「正在使用」并禁用；直接点会提示
  “先加载其他场景再卸载”，避免卸载后当前场景丢资源。
- 卸载前日志记录该包里的场景数量（`uninstall confirm: ... scenes in package: N`）。

## 0.18.24（修复 0.18.23 的 AssetBundle 加载失败）

0.18.23 把首次加载改成了 `LoadFromMemoryAsync`，但 Unity 2018.1 对部分压缩块
（例如 `Norm.Cyclorama`、`Register.sofa1`、`Yep.smartphoneFov_Set` 里的 bundle）
会加载失败，日志表现为 `Error during attempt to load assetbundle ... Not valid`。

- 内存加载失败时回退为「写临时文件 → `LoadFromFileAsync`」，成功后原子改名到缓存，
  资源不再丢失；正常 bundle 仍走内存加载，不受影响。
- `creator.name.latest:/...` 别名路径在 `GetVarFileEntry` 查不到时，用我们自己的包索引
  解析成实际版本 uid 再查一次，覆盖 VaM 用 latest 引用依赖的情况。
- 缓存目录改在主线程解析（`CacheManager.GetCacheDir` 走 Unity API），后台只负责删文件；
  启动时主动创建 `ab` 目录，避免「启动过但目录没出现」。

## 0.18.23（AssetBundle 缓存重构）

### 卡顿
- 首次加载场景时不再同步写 `.ab` 缓存。原来 `CustomAssetLoader` 在协程里直接
  `File.WriteAllBytes`，一个复杂场景要同步写 1–3 GB（单个 bundle 见过 400 MB），
  机械盘/杀软环境下表现为「打开场景一直未响应」。现在：命中缓存直接读；未命中先
  `LoadFromMemoryAsync`，缓存交给后台线程写（临时文件 + 原子改名）。
- 写缓存失败（磁盘满/文件被占用/目录只读）只记一条 Warning，不再中断整个加载队列。

### 缓存正确性
- key 从「文件名_大小」改为 `v2_` + FNV1a64(包标识 + 包内路径 + 大小 + zip 条目时间戳)：
  不同包里同名同大小的 bundle 不再互相命中；包原地重打包（大小不变）也会失效。
- 加载到损坏的 `.ab` 时自动删除并重建，不再永久缺资源。
- 旧格式缓存（没有 `v2_` 前缀）启动时后台清理一次。

### 容量
- 新增 `AssetBundleCacheLimitMB`（默认 4096，0 = 不限）。启动 60 秒后按最后写入时间
  修剪到上限的 90%，之后每累计写入 512 MB 再修剪一次；最近 10 分钟写过的文件跳过。

### 其他
- `GetAssetBundleCacheDir` 失败时返回 null（退化为不缓存），不再把异常抛给调用方。
- 组件未就绪时的 bundle 请求先攒起来，`Start()` 后补处理，不再丢请求。
- 引用计数只在加载成功时 +1，失败路径不再泄漏。

## 0.18.22（Hub 缩略图与详情页返回）

### Hub 缩略图
- 图片队列原来只推进队首一张，Hub 一页封面（约 20 张）要串行下载 20 次，
  实测约 30 秒才陆续出图。现在允许最多 3 个 http 请求同时在飞；解码仍在单 worker
  串行执行，队列顺序与缓存语义不变。
- 每个 `UnityWebRequest` 加 15 秒超时：单张慢图不会再把整条队列（含文件浏览器的
  缩略图）一起堵住；超时/连接失败（`responseCode == 0`）自动重试 2 次，避免一张图
  失败后永久空白。
- 被取消的队列项会 `Dispose` 掉未完成的请求，长时间浏览不再累积句柄。
- 同一张封面不再重复入队。`JSONStorableUrl` 的构造会回调一次、构造之后又显式调了一次，
  原来每张图会发两个相同的 HTTP 请求。

### Hub 详情页
- 「返回」改为关闭全部详情、回到 Hub 列表。原逻辑在栈里还有别的详情时会 `Peek`
  并 `NavigateToOverview` 到栈中下一个资源；而「下载中」面板（`OpenDownloading`）
  会把每个正在下载的资源逐一压栈，于是按一次返回就落到了另一个资源的详情页。
- `CloseAllDetails` 关面板时对空 id、重复键做了保护，并顺带清掉没在下载的残留面板
  （原来错误回调里的 `CloseDetail(null)` 会走到 `savedResourceDetailsPanels.Remove(null)`）。

## 0.18.20 / 0.18.21（修「加载后场景从列表消失」的真正原因）

0.18.13–0.18.19 一直以为问题出在「列表没有重建」，加了时间戳、订阅、强制重建都没用。
0.18.19 的埋点日志给出了反证：列表每次都在重建（`didRebuild=True`），但**候选本身少了一条**——
`candidates for Saves/scene` 从 961 变成 960，正好是刚加载的那个包。

根因是 0.18.3 引入惰性条目时留下的漏洞，三个环节拼起来才显形：

1. 注册惰性包时 `RegisterFileEntry` 里有 `if (!varPackage.EntriesMaterialized) return;`，
   条目没有进 `allVarFileEntries`。
2. 加载场景时 `FileManager.FileExists` → `FindEntry` 触发物化，`EntriesMaterialized` 变成 true，
   但**没有任何代码把条目补进全局索引**。
3. `FindVarFilesRegex` 两段都拿不到它：第一段遍历 `allVarFileEntries`（没有），
   第二段 `if (vp.EntriesMaterialized) continue;`（跳过）。

于是这个包的所有条目从候选里消失；点「刷新」会重新走 `RegisterPackage → RegisterFileEntry`，
此时包已物化、补登记成功，条目才回来——这就是「刷新能恢复」的原因。
上游 v0.15 没有惰性条目，注册时条目就全部进表，所以从来没有这个中间态。

- 新增 `FileManager.RegisterMaterializedEntries(VarPackage)`，把物化后的条目补进
  `allVarFileEntries` / `uidToVarFileEntry` / `pathToVarFileEntry`（带去重）。
- `VarPackage.EnsureFileEntries()` 末尾调用它。
- 0.18.19 的诊断日志（`Show:` / `candidates for` / `UpdateFileList:`）保留但降为 `LogVerbose`，
  需要排查时把 `VerboseLog` 打开即可。

## 0.18.13（回退列表生命周期改动，只留诊断）

0.18.7–0.18.12 围绕「刷新后列表重建」做了六次改动，每一次都在引入新问题
（场景打不开、第一次打开空白）。这一版把它们全部回退到 0.18.6 的行为：

- 移除 `FileManagerRefresh` 订阅、`ResetDisplayedPage`、`Show()` 里的强制 `cacheDirty`、
  以及「下一帧重建」协程。
- 列表恢复为原来的按需重建（打开窗口或切目录时）。
- 只保留一行诊断：场景条目被 `isNewestEnabledVersion` 跳过时打印
  `scene filtered as not-newest: <路径>`。

结论：原始问题（加载后该场景从列表消失）仍未修，但先保证插件可用。

## 0.18.12（修复 0.18.10 引入的「场景打不开」）

- 0.18.10 在 `FileManagerRefresh` 回调里同步调用 `UpdateFileList()`。这个回调是在
  `FileButton.OnClick` 内部、安装完包、紧接着要执行 `LoadFromSceneWorldDialog` 的路径上触发的；
  同步重建列表会把**正在执行点击的那个按钮**回收掉，点击流程随之中断，场景就再也加载不出来。
- 改为 `StartCoroutine(RebuildListNextFrame())`：下一帧再重建，此时点击流程已经结束。

## 0.18.11（诊断场景条目被过滤）

- 场景条目因为 `!Package.isNewestEnabledVersion` 被跳过时，如果内部路径在 `Saves/scene/` 下，
  打印 `[var browser] scene filtered as not-newest: <路径>`。用来确认「刚加载的场景不显示」
  是不是被这条版本过滤挡掉的（安装后包从 AllPackages 移到 AddonPackages，包组需要重新判定
  最新启用版本）。

## 0.18.10（窗口开着时立刻重建列表）

- `FileBrowser.OnFileManagerRefresh()` 里，若窗口正处于显示状态，直接调用 `UpdateFileList()`，
  不再把「列表已过期」这个标记拖到下一次打开或切目录。这是 0.18.6 之后症状反复的真正原因：
  包刷新完成后列表被标脏，但唯一消费该标记的是 `Show`/`GotoDirectory`，窗口一直开着时
  永远不重建，于是显示的是旧快照——旧快照里的条目对象在包移动时已失效，逐帧过滤把它隐藏了。

## 0.18.9（每次打开都重建列表）

- `FileBrowser.Show()` 里直接置 `cacheDirty = true`：以前打开窗口时若路径没变、时间戳又没变，
  会直接复用上一次的缓存，而那份缓存可能是包被移动（安装）之前建的。这是「加载场景后
  该场景不显示、手动刷新才回来」最直接的解释。
- 诊断：`FileManagerRefresh` 送达时打 `refresh hook fired, list marked dirty`；
  每次列表重建打 `list rebuilt: N items, dir=..., format=..., inGame=...`。

## 0.18.8（诊断：刷新后条目是否还在）

- 纯诊断版本。`FileManagerRefresh` 回调里记下刷新前选中的条目，列表重建完成后打一行：
  `refresh rebuild: N items, previous selection present: True/False (uid:/path)`。
  用途：区分「列表根本没重建」与「重建了但那个条目确实不在列表里」——加载场景会把它所属的包
  从 AllPackages 移到 AddonPackages，两种原因的修法完全不同。
- 重建时额外 `ResetDisplayedPage()`，避免页码停留在重建前的页导致看起来是空的。

## 0.18.7（列表刷新时机）

- 修：加载/卸载场景后，刚加载的那个场景在插件列表里消失，要手动点刷新才回来。
  原因有两个，同时命中才出问题：
  1. `FileManager.Refresh` 在**扫描开始前**就写了 `lastPackageRefreshTime`。扫描协程的第一件事是
     把移动过的包 `UnregisterPackage`，扫到它时再 `RegisterPackage`；这中间它在插件眼里不存在。
     如果列表正好在这个窗口重建，就会把「包不存在」的快照缓存下来，并把 `lastCacheTime` 写成更晚的值，
     此后 `lastPackageRefreshTime > lastCacheTime` 永远不成立，列表不再重建。
  2. `FileBrowser` 没有订阅 `MessageDef.FileManagerRefresh`（只有 `FileButton` 订阅），
     所以扫描结束这件事列表本身收不到通知。
- 改：`lastPackageRefreshTime` 挪到 `StartScanCo` 末尾（注册全部完成、缓存落盘之后）再写；
  `FileBrowser` 订阅 `FileManagerRefresh`，收到就把 `cacheDirty` 置真，扫描结束必然重建一次列表。
- 去掉 0.18.6 的 `scan profile` 诊断行与 `VarPackage.Prof*` 计时字段。

## 0.18.6（扫描阶段计时）

- 纯诊断版本：冷启动扫描结束会多打一行
  `scan profile: zip Xms, dump Yms, register(total-incl-above) Zms`。
  `zip` 是打开并枚举包内条目，`dump` 是读标签/meta 并写缓存 json，`register` 含前两者。
  下一版按这行数据决定把哪一段挪到扫描之后。

## 0.18.5（冷启动单帧完成）

- 首次冷启动（没有包缓存）不再按帧分片，一次扫完。
  依据：`ScanVarPackage` 的真实计算量只有 3~5 秒（2718 个包、13 万个条目，
  其中读 zip 目录 0.46s、读全部标签与 meta.json 9.5MB 约 1.6s、写 2718 个缓存文件 0.77s），
  而启动阶段 VaM 一个渲染帧要 1~2 秒 —— 0.18.4 每帧 250ms 的配额换来 10~16 次 yield，
  等于把 4 秒的活拖成 16 秒。这里让帧没有任何收益，只是把时间挪到等待上。
- 温缓存的手动刷新仍是 4ms/帧，界面不卡；只有「首次 + 无缓存」这一次例外。

## 0.18.4（冷启动分帧）

- 冷启动扫描从「每 20 个包让出一帧」改成「每帧最多 250ms 计算量」。
  实测（用 Python 直接读 zip 中央目录）全部 2718 个包枚举只要 **1.3 秒**，
  说明 0.18.3 冷启动 100 秒的耗时不在计算，而在**等待渲染帧**：
  启动阶段一帧常常是几百毫秒，按包数分片等于把 2 秒的活摊到上百个慢帧上。
  改成按时间配额后，冷启动预计落在 2~4 秒（取决于磁盘），温缓存手动刷新仍是 4ms/帧不卡界面。
- 新增 verbose 日志 `scan pacing: N frame yields, budget Xms`，可直接看出分了几帧。

## 0.18.3（启动：惰性条目）

- 启动扫描不再为每个包内条目创建对象。缓存命中的包只挂载 `FileEntryNames/LastWriteTime/Sizes`
  原始数组，第一次真正浏览该包时才建 `VarFileEntry`。
  按 2780 个包、每包约 200 条估算，启动时少建约 55 万个对象、约 110 万个字符串拼接，
  以及三张全局字典的 55 万次插入 —— 实测扫描耗时（`package scan finished` 那行）从 2.3 秒级降到 1 秒以内。
- 文件查找改为「先查全局索引，未命中再按 `包标识:/包内路径` 直接解析」：
  `FileExists` / `IsFileInPackage` / `GetVarFileEntry` / `GetDirectoryName` 都走这条路径，
  语义与原来一致（命中返回 true，未命中照旧回落到 `File.Exists`）。
- 标签处理改成「条目名 → 标签串」映射，登记标签频次时不再遍历条目对象；
  条目建出来时再回填 `ClothingTags/HairTags`。
- 目录枚举（`FindVarFilesRegex`）对惰性包按名字直接匹配，命中才建条目。

## 0.18.2（可观测性）

- 日志时间戳加毫秒：`HH:mm:ss` 只到秒，判断「界面早出 10 秒」这种差别时不够用，
  改成 `HH:mm:ss.fff`。
- 新增两条常开日志（不需要 VerboseLog）：
  - `[var browser] file browser UI created at 1.23s (package scan still running)` —— 开局到界面可用
  - `[var browser] package scan finished: 2701 packages in 12.40s` —— 扫描规模与耗时
  有了这两条，日志里直接能看出「先出界面、后扫完」是否生效。
- `FileManager Refresh(...)` 在 0.18 已降级为 VerboseLog，验证时要先打开 `VerboseLog=true`；
  README 的验证步骤已同步说明。

## 0.18.1（界面不再等扫描）

- 主窗口与 Hub 面板的创建不再依赖「扫描完成」。原来 `m_UIInited` 要等
  `FileManager` 的 refresh 回调（扫描结束才触发）才置位，实测开局要等 10 秒以上
  才看到窗口；现在只等场景里的 `fileBrowserWorldUI` 与 Hub 预制体就绪，两帧内就建好。
- 列表在扫描期间可以先显示已扫到的部分。扫描结束时 `FileManager.lastPackageRefreshTime`
  会更新，`FileBrowser` 现有的 `lastPackageRefreshTime > lastCacheTime` 判断会让列表
  自己重建一次，不需要额外通知。
- 创建失败不再是「永远没有界面」：`TryCreateFileBrowser` / `TryCreateHubBrowse` 带前置
  条件检查、异常清理（销毁半成品）与逐帧重试（最多 600 次，约 10 秒），失败会写日志。
- 扫描期间主窗口只显示包数与进度，操作按钮要等扫描完成后才出现，避免在扫描中间触发
  安装/卸载/刷新这类会改包集合的操作。
- 主窗口新增一行「正在扫描包…」提示；`MiniMode` 下两个场景按钮在界面就绪前自动禁用。

## 0.18（启动与内存）

### 启动扫描
- 条目名不再逐条跑正则：`VarFileEntry.Name` 从 `Regex.Replace(Path, ".*/", "")` 改为
  `Substring(LastIndexOf('/') + 1)`。首次全量扫描约 55 万次正则调用，实测是启动期最密集的一处分配。
- 缓存写入攒批：扫描时每个包写一个 `Cache/AllPackagesJSON/v2/<uid>.json`，1000 多个包就是
  1000 多次 4KB 小文件写，和 zip 读取交错进行。现在先进内存队列，攒满 128 条或扫描结束时一次写完。
- 换场景不再无条件重扫：`Init()` 用「.var 数量 + AddonPackages/AllPackages 的 mtime」做指纹，
  包集合没变就跳过全量 `Refresh`。切场景重跑 `Init` 原本每次都要重扫 2700 多个包。
- v1 遗留缓存清理只在首次执行，不再每次切场景都去枚举 `Cache/AllPackagesJSON`。

### 界面
- 主窗口（IMGUI 那一层）支持中文：新增 `UiText` 文本表与 `Language` 配置项，
  默认 `auto` 跟随系统语言，可设 `zh`/`en`。
- 只翻译插件自己绘制的文字；tag 原文、`fileBrowserSortBy` 枚举名、`JSONStorable` 的 name、
  配置键等参与逻辑比较与持久化的值保持英文，避免"翻译把功能翻坏"。
- FileBrowser 与 Hub 面板的文本来自游戏 prefab 与 XUnity.AutoTranslator，本版不动。

### 修复
- 预置类目目录不存在时（全新安装的 `Saves/Person` 等）不再抛
  `DirectoryNotFoundException` 并被记成错误日志，改为按空列表处理。
- 中文模式下 IMGUI 默认字体缺 CJK 字形，临时切换到系统字体
  （微软雅黑/黑体/宋体），绘制完立即还原，不影响游戏自身界面。

- 首次扫描期间（界面尚未创建）改为显示扫描进度，不再只显示“正在启动”。
- `FileManager Refresh(...)` 从 Warning 降为 Verbose，避免每次刷新刷屏。

- Hub 的 JSON 请求（包索引、资源列表、详情）改为 15 秒超时 + 最多 3 次重试，
  退避 2/4 秒；瞬时 TLS/网络抖动不会再直接判失败。
- 包索引失败时给一句可读的提示（中英双语），原始 curl 错误只进日志。

### 兼容
- 编译引用改为 BepInEx 5.4.5（旧版安装不再报 "targets a wrong version of BepInEx"；
  在 5.4.23 上也不会报，因为插件声明的目标版本低于运行时版本）。
- 去掉 Awake 里多余的无参 `PatchAll()`：它扫整个程序集找不到补丁，只会产生
  "Could not find any valid Harmony patches" 噪音；逐类型安装的那几个调用不受影响。
- 新增补丁计数日志：启动时打印 `harmony patches applied: N`，
  若为 0 会记 Error，便于一眼判断 hook 是否真的生效。

### 内存
- 包 zip 句柄按 LRU 只保留最近 32 个。原本 `Scan()` 结束对所有包执行 `ZipFile = zipFile`，
  等于让 2700 多个包各挂一个 `FileStream` 和一份中央目录。读取条目期间用 `VarFileEntryStream`
  给包加 pin，避免正在读的 zip 被淘汰。
- 缩略图内存缓存改为 LRU，上限 512 张（256×256 RGBA 每张约 256KB）。原本无上限，
  翻遍所有包时常驻数百 MB 纹理。

## 0.17（收尾）

### 标签体系
- 新增 `TagRegistry`：扫描时登记每个 clothing/hair 标签的出现次数，持久化到
  `Custom/PluginData/sfishere/TagCounts.tsv`（TSV，UTF-8）。
- 「Unknown Tags」下拉框不再只有 `bikini` / `tail` 两个硬编码值，改为按出现频次取前 300 个；
  中文与作者自造标签从此可筛选，不必改代码发版。
- 未选中具体未知标签时，任何未知标签都算命中（原来选中「未知」反而筛不出东西）。
- 该下拉框改为非 storable，不再写进场景存档。

### 缓存
- 启动时清理 v1 遗留：`Cache/AllPackagesJSON` 根目录的 per-uid json 与 `AllPackages.bytes2`
  （0.16 起已改用 `Cache/AllPackagesJSON/v2/`，旧文件是纯垃圾）。
- 启动时清理旧版 `.vamcachemeta`：0.15.2 修正了缩略图 meta 文件名后，旧命名的文件永远命不中。

### 界面
- 打开浏览器或 Hub 时隐藏背后的 VaM 开始界面，关闭后恢复。
- 缩放按钮挪到最左、固定宽度并显示当前倍率，状态文本改到其后，不再被包数/进度顶开。

未做：左侧目录面板（issue #10-1）。原实现是叠在原生浏览器之上的一层 IMGUI 窗口，
能改列表根但会与原生滚动位置、缓存键互相干扰，观感也不统一，权衡后撤掉。

### 性能
- Hub 列表项改用对象池，翻页不再逐项 `Instantiate` / `Destroy`；复用时清空上一项的缩略图与回调。

## 0.16（含内部迭代 0.15.3 / 0.15.2 / 0.15.1 的全部改动）

### 健壮性（补丁降级）

- `VamHookPlugin.Awake` 里 5 组 Harmony `PatchAll` 改为逐个 `SafePatch`：某一组补丁打不上时
  只禁用对应功能，并记一条 Warning，其余功能继续工作。以前任意一组失败都会让插件整体不加载。
- 打不上的功能会记进 `UnavailableFeatures`，并在拖拽窗口标题下方显示「部分功能不可用」提示。
- 新增 `src/Reflect.cs`：反射字段/方法句柄按 `Type + 名称` 缓存，解析失败只记一次 Warning 并
  返回 `null`。以前每个补丁每次调用都重新 `GetField`/`GetMethod`，且字段名写错会抛异常。
- `SuperControllerHook` 重写：抽出 `ShouldBypass(QueuedImage)`（跳过网络缩略图、`webRequest`
  非空、`useWebCache`、http 路径），以前只有 `QueuedImage.Finish` 做了这种排除，
  `QueueThumbnail` / `QueueThumbnailImmediate` / `QueueImage` 没有，会把 Hub 下载的预览图当成
  本地图片去查缓存。
- 去掉 `PostQueueImage` 里对 `numRealQueuedImages` / `progressMax` 的裸减；改为
  `Reflect.AdjustInt`，且结果钳制到 `>= 0`，避免与 VaM 内部的递减叠加后进度条出现负数。
- `DAZMorph.LoadDeltas`：顶点数超过 1000 万直接报错返回；`DAZMorphMgr.cache[path] = deltas`
  用索引器写入，重复键不再抛异常；只有真正读到数据才置 `deltasLoaded`。
- `AtomHook` 6 个补丁全部包 try/catch；`SubScene.GetStorePath` 改走 `Reflect.Invoke`，
  内侧方法改名时降级为「不处理」而不是抛异常打断用户操作。
- `HubResourcePackageHook` 整体包 try/catch，`responseHeaders` 为 null 时不再空引用。

### 处理器与内存

- 文件按钮加对象池（`MaxSpareFileButtons = 512`）：翻页/搜索时回收的按钮留在栈里复用，
  不再每次 `SpawnObject` + `AddComponent` + `DestroyImmediate` 整条 prefab。
- `HeapSnapshotCollector.cs` 用 `#if UNITY_EDITOR` 包住（它依赖 `UnityEditor`，本来就不参与
  玩家版构建，现在即使被 csproj 通配符收进去也不会编译失败）。

### 文件与配置

- Hub 下载文件名加 `SanitizeFileName`：去掉路径分隔符、`.`/`..`、非法字符，超长时保留扩展名截断
  （以前直接用 `Content-Disposition` 里的原文拼路径，能被写进子目录）。
- 启动时 `ClampSettings()` 校验配置：`CodePage` 只接受 0/936/932/949/950，
  `ThumbnailSize` 64–1024，`MaxTextureSize` 64–4096，`UIScale` 0.5–3。
- 包缓存目录改为带 schema 版本号：`Cache/AllPackagesJSON/v2/`。格式再变时直接换版本号目录，
  不做就地迁移。

### 工程

- 新增 `CHANGELOG.md`（本文件）。
- 新增 `tools/fetch-roslyn.sh` + `tools/check-syntax.sh` + `.github/workflows/syntax-check.yml`：
  云端只能做语法/括号检查（完整编译需要 VaM 的闭源程序集），会过滤掉「缺程序集」类错误，
  语法错误必须为 0。
- 新增 `.gitignore`（`build/`、`tools/csc/`、`*.nupkg`）。

### 下载与启动

- Hub 下载支持并发：`Settings.DownloadConcurrency`（默认 2，范围 1–4）。以前队列一次只取一个，
  批量下载时后面的包纯排队。进度回调本来就是每个请求各自持有的，不会互相覆盖。
- 新增 `Settings.StartupScanMode`（默认 0）：设为 1 时启动阶段只加载**已有缓存**的包，
  没有缓存的包不解压、不扫描，进度条会提示「N 个包待扫描」，点一次刷新即补全。
  这是「第一次冷启动很慢」的可选解法。真正把扫描搬到后台线程没有做——`VarPackage.Scan`
  内部用到 `JsonUtility` / `Debug.Log` 等只能在主线程调用的 Unity API，硬搬会引入随机崩溃，
  收益（只影响第二次启动之后）也不划算。已经做了的是按时间预算分片（见 0.15.2）。

## 0.15.2

### 性能

- `LogUtil` 增加 `Verbose` 开关（`Settings.VerboseLog`，默认关），热路径 27 处
  `LogUtil.Log` 改为 `LogUtil.LogVerbose`：图片请求/命中、每张缩略图入队、每个 preset 加载、
  每次刷新列表都会打日志，其中经 `DateTime.Now.ToString` 格式化，是实打实的主线程开销。
- `FileManager.NormalizeCommon` / `NormalizeLoadPath` 的 4 条正则改为 `static readonly`，
  以前每处理一个路径 new 一次 `Regex`（每个文件加载都要走，还伴随 GC 压力）。
  `NormalizeLoadPath` 里的 `Regex.Replace("^\\./", …)` 改成 `Substring(2)` 拼接。
- 包扫描改为按**时间预算**分片：`ScanVarPackage` 每帧最多干 4ms（`Stopwatch` 计时），
  不再固定「每 20 包 yield 一次」——包大小差异很大，固定包数不能约束单帧耗时。
- 扫描进度广播节流：`ScanPostProgress` 按 2% 或 0.25s 发一条，以前**每个包**都做一次字符串拼接
  加 `MessageKit` 广播（2000 个包 = 2000 次分配 + 2000 次 UI 回调）。
- 缩略图缓存 meta 文件名修正：原来 `text + "meta"` 拼出 `.vamcachemeta`，现在 `.vamcache.meta`，
  且命中判断同时要求 `.vamcache` 与 `.meta` 存在。旧缓存会失效一次，之后正常。
- 游戏内列表（`inGame` 分支）先建一次 `HashSet` 的 jpg 索引再比对，不再对每个 json/vap 都
  `File.Exists` 一次；后缀比较用 `OrdinalIgnoreCase`。
- Hub 下载改为流式落盘：`DownloadHandlerFile` + 临时文件 `.download`，成功后再 `File.Move` 到位。
  以前整个包读进 `byte[]`（大包几百 MB 直接顶爆内存）。带 60s 超时、最多 3 次指数退避重试。

## 0.15.1

### 正确性

- 排序比较器补上相等返回 0（原来 `if (a > b) return -1; else return 1;`，相等也返回 1，
  违反 `IComparer` 契约，`List.Sort` 可能抛 `IComparer.Compare() method returns inconsistent results`）。
- `ShowLast` 排序真正实现（原来和 `ShowFirst` 是同一段代码）；目录/文件分组改为按
  `isDirectory` 分两段排序后拼接，不再改动 `cachedFiles` 本身。
- `CustomImageLoaderThreaded.StopThreads` 的 `while (thread.IsAlive) { }` 忙碌等待改为
  `Join(2000)`，超时就放弃该线程而不是卡住主线程；超时路径不再 `Close` 事件对象，
  避免后台线程还在 `WaitOne` 时抛 `ObjectDisposedException`。
- 图片队列加锁：`queuedImages` 是主线程与工作线程共享的 `LinkedList`，原来只靠 `volatile`
  字段，没有任何互斥。现在入队/出队/预处理/后处理全部走 `queueLock`，工作线程只在锁内取表头，
  `Process()` 在锁外做。
- 包缓存时间戳改用 `ToFileTimeUtc().ToString()` + `ParseCachedFileTime` 解析，
  不再依赖 `DateTime.ToString()` / `DateTime.Parse` 的系统区域设置（换语言后缓存全部解析失败）。
- 缓存命中前校验 `.var` 的 `Size` 与 `LastWriteTime`，文件被替换后不会继续用旧缓存；
  0.15 及更早写出的缓存没有这两个字段，首次读取时按旧行为信任一次并补写回去
  （`UpgradeCacheValidation`），避免升级后重扫几千个包。
- `VarPackageMgr` 缓存文件加 magic + 版本号，`Init` 全程 try/catch，损坏时清空重扫并删掉坏文件；
  写缓存改为「写 `.tmp` → `File.Replace`」，不再直接覆盖（以前写到一半崩溃会留下半截文件）。
- Hub 下载成功改为先写 `.part` 临时文件再 `File.Move` 到位，并触发一次 `FileManager.Refresh()`；
  下载完不再需要手动刷新才能看到新包。
- `ImageLoadingMgr` 磁盘缓存 key 加入 `LastWriteTime`（原来只含 `Size`，同尺寸不同内容的图会串）。
- `tags.Add` 改为索引器赋值，同名 key 不再抛 `ArgumentException` 中断扫描。
- `FileManager.ClearAll` 先判空再取 `.Values`。
- 刷新列表时不再 `ClearSearch()` 清空用户正在输入的搜索词。
- `.disabled` 机制恢复：`SyncEnabled()` 重新按 `<包路径>.disabled` 判断。
- `Settings.ThumbnailSize` 不再是死配置（缩略图尺寸改为读它，不再硬编码 256）。
- 新增 `isVAMCacheDir` 配置（默认 true）：缓存放在 VaM 的缓存目录下，设为 false 则用
  `<游戏目录>/Cache/var_browser_cache`。对应上游 issue #8。
