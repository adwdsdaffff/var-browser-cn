var_browser 0.18.30
===================

这一版是图片加载诊断、超时修复、原生 Hub 列表缩略图修复，以及按包清理缓存。

改了什么
--------

- 图片加载失败会写 Verbose 日志：
  `[var browser] image load failed: <URL> - <错误>`
  打开 VerboseLog 后，缩略图空白时能看到是哪张图、是超时 / SSL / HTTP 错误。
- 队列首图重试时新建的 UnityWebRequest 之前没有设置超时（默认不超时），
  一旦连接挂住就会卡住整个缩略图队列；现在也套用 15 秒超时。
- 纹理缓存 meta 改回 VaM 原生命名 `.vamcachemeta`（原生 ImageLoaderThreaded 读的是
  「数据文件 + meta」）。之前 var_browser 改用 `.vamcache.meta` 并删除旧 `.vamcachemeta`，
  导致游戏自带 Hub 等原生加载器看到 `.vamcache` 数据文件却找不到 meta，
  报 Missing cache meta file、列表缩略图空白。现在读取两种名字都兼容，
  启动时把旧 `.vamcache.meta` 迁移成 `.vamcachemeta`（只做一次，不删除任何文件）。
- 按包（场景）清理缓存：删除/移出扫描根的包、清理无效包、清理旧版本时，在后台清除
  该包条目自己对应的贴图缓存（Cache\Textures）、AssetBundle 缓存
  （Cache\var_browser_cache\ab）和包缓存 json（Cache\AllPackagesJSON\v2\<uid>.json）。
  不打开 zip（用包缓存里的条目名称/大小/时间），不碰依赖包、Hub URL 图、配置和
  VaM 自身缓存；普通卸载（AddonPackages ↔ AllPackages 移动）不清。无删除时零开销。
  日志汇总：`package cache cleanup: N packages, removed ...`
- 说明：Hub 的创作者头像 URL 带 `?0` 时 CDN 返回 403（浏览器同样打不开），属于 Hub/CDN 侧问题。

安装
----

覆盖 <VaM>\BepInEx\plugins\var_browser.dll
（281,600 字节，md5 65294bda30f0db0978ff3ee1f849ed57）。

回滚
----

覆盖回 0.18.29 的 dll 即可。
