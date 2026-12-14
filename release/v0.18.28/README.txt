var_browser 0.18.28
===================

这一版是稳定性与性能修复，没有新功能。

改了什么
--------

文件操作
  - 安装、卸载、全部卸载的 File.Move 都加了异常处理：文件被占用/权限不足时记录日志并继续，
    不再中断整批操作。
  - 安装/卸载移动后同步更新 packagesByPath 索引。

扫描
  - 包指纹改为所有 .var 的“相对路径 + 大小 + mtime”哈希：子目录里替换包后不会再跳过扫描。
  - 缓存按“缓存文件比 .var 新”判断，包更新自动失效，不用手动删缓存。
  - 已安装数量按文件系统统计，不再随扫描中间态跳动。

线程安全
  - 后台纹理/AssetBundle 加载与扫描共用一把索引锁（FileManager.IndexLock）。
  - 包内流每次打开独立 ZipFile，不再和主线程共用同一个 zip。

性能
  - 打开列表/查询条目不再展开整包，只构造访问到的那一条（FindEntryFromCache）。
  - 列表查询结果按目录+通配符缓存，刷新/安装/卸载后失效。
  - 「全部卸载」的遍历和移动放到后台线程。

其他
  - ReadAllBytesCoroutine 补异常捕获、后台线程、动态容量。
  - OnDestroy 保存加异常保护。
  - OnClick / OnInstalled 日志降为 Verbose（VerboseLog=true 才输出）。

安装
----

覆盖 <VaM>\BepInEx\plugins\var_browser.dll
（275,968 字节，md5 ccb4c2c78c44634a80c719a53f9f8161）。

回滚
----

覆盖回 0.18.27 的 dll 即可。
