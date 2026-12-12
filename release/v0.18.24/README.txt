var_browser 0.18.24
===================

修复 0.18.23 引入的问题，其余与 0.18.23 相同。

问题
----

0.18.23 把 AssetBundle 的首次加载改成了「读进内存，再 LoadFromMemoryAsync」。
Unity 2018.1 对部分压缩块不兼容，会出现：

  Error during attempt to load assetbundle Norm.Cyclorama.latest:/... Not valid
  Error during attempt to load assetbundle Register.sofa1.latest:/... Not valid
  Error during attempt to load assetbundle Yep.smartphoneFov_Set.latest:/... Not valid

场景里对应的道具/家具/手机就会缺失或异常。

修复
----

- 内存加载失败时自动回退：把数据写成临时文件，用 LoadFromFileAsync 加载，
  成功后原子改名到正式缓存。正常 bundle 仍走内存加载，速度和 0.18.23 一样。
- `creator.name.latest:/...` 这种别名路径查不到条目时，用插件自己的包索引解析成
  实际版本 uid 再查一次，不再直接报 “entry not found”。
- 缓存目录改在主线程解析：以前后台线程里调 `CacheManager.GetCacheDir()`（Unity API），
  可能静默失败，导致 `Cache\var_browser_cache\ab` 不创建、旧缓存清不掉。
  现在启动时主线程先建好目录，后台只负责删文件。

安装
----
覆盖 <VaM>\BepInEx\plugins\var_browser.dll
（264,704 字节，md5 46fadc41fa18223674e21dd25891e43a）。

如果你已经在 0.18.23 上跑过，旧的 v2_ 缓存里可能有加载失败留下的空文件；
这次会自愈（加载失败自动删除重建），不用手动清。

回滚
----
覆盖回 0.18.23 或 0.18.22 的 dll 即可；配置项保持兼容。
