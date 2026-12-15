var_browser 0.18.29
===================

修复 Hub 详情页“点进去网页链接不对、货不对板”。

问题
----

Hub 列表项从 0.17 起用了对象池。刷新/翻页后，旧列表项的按钮监听没有被清掉，
同一个“打开详情”按钮上叠了旧资源和新资源两个回调。点一次会发两次详情请求，
两个响应谁后到，谁就把它那个资源的网页地址写进共享网页面板，于是打开的是上一个/另一个资源。

修复
----

- 列表项销毁时解绑 openDetail / payTypeAndCategorySelect / creatorSelect 三个 action 的按钮监听。
- 放回对象池时再清一次三个按钮的回调（兜底）。
- 相关路径加 Verbose 日志：OpenDetail / Hub navigate web / Hub detail received。

验证
----

打开 VerboseLog 后点一次资源，日志里应该只有一个 Hub OpenDetail、一条 Hub navigate web，
后面的 detail received 的 resource_id 与点击项一致。

安装
----

覆盖 <VaM>\BepInEx\plugins\var_browser.dll
（276,480 字节，md5 8bf06b408698db145d06d0c3ff079aa3）。

回滚
----

覆盖回 0.18.28 的 dll 即可。
