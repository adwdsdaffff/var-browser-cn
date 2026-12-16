# 更新记录

本文件记录相对上游 [`sFisherE/var_browser`](https://github.com/sFisherE/var_browser) v0.15 的改动。
上游 v0.15 的发布只替换了 `var_browser.dll`，`VarBrowserSessionPlugin.cs` 与 v0.14 完全相同，
因此这里的版本号只用于区分「哪一版 DLL」。

对外发布版本为 **0.16**，一次性包含下面三节的全部改动；`0.15.1 / 0.15.2 / 0.15.3` 是 0.16 的
内部迭代编号，保留下来便于按批次回溯问题。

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
