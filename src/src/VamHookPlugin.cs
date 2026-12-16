using BepInEx;
using HarmonyLib;
using ICSharpCode.SharpZipLib.Zip;
using Prime31.MessageKit;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
namespace var_browser
{
    //插件描述特性 分别为 插件ID 插件名字 插件版本(必须为数字)
    [BepInPlugin("vam_var_browser", "var_browser", "0.18.30")]
    public partial class VamHookPlugin : BaseUnityPlugin //继承BaseUnityPlugin
    {
        private KeyUtil UIKey;
        private KeyUtil CustomSceneKey;
        private KeyUtil CategorySceneKey;
        private Vector2 UIPosition;
        private bool MiniMode;
        float m_UIScale = 1;
        Rect m_Rect = new Rect(0, 0, 160, 50);
        //v0.18.25: 用户希望窗口待在的位置（屏幕像素，左上角）。
        //m_Rect.x/y 是“实际画出来的位置”，装不下时会被夹回屏幕内；
        //这个值不随缩放变化，所以缩回去还能回到用户放的地方，不会累积漂移。
        Vector2 m_DesiredPos;

        public static VamHookPlugin singleton;

        static string cacheDir;
        public static string GetCacheDir()
        {
            if (string.IsNullOrEmpty(cacheDir))
            {
                cacheDir = GetCacheRoot() + "/var_browser_cache";
                if (!Directory.Exists(cacheDir))
                {
                    Directory.CreateDirectory(cacheDir);
                }
            }
            return cacheDir;
        }
        // P0: issue #8，缓存根目录可配置；默认沿用 VaM 自己的缓存目录
        static string GetCacheRoot()
        {
            var setting = Settings.Instance.isVAMCacheDir;
            if (setting != null && setting.Value)
            {
                return MVR.FileManagement.CacheManager.GetCacheDir();
            }
            return Directory.GetCurrentDirectory() + "/Cache";
        }
        static string abCacheDir;
        public static string GetAssetBundleCacheDir()
        {
            if (!string.IsNullOrEmpty(abCacheDir))
            {
                return abCacheDir;
            }
            try
            {
                string dir = GetCacheRoot() + "/var_browser_cache/ab";
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                abCacheDir = dir;
            }
            catch (Exception ex)
            {
                // 缓存目录不可写时不要抛给调用方，退化为“不缓存”，加载照常
                LogUtil.LogWarning("[var browser] assetbundle cache dir unavailable: " + ex.Message);
                abCacheDir = null;
            }
            return abCacheDir;
        }
        void Awake()
        {
            singleton = this;

            Settings.Init(this.Config);
            UiText.Init(Settings.Instance.Language.Value);
            LogUtil.Verbose = Settings.Instance.VerboseLog.Value;
            // v0.17: 标签频次统计要在建 UI 之前读进来，否则第一次弹出的未知标签下拉框是空的
            TagRegistry.Load();
            UIKey = KeyUtil.Parse(Settings.Instance.UIKey.Value);
            CustomSceneKey = KeyUtil.Parse(Settings.Instance.CustomSceneKey.Value);
            CategorySceneKey = KeyUtil.Parse(Settings.Instance.CategorySceneKey.Value);
            m_UIScale = Settings.Instance.UIScale.Value;
            UIPosition = Settings.Instance.UIPosition.Value;
            MiniMode = Settings.Instance.MiniMode.Value;

            m_Rect = new Rect(UIPosition.x, UIPosition.y, 160, 50);
            m_DesiredPos = new Vector2(UIPosition.x, UIPosition.y);
            if (MiniMode)
            {
                m_Rect.height = 50;
            }
            ClampSettings();
            ZipConstants.DefaultCodePage = Settings.Instance.CodePage.Value;


            this.Config.SaveOnConfigSet = false;
            Debug.Log("var browser hook start");
            var harmony = new Harmony("var_browser_hook");
            // P2: 补丁目标被 VaM 升级改名时，绝不能让整个插件在 Awake 里抛异常——
            // 那样连 UI 都出不来，用户只会看到"插件消失了"。逐个装、逐个兜底，
            // 失败的只禁用对应功能，并把名字记进 UnavailableFeatures 供 UI 提示。
            //这里原本还有一次无参 PatchAll()。它会扫整个程序集去找 [HarmonyPatch]，
            //而下面几行已经逐个类型装了；无参那次找不到任何补丁，只会在日志里
            //留下 HarmonyX 的 "Could not find any valid Harmony patches" 噪音。
            SafePatch(harmony, "AtomHook", () => harmony.PatchAll(typeof(AtomHook)));
            SafePatch(harmony, "HubResourcePackageHook", () => harmony.PatchAll(typeof(HubResourcePackageHook)));
            SafePatch(harmony, "SuperControllerHook", () => harmony.PatchAll(typeof(SuperControllerHook)));
            SafePatch(harmony, "PatchAssetLoader", () => harmony.PatchAll(typeof(PatchAssetLoader)));

            //装完统计一下实际挂上的方法数。这个数字是判断“补丁到底有没有生效”的唯一直接证据：
            //如果为 0，说明 Harmony 的补丁特性与运行时的 Harmony 程序集对不上，
            //此时 PluginsAlwaysEnabled / 缩略图缓存这些依赖 hook 的功能都是哑的。
            int patchedCount = 0;
            try
            {
                foreach (MethodBase patchedMethod in harmony.GetPatchedMethods())
                {
                    patchedCount++;
                }
            }
            catch (Exception ex)
            {
                LogUtil.LogWarning("[var browser] could not enumerate patched methods: " + ex.Message);
            }
            if (patchedCount == 0)
            {
                LogUtil.LogError("[var browser] no harmony patches were applied - hook based features are inactive");
            }
            else
            {
                LogUtil.Log("[var browser] harmony patches applied: " + patchedCount);
            }
        }
        /// <summary>装载失败的补丁组名，UI 据此提示"部分功能不可用"。</summary>
        public static readonly List<string> UnavailableFeatures = new List<string>();

        static void SafePatch(Harmony harmony, string label, Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                UnavailableFeatures.Add(label);
                LogUtil.LogError("[var browser] patch group '" + label + "' failed to apply, feature disabled: " + ex.Message);
            }
        }

        // P2: 配置项来自用户手改的 cfg，越界值会让下游直接崩或者跑出荒谬结果
        // （比如 MaxTextureSize 设成 0 会让 GetResizedSize 死循环），这里统一收口。
        static void ClampSettings()
        {
            Settings s = Settings.Instance;
            int codePage = s.CodePage.Value;
            if (codePage != 0 && codePage != 936 && codePage != 932 && codePage != 949 && codePage != 950)
            {
                LogUtil.LogWarning("[var browser] CodePage " + codePage + " is not supported, falling back to 0. Chinese users should set 936.");
                s.CodePage.Value = 0;
            }
            int thumb = s.ThumbnailSize.Value;
            if (thumb < 64) { s.ThumbnailSize.Value = 64; }
            else if (thumb > 1024) { s.ThumbnailSize.Value = 1024; }
            int maxTex = s.MaxTextureSize.Value;
            if (maxTex < 64) { s.MaxTextureSize.Value = 64; }
            else if (maxTex > 4096) { s.MaxTextureSize.Value = 4096; }
            float scale = s.UIScale.Value;
            if (scale < 0.5f) { s.UIScale.Value = 0.5f; }
            else if (scale > 6f) { s.UIScale.Value = 6f; }
            int concurrency = s.DownloadConcurrency.Value;
            if (concurrency < 1) { s.DownloadConcurrency.Value = 1; }
            else if (concurrency > 4) { s.DownloadConcurrency.Value = 4; }
            int scanMode = s.StartupScanMode.Value;
            if (scanMode != 0 && scanMode != 1) { s.StartupScanMode.Value = 0; }
            int abLimit = s.AssetBundleCacheLimitMB.Value;
            if (abLimit < 0) { s.AssetBundleCacheLimitMB.Value = 0; }
            //界面语言只接受 auto/zh/en，写错就回落 auto
            string language = Settings.Instance.Language.Value;
            if (language != "auto" && language != "zh" && language != "en")
            {
                Settings.Instance.Language.Value = "auto";
            }
        }

        void Start()
        {
            //this.gameObject.name = "var_browser";
            var go = new GameObject("var_browser_messager");
            var messager = go.AddComponent<Messager>();
            messager.target = this.gameObject;
            go.AddComponent<CustomAssetLoader>();

            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;

            if (!Directory.Exists("AllPackages"))
            {
                Directory.CreateDirectory("AllPackages");
            }
            MVR.FileManagement.FileManager.RegisterInternalSecureWritePath("AllPackages");


        }
		/// <summary>
		/// 0.18.30: VaM 原生 ImageLoaderThreaded 的缓存 meta 是 .vamcachemeta，之前本插件改成
		/// .vamcache.meta 并删除旧 meta，导致游戏自带 Hub 等原生加载器读不到 meta、缩略图空白。
		/// 这里把旧的 .vamcache.meta 迁移成原生命名，不再删除任何 .vamcachemeta。只跑一次。
		/// 二次修复：原来放在协程里没有执行到（日志无 migrated），改成后台线程直接跑。
		/// 第三次修复：首次 Update 时 CacheManager.singleton 还没建好，GetTextureCacheDir() 返回 null，
		/// 不能用一次失败就永久放弃——dir 为空时留到下一帧重试，拿到目录后才置完成标记。
		/// </summary>
		static int s_TextureMetaMigrated;
		void MigrateTextureMeta()
		{
			if (s_TextureMetaMigrated != 0) return;
			string dir = null;
			try
			{
				dir = MVR.FileManagement.CacheManager.GetTextureCacheDir();
			}
			catch (Exception ex)
			{
				LogUtil.LogWarning("[var browser] texture meta migration failed: " + ex.Message);
				return;
			}
			if (string.IsNullOrEmpty(dir)) return;
			if (Interlocked.Exchange(ref s_TextureMetaMigrated, 1) != 0) return;
			string migrationDir = dir;
			ThreadPool.QueueUserWorkItem(delegate(object state)
			{
				int migrated = 0;
				try
				{
					if (Directory.Exists(migrationDir))
					{
						string[] files = Directory.GetFiles(migrationDir, "*.vamcache", SearchOption.TopDirectoryOnly);
						for (int i = 0; i < files.Length; i++)
						{
							try
							{
								string nativeMeta = files[i] + "meta";
								string legacyMeta = files[i] + ".meta";
								if (!File.Exists(nativeMeta) && File.Exists(legacyMeta))
								{
									File.Copy(legacyMeta, nativeMeta, true);
									migrated++;
								}
							}
							catch (Exception)
							{
							}
						}
					}
				}
				catch (Exception ex)
				{
					LogUtil.LogWarning("[var browser] texture meta migration failed: " + ex.Message);
				}
				if (migrated > 0)
				{
					LogUtil.Log("[var browser] migrated " + migrated + " legacy texture meta files to native name");
				}
			});
		}
        void OnDestroy()
        {
            try
            {
                TagRegistry.Save();//标签频次只在内存里累加，退出时落盘
                if (Settings.Instance != null)
                {
                    // 0.18.26: 保存用户放的位置，而不是被夹回屏幕后的临时位置
                    Settings.Instance.UIPosition.Value = new Vector2((int)m_DesiredPos.x, (int)m_DesiredPos.y);
                    Settings.Instance.MiniMode.Value = MiniMode;
                }
                if (this.Config != null)
                {
                    this.Config.Save();
                }
            }
            catch (Exception ex)
            {
                LogUtil.LogWarning("[var browser] OnDestroy save failed: " + ex.Message);
            }
        }
        //硬重启会进来
        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            LogUtil.LogWarning("OnSceneLoaded " + scene.name + " " + mode.ToString());
            if (mode == LoadSceneMode.Single)
            {
                m_Inited = false;
                m_FileManagerInited = false;
                m_UIInited = false;
                m_HubSettled = false;
                m_UIStartDelay = 0;
                m_UIRetry = 0;
                m_HubRetry = 0;
            }
        }
        void OnEnable()
        {
            MessageKit<string>.addObserver(MessageDef.UpdateLoading, OnPrograss);
            MessageKit.addObserver(MessageDef.DeactivateWorldUI, OnDeactivateWorldUI);
            MessageKit.addObserver(MessageDef.FileManagerInit, OnFileManagerInit);

        }
        void OnDisable()
        {
            MessageKit<string>.removeObserver(MessageDef.UpdateLoading, OnPrograss);
            MessageKit.removeObserver(MessageDef.DeactivateWorldUI, OnDeactivateWorldUI);
            MessageKit.removeObserver(MessageDef.FileManagerInit, OnFileManagerInit);
        }
        void OnFileManagerInit()
        {

        }

        string prograssText = "";
        void OnPrograss(string text)
        {
            prograssText = text;
        }
        void OnDeactivateWorldUI()
        {
            if (m_FileBrowser != null)
            {
                m_FileBrowser.Hide();
            }
            if (m_HubBrowse != null)
            {
                m_HubBrowse.Hide();
            }
        }
        static bool m_Show = true;//liu修改 改成静态外部消息方法调用
        void TickAssetBundleCacheTrim()
        {
            if (!m_AbTrimScheduled)
            {
                return;
            }
            m_AbTrimTimer += Time.unscaledDeltaTime;
            if (m_AbTrimTimer < 60f)
            {
                return;
            }
            m_AbTrimScheduled = false;
            long limit = 0L;
            try
            {
                limit = (long)Settings.Instance.AssetBundleCacheLimitMB.Value * 1024L * 1024L;
            }
            catch
            {
                return;
            }
            if (limit > 0L)
            {
                string abDir = GetAssetBundleCacheDir();
                if (!string.IsNullOrEmpty(abDir))
                {
                    CustomAssetLoader.TrimCacheAsync(abDir, limit);
                    LogUtil.LogVerbose("[var browser] assetbundle cache trim started, limit " + (limit / (1024L * 1024L)) + " MB");
                }
            }
        }
        void Update()
        {
            MigrateTextureMeta();
            TickAssetBundleCacheTrim();
            if (UIKey.TestKeyDown())
            {
                m_Show = !m_Show;
            }
            //快捷键
            if (m_Inited && m_FileBrowser != null)
            {
                if (CustomSceneKey.TestKeyDown())
                {
                    //自定义的不需要安装
                    m_FileBrowser.onlyInstalled = false;
                    ShowFileBrowser("Custom Scene", "json", "Saves/scene", true);
                }
                if (CategorySceneKey.TestKeyDown())
                {
                    ShowFileBrowser("Category Scene", "json", "Saves/scene");
                }
            }

            if (!m_Inited)
            {
                //if (MVR.Hub.HubBrowse.singleton != null)
                {
                    Init();
                    m_Inited = true;
                }
            }
            if (!m_UIInited || !m_HubSettled)
            {
                TryCreateUI();
            }
        }


        bool AutoInstalled = false;
        //进入游戏先处理一下autoinstall的包
        void TryAutoInstall()
        {
            if (AutoInstalled) return;
            bool flag = false;
            AutoInstalled = true;
            foreach (var item in FileEntry.AutoInstallLookup)
            {
                var pkg = FileManager.GetPackage(item);
                if (pkg != null)
                {
                    bool dirty = pkg.InstallSelf();
                    if (dirty) flag = true;
                }
            }
            if (flag)
            {
                MVR.FileManagement.FileManager.Refresh();
                var_browser.FileManager.Refresh();
            }
        }

        // 0.18.23: 启动 60 秒后按上限修剪一次 AssetBundle 缓存
        bool m_AbTrimScheduled;
        float m_AbTrimTimer;

        bool m_Inited = false;
        bool m_UIInited = false;
        void Init()
        {
            m_Inited = true;

            if (m_FileManager == null)
            {
                var child = Tools.AddChild(this.gameObject);
                m_FileManager = child.AddComponent<FileManager>();
                child.AddComponent<var_browser.CustomImageLoaderThreaded>();
                child.AddComponent<var_browser.ImageLoadingMgr>();
                FileManager.RegisterRefreshHandler(() =>
                {
                    m_FileManagerInited = true;
                    TryAutoInstall();
                    VarPackageMgr.singleton.Refresh();
                });
            }

			// v0.17: 清掉 v1 布局的遗留缓存（per-package json + 旧索引），
			// 它们已经没有任何读取方，实测占 67MB / 5870 个文件。失败不影响启动。
			//A3: 这些一次性动作没必要每次切场景都做
			if (!s_LegacyCacheCleanupDone)
			{
				s_LegacyCacheCleanupDone = true;
				int removedCacheFiles = CachePaths.CleanupLegacyPackageCache();
				if (removedCacheFiles > 0)
				{
					LogUtil.Log("[var browser] removed " + removedCacheFiles + " legacy package cache files");
				}
			}
			// 把登记表里的高频标签补进 TagFilter，供"未知标签"过滤判断使用
			TagRegistry.SyncToTagFilter();

			//CreateHubBrowse();
			//CreateFileBrowser();
			VarPackageMgr.singleton.Init();

			//A3: 包集合没变就跳过全量扫描。切场景会重跑 Init，
			//而多数时候用户只是换了个场景，包目录一个文件都没动。
			//额外要求 s_InstalledCount > 0，避免 FileManager 被销毁后列表为空还跳过扫描。
			string fingerprint = ComputePackageFingerprint();
			if (fingerprint != null && fingerprint == s_LastPackageFingerprint && FileManager.s_InstalledCount > 0)
			{
				LogUtil.LogVerbose("[var browser] package set unchanged, skip full refresh");
			}
			else
			{
				s_LastPackageFingerprint = fingerprint;
				// P1: 快速启动模式下第一次扫描只加载已有缓存的包（StartupScanMode=1）。
				// 之后的刷新都不带这个标志，会把剩下的一次性补全。
				FileManager.Refresh(true, false, false, Settings.Instance.StartupScanMode.Value == 1);
			}
			MigrateTextureMeta();
            // 0.18.23: 旧格式 ab 缓存不再命中，后台一次性清掉；60 秒后再按上限修剪一次
            // 0.18.24: 目录必须在主线程解析（GetCacheDir 走 Unity API），后台只负责删文件
            string abCacheDirNow = GetAssetBundleCacheDir();
            if (!string.IsNullOrEmpty(abCacheDirNow))
            {
                CustomAssetLoader.CleanupLegacyCacheAsync(abCacheDirNow);
            }
            m_AbTrimScheduled = true;
            m_AbTrimTimer = 0f;
        }
        static bool s_LegacyCacheCleanupDone;
        static string s_LastPackageFingerprint;

        // 0.18.28: 指纹用所有 .var 的「相对路径 + 大小 + mtime(UTC)」算 FNV-1a 哈希。
        // 原来只看顶层目录 mtime + 数量：子目录里修改/替换包时顶层 mtime 不变、数量不变，
        // 指纹不变，切场景就会跳过全量扫描，包更新不生效。
        static string ComputePackageFingerprint()
        {
            try
            {
                string cwd = Directory.GetCurrentDirectory();
                string[] dirs = new string[] { "AddonPackages", "AllPackages" };
                int count = 0;
                long hash = 1469598103934665603L;
                for (int i = 0; i < dirs.Length; i++)
                {
                    string dir = Path.Combine(cwd, dirs[i]);
                    if (!Directory.Exists(dir)) continue;
                    string[] files = Directory.GetFiles(dir, "*.var", SearchOption.AllDirectories);
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                    for (int j = 0; j < files.Length; j++)
                    {
                        FileInfo fi = new FileInfo(files[j]);
                        string token = files[j].Substring(cwd.Length + 1) + "|" + fi.Length + "|" + fi.LastWriteTimeUtc.Ticks;
                        for (int k = 0; k < token.Length; k++)
                        {
                            hash ^= token[k];
                            hash *= 1099511628211L;
                        }
                        count++;
                    }
                }
                return count + ":" + hash.ToString("X16");
            }
            catch (Exception ex)
            {
                LogUtil.LogWarning("[var browser] package fingerprint failed: " + ex.Message);
                return null;
            }
        }

        bool TryCreateFileBrowser()
        {
            if (m_FileBrowser != null) return true;
            GameObject newgo = null;
            try
            {
                var go = SuperController.singleton.fileBrowserWorldUI.gameObject;
                if (go == null || go.transform.parent == null) return false;

                newgo = Instantiate(go);
                newgo.transform.SetParent(go.transform.parent, false);
                newgo.SetActive(true);

                var browser = newgo.GetComponent<uFileBrowser.FileBrowser>();
                if (browser == null)
                {
                    throw new Exception("fileBrowserWorldUI has no uFileBrowser.FileBrowser component");
                }
                m_FileBrowser = newgo.AddComponent<FileBrowser>();
                m_FileBrowser.InitUI(browser);
                Component.DestroyImmediate(browser);

                PoolManager mgr = newgo.AddComponent<PoolManager>();
                mgr.root = m_FileBrowser.fileContent;
                return true;
            }
            catch (Exception ex)
            {
                if (m_UIRetry < 3) LogUtil.LogError("[var browser] create file browser failed: " + ex.Message);
                m_FileBrowser = null;
                if (newgo != null) DestroyImmediate(newgo);
                return false;
            }
        }

        // A: 界面创建不再等扫描完成。原来 m_FileManagerInited 只在扫描结束时置位，
        // 导致开局十几秒里既没有主窗口也没有 Hub 面板。现在只等场景预制体就绪，
        // 列表可以先显示已扫到的部分；扫描结束时 FileManager.lastPackageRefreshTime
        // 会更新，FileBrowser 自己就会重建一次列表，不需要额外通知。
        int m_UIStartDelay;
        int m_UIRetry;
        int m_HubRetry;
        bool m_HubSettled;

        void TryCreateUI()
        {
            // 先把界面创建推迟两帧，避免和 Init 里启动的扫描挤在同一帧
            if (m_UIStartDelay < 2)
            {
                m_UIStartDelay++;
                return;
            }

            if (!m_UIInited)
            {
                if (SuperController.singleton == null || SuperController.singleton.fileBrowserWorldUI == null)
                {
                    return; // 场景还没准备好，下一帧再看
                }
                if (!TryCreateFileBrowser())
                {
                    m_UIRetry++;
                    if (m_UIRetry == 1)
                    {
                        LogUtil.LogWarning("[var browser] file browser UI not ready, will retry");
                    }
                    if (m_UIRetry >= 600)
                    {
                        LogUtil.LogError("[var browser] give up creating file browser UI after 600 attempts");
                        m_UIInited = true; // 停止每帧重试
                    }
                    return;
                }
                m_UIInited = true;
                LogUtil.Log("[var browser] file browser UI created at " + Time.realtimeSinceStartup.ToString("0.00") + "s (package scan still running)");
            }

            if (!m_HubSettled)
            {
                if (MVR.Hub.HubBrowse.singleton == null)
                {
                    m_HubRetry++;
                    if (m_HubRetry >= 600)
                    {
                        m_HubSettled = true;
                        LogUtil.Log("[var browser] hub prefabs unavailable, hub panel disabled for this scene");
                    }
                    return;
                }
                // HubBrowsePanel 可能比 singleton 晚一帧出现；Tools.GetChild 是全场景 BFS，
                // 不便宜，所以 15 帧才探一次，最多探 40 次（约 10 秒）。
                if (Time.frameCount % 15 != 0) return;
                if (TryCreateHubBrowse())
                {
                    m_HubSettled = true;
                }
                else
                {
                    m_HubRetry++;
                    if (m_HubRetry >= 40)
                    {
                        m_HubSettled = true;
                        LogUtil.LogError("[var browser] give up creating hub panel after 40 attempts");
                    }
                }
            }
        }

        bool TryCreateHubBrowse()
        {
            if (m_HubBrowse != null) return true;
            try
            {
                if (SuperController.singleton == null) return false;
                Transform panel = Tools.GetChild(SuperController.singleton.transform, "HubBrowsePanel");
                if (panel == null) return false; // Hub 面板还没建好，下一帧再来
                CreateHubBrowse();
                return m_HubBrowse != null;
            }
            catch (Exception ex)
            {
                if (m_HubRetry < 3) LogUtil.LogError("[var browser] create hub panel failed: " + ex.Message);
                if (m_HubBrowse != null)
                {
                    Destroy(m_HubBrowse.gameObject);
                    m_HubBrowse = null;
                }
                return false;
            }
        }

        bool m_FileManagerInited = false;
        HubBrowse m_HubBrowse;
        FileManager m_FileManager;
        FileBrowser m_FileBrowser;
	
        void CreateHubBrowse()
        {
            LogUtil.LogWarning("var browser CreateHubBrowse");
            if (m_HubBrowse == null)
            {

                var child = Tools.AddChild(this.gameObject);
                child.name = "VarBrowser_HubBrowse";
                m_HubBrowse = child.AddComponent<HubBrowse>();

                {
                    RectTransform newInst = GameObject.Instantiate(MVR.Hub.HubBrowse.singleton.itemPrefab);
                    var ui = newInst.GetComponent<MVR.Hub.HubResourceItemUI>();
                    var newCmp = newInst.gameObject.AddComponent<HubResourceItemUI>();
                    newCmp.Init(ui);
                    Component.DestroyImmediate(ui);

                    m_HubBrowse.itemPrefab = newInst;
                }

                {
                    RectTransform newInst = GameObject.Instantiate(MVR.Hub.HubBrowse.singleton.resourceDetailPrefab);
                    var ui = newInst.GetComponent<MVR.Hub.HubResourceItemDetailUI>();
                    var newCmp = newInst.gameObject.AddComponent<HubResourceItemDetailUI>();
                    newCmp.Init(ui);
                    Component.DestroyImmediate(ui);

                    m_HubBrowse.resourceDetailPrefab = newInst;
                }

                {
                    RectTransform newInst = GameObject.Instantiate(MVR.Hub.HubBrowse.singleton.packageDownloadPrefab);
                    var ui = newInst.GetComponent<MVR.Hub.HubResourcePackageUI>();
                    var newCmp = newInst.gameObject.AddComponent<HubResourcePackageUI>();
                    newCmp.Init(ui);
                    Component.DestroyImmediate(ui);

                    m_HubBrowse.packageDownloadPrefab = newInst;
                }
                {
                    RectTransform newInst = GameObject.Instantiate(MVR.Hub.HubBrowse.singleton.creatorSupportButtonPrefab);
                    var ui = newInst.GetComponent<MVR.Hub.HubResourceCreatorSupportUI>();
                    var newCmp = newInst.gameObject.AddComponent<HubResourceCreatorSupportUI>();
                    newCmp.Init(ui);
                    Component.DestroyImmediate(ui);
                    m_HubBrowse.creatorSupportButtonPrefab = newInst;
                }
            }

            Transform tf = Tools.GetChild(SuperController.singleton.transform, "HubBrowsePanel");

            GameObject newgo = Instantiate(tf.gameObject);
            newgo.transform.SetParent(tf.parent, false);

            newgo.SetActive(true);

            m_HubBrowse.SetUI(newgo.transform);
            m_HubBrowse.InitUI();
            m_HubBrowse.HubEnabled = true;
            m_HubBrowse.WebBrowserEnabled = true;
            //关闭按钮

            var close = Tools.GetChild(newgo.transform, "CloseButton");
            if (close != null)
            {
                var closeButton = close.GetComponent<Button>();
                //var closeButton = newgo.transform.Find("LeftBar/CloseButton").GetComponent<Button>();
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(() =>
                {
                    m_HubBrowse.Hide();
                });
            }
            //不显示包管理器
            var openPackageButton = Tools.GetChild(newgo.transform, "OpenPackageManager");
            //var openPackageButton = newgo.transform.Find("LeftBar/OpenPackageManager").GetComponent<Button>();
            if (openPackageButton != null)
                openPackageButton.gameObject.SetActive(false);
            else
            {
                LogUtil.LogError("HubBrowse no OpenPackageManager");
            }
            newgo.SetActive(false);
        }
		//v0.17(#10-2): 浏览器/Hub 面板打开时先把它背后那层"欢迎/开始界面"收起来，
		//否则两个窗口叠在一起，点选资源时容易误点到背后的按钮。关面板时再放回去。
		static readonly List<GameObject> m_HiddenStartScreen = new List<GameObject>();
		static bool m_StartScreenScanned;

		public static void HideStartScreenUI()
		{
			try
			{
				GameObject[] roots = SceneManager.GetActiveScene().GetRootGameObjects();
				for (int i = 0; i < roots.Length; i++)
				{
					GameObject go = roots[i];
					if (go == null || !go.activeSelf) continue;
					string name = go.name.ToLowerInvariant();
					if (name.Contains("startscreen") || name.Contains("welcome"))
					{
						go.SetActive(false);
						m_HiddenStartScreen.Add(go);
					}
				}
				if (!m_StartScreenScanned)
				{
					m_StartScreenScanned = true;
					if (m_HiddenStartScreen.Count == 0)
					{
						//没命中就把它列出来（只在详细日志下打），方便后续按真实名字补规则
						var names = new List<string>();
						for (int j = 0; j < roots.Length; j++)
						{
							if (roots[j] != null) names.Add(roots[j].name);
						}
						LogUtil.LogVerbose("[var browser] no start screen object matched; roots: " + string.Join(", ", names.ToArray()));
					}
				}
			}
			catch (Exception ex)
			{
				LogUtil.LogWarning("[var browser] hide start screen failed: " + ex.Message);
			}
		}

		public static void RestoreStartScreenUI()
		{
			for (int i = 0; i < m_HiddenStartScreen.Count; i++)
			{
				GameObject go = m_HiddenStartScreen[i];
				if (go != null) go.SetActive(true);
			}
			m_HiddenStartScreen.Clear();
		}

        private void DragWnd(int windowsid)
        {
            //v0.18.25: 标题栏拖动改到 OnGUI 开头自己处理（HandleWindowDrag）。
            //原来这里是 GUI.DragWindow(new Rect(0, 0, m_Rect.width, 20))：
            //它拿屏幕像素的鼠标 delta 去推未缩放的窗口矩形，缩放后拖动速度和鼠标对不上；
            //而且在窗口函数里改位置晚于本帧的缩放矩阵，拖动时画面会抖。

            GUILayout.BeginHorizontal();
            //v0.17(#10-3): 缩放控件挪到最左边并固定宽度。
            //原来是 [状态文本][+][-]，包数或进度一变长就把 +/- 顶开，
            //用户看到的"缩放+- 前面数字错位"就是这个。文本改到后面，长了自然右移。
            //v0.18.25: 已经顶到“屏幕装得下的最大倍率”时禁用 +，免得点了没反应还不知道为什么
            GUI.enabled = DisplayScale < MaxUserScale - 0.05f;
            if (GUILayout.Button("+", GUILayout.Width(20)))
            {
                if (MiniMode)
                {
                    m_UIScale = 1;
                    MiniMode = false;
                    //m_Rect.height = 450;
                }
                else
                {
                    //上限不再是写死的 3x，而是“当前窗口尺寸下屏幕能完整容下的最大倍率”：
                    //再放大就必然要把窗口顶到屏幕外，没有意义。
                    //v0.18.26: 这里比的是“相对默认大小”的用户倍率，不是绝对像素倍率
                    float cap = MaxUserScale;
                    if (m_UIScale < cap)
                    {
                        m_UIScale = Mathf.Min(m_UIScale + 0.2f, cap);
                    }
                }
                Settings.Instance.UIScale.Value = m_UIScale;
                RestrcitUIRect();
            }
            GUI.enabled = true;
            //固定宽度显示当前倍率，避免浮点累积导致显示跳变；显示的是实际生效的倍率
            GUILayout.Label(string.Format("{0:0.0}x", DisplayScale), GUILayout.Width(40));
            if (GUILayout.Button("-", GUILayout.Width(20)))
            {
                //从“看得见的倍率”往下减：内容变多把倍率压过时，第一下也照样有反应
                m_UIScale = DisplayScale - 0.2f;
                if (m_UIScale < 1)
                {
                    MiniMode = true;
                    m_Rect.height = 50;
                }
                m_UIScale = Mathf.Max(m_UIScale, 1);

                Settings.Instance.UIScale.Value = m_UIScale;
                RestrcitUIRect();
            }
            GUILayout.Label(string.Format("<color=#00FF00><b>{0}</b></color> {1}", FileManager.s_InstalledCount, prograssText));
            GUILayout.EndHorizontal();
            //工程侧: 补丁降级后把受影响的功能列出来，避免用户以为功能坏了却查不到原因
            if (!MiniMode && UnavailableFeatures != null && UnavailableFeatures.Count > 0)
            {
                GUILayout.Label(string.Format(UiText.T("<color=#FFAA00>Some features unavailable: {0} (see BepInEx log)</color>", "<color=#FFAA00>部分功能不可用: {0}（详见 BepInEx 日志）</color>"), string.Join(", ", UnavailableFeatures.ToArray())));
            }
            if (MiniMode)
            {
                GUILayout.BeginHorizontal();
                GUI.enabled = m_FileBrowser != null;
                if (GUILayout.Button(UiText.T("1.Scene", "1.场景")))
                {
                    //自定义的不需要安装
                    m_FileBrowser.onlyInstalled = false;
                    ShowFileBrowser("Custom Scene", "json", "Saves/scene", true);
                }
                if (GUILayout.Button(UiText.T("2.Scene", "2.场景")))
                {
                    ShowFileBrowser("Category Scene", "json", "Saves/scene");
                }
                GUILayout.EndHorizontal();

                return;
            }

            GUILayout.Label(string.Format(UiText.T("Show/Hide:{0}", "显示/隐藏:{0}"), UIKey.keyPattern));
            // A: 界面已出但扫描还在跑时给一句提示，按钮要等扫描完成才显示
            if (m_UIInited && !m_FileManagerInited)
            {
                GUILayout.Label(UiText.T("Scanning packages...", "正在扫描包…"));
            }

            if (m_FileManagerInited && m_UIInited)
            {
                if (m_FileBrowser != null && m_FileBrowser.window.activeSelf)
                    GUI.enabled = false;

                {
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button(UiText.T("Refresh", "刷新")))
                    {
                        Refresh();
                    }
                    if (GUILayout.Button(UiText.T("GC", "清理内存")))
                    {
                        //MethodInfo onDestroyMethod = typeof(ImageLoaderThreaded).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        //onDestroyMethod.Invoke(ImageLoaderThreaded.singleton, new object[0] { });
                        //CustomImageLoaderThreaded.singleton.OnDestroy();
                        DAZMorphMgr.singleton.cache.Clear();
                        ImageLoadingMgr.singleton.ClearCache();

                        GC.Collect();
                        Resources.UnloadUnusedAssets();
                    }
                    GUILayout.EndHorizontal();
                    Settings.Instance.ReduceTextureSize.Value = GUILayout.Toggle(Settings.Instance.ReduceTextureSize.Value, UiText.T("Reduce Texture Size", "缩小纹理尺寸"));

                    //if (GUILayout.Button("HeapDump"))
                    //{
                    //    //UnityHeapDump.Create();
                    //    new UnityHeapCrawler.HeapSnapshotCollector().Start();
                    //}
                    if (GUILayout.Button(UiText.T("Remove Invalid Vars", "清理无效包")))
                    {
                        RemoveInvalidVars();
                    }
                    Color color = GUI.contentColor;
                    GUI.contentColor = Color.red;
                    if (GUILayout.Button(UiText.T("Remove Old Version", "清理旧版本")))
                    {
                        RemoveOldVersion();
                    }
                    GUI.contentColor = color;

                    if (GUILayout.Button(UiText.T("Uninstall All", "全部卸载")))
                    {
                        UninstallAll();
                    }
                    if (GUILayout.Button(UiText.T("Hub Browse", "Hub 浏览")))
                    {
                        OpenHubBrowse();
                    }
                }
                GUI.enabled = true;

                GUILayout.Label(UiText.T("Custom", "自定义"));
                if (GUILayout.Button(string.Format(UiText.T("Scene({0})", "场景({0})"), CustomSceneKey.keyPattern, GUILayout.MaxWidth(150))))
                {
                    OpenCustomScene();
                }
                if (GUILayout.Button(UiText.T("Saved Person", "已存人物")))
                {
                    OpenCustomSavedPerson();
                }
                if (GUILayout.Button(UiText.T("Person Preset", "人物预设")))
                {
                    OpenPersonPreset();
                }
                GUILayout.Label(UiText.T("Category", "分类"));
                if (GUILayout.Button(string.Format(UiText.T("Scene({0})", "场景({0})"), CategorySceneKey.keyPattern, GUILayout.MaxWidth(150))))
                {
                    OpenCategoryScene();
                }
                GUILayout.BeginHorizontal();

                if (GUILayout.Button(UiText.T("Clothing", "服装"), GUILayout.Width(75)))
                {
                    OpenCategoryClothing();
                }
                if (GUILayout.Button(UiText.T("Hair", "头发"), GUILayout.Width(75)))
                {
                    OpenCategoryHair();
                }
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(UiText.T("Pose", "姿势"), GUILayout.Width(75)))
                {
                    OpenCategoryPose();
                }
                GUILayout.Space(80);
                GUILayout.EndHorizontal();
                //GUILayout.Label("Plugin");
                //if (GUILayout.Button("Plugin"))
                //{
                //    ShowFileBrowser("Select Plugins To Install", "cs", "Custom/Scripts",false, false);
                //}
                GUILayout.Label(UiText.T("Preset", "预设"));
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(UiText.T("Person", "人物"), GUILayout.Width(75)))
                {
                    OpenPresetPerson();
                }
                if (GUILayout.Button(UiText.T("Clothing", "服装"), GUILayout.Width(75)))
                {
                    OpenPresetClothing();
                }
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                if (GUILayout.Button(UiText.T("Hair", "头发"), GUILayout.Width(75)))
                {
                    OpenPresetHair();
                }
                if (GUILayout.Button(UiText.T("Other", "其他"), GUILayout.Width(75)))
                {
                    OpenPresetOther();
                }
                GUILayout.EndHorizontal();

                GUILayout.Label(UiText.T("Misc", "杂项"));
                if (GUILayout.Button(UiText.T("AssetBundle", "资源包")))
                {
                    OpenMiscCUA();
                }
                if (GUILayout.Button(UiText.T("All", "全部")))
                {
                    OpenMiscAll();
                }
            }
        }
        void ShowFileBrowser(string title, string fileFormat, string path, bool inGame = false, bool selectOnClick = true)
        {
            SuperController.singleton.ActivateWorldUI();
            //隐藏hub browse
            m_HubBrowse.Hide();

            m_FileBrowser.Hide();

            m_FileBrowser.SetTextEntry(false);
            m_FileBrowser.keepOpen = true;
            m_FileBrowser.hideExtension = true;
            m_FileBrowser.SetTitle("<color=green>" + title + "</color>");
            m_FileBrowser.selectOnClick = selectOnClick;

            m_FileBrowser.Show(fileFormat, path, LoadFromSceneWorldDialog, true, inGame);
            HideStartScreenUI();

            //刷新一下favorite和autoinstall的状态
            MessageKit.post(MessageDef.FileManagerRefresh);
        }
        void OnGUI()
        {
            if (!m_Show)
                return;

            //v0.18.25: 标题栏拖动放到改 GUI.matrix 之前处理。这时既没有缩放矩阵也没有 Clip，
            //Event.current 里的坐标就是屏幕像素，和 m_Rect 的位置是同一套坐标（见 HandleWindowDrag）。
            bool showWindow = m_Inited
                && (m_FileBrowser == null || !m_FileBrowser.window.activeSelf);
            if (showWindow)
            {
                HandleWindowDrag();
            }
            else
            {
                //窗口被预览界面挡住时不再收拖动，避免“按住拖到一半被隐藏，松开后还接着拖”
                m_DragArmed = false;
            }

            var pre = GUI.matrix;
            //v0.18: IMGUI 默认字体（Arial）没有中日韩字形，中文模式下会显示成方块。
            //这里临时换上系统自带的中文字体，画完立刻还原，避免影响游戏自己的 IMGUI。
            Font preFont = GUI.skin.font;
            if (UiText.Chinese)
            {
                Font uiFont = GetUIFont();
                if (uiFont != null)
                {
                    GUI.skin.font = uiFont;
                }
            }

            if (m_Inited)
            {
                //if (m_IsMin)
                //{
                //    m_Rect = GUILayout.Window(0, m_Rect, DragWnd, "dragable area");
                //}
                //else
                //打开预览界面的时候不显示这个界面
                if (showWindow)
                {
                    //v0.18.25: 先夹位置再算矩阵。缩放矩阵的平移量取决于本帧最终的 m_Rect，
                    //顺序反了就会用上一帧的位置画本帧的窗口，跟手感和抖动都会出问题。
                    RestrcitUIRect();
                    ApplyUIScale();
                    m_Rect = GUILayout.Window(0, m_Rect, DragWnd, UiText.T("dragable area", "var browser（可拖动）"));

                }
            }
            else
            {
                //首次扫描期间界面还没建好，这里至少把进度显示出来，
                //否则用户面对的就是一个静止的“正在启动”，不知道卡住了还是在干活
                //这段提示画在 (0,0)，沿用“绕屏幕左上角缩放”的矩阵，和旧行为一致
                GUI.matrix = Matrix4x4.TRS(new Vector3(0, 0, 0), Quaternion.identity, new Vector3(UIScale, UIScale, 1));
                string waitText = string.IsNullOrEmpty(prograssText)
                    ? UiText.T("var browser is starting...", "var browser 正在启动…")
                    : string.Format(UiText.T("var browser is scanning packages {0}", "var browser 正在扫描包 {0}"), prograssText);
                GUI.Box(new Rect(0, 0, 300, 30), waitText);
            }

            GUI.skin.font = preFont;
            GUI.matrix = pre;
        }

        /// <summary>
        /// v0.18.25: 屏幕能完整容下当前窗口的最大倍率（绝对像素倍率）。
        /// 窗口的逻辑尺寸不随倍率变化，所以这个上限可以直接算出来：
        /// 再放大一档，窗口就必然超出屏幕，那"永远不超出屏幕"就无从谈起了。
        /// v0.18.26: 硬上限从 3x 放宽到 6x —— 有了分辨率基准后，4K 的默认尺寸本身就是 2x，
        /// 3x 的硬顶会让高分辨率下“相对能放大几倍”反而变小。现在真正起作用的
        /// 基本只剩“装得下屏幕”这一条，各分辨率下的相对缩放范围都是同一个值。
        /// </summary>
        float MaxFittingScale()
        {
            float cap = 6f;
            if (m_Rect.width > 1f)
            {
                cap = Mathf.Min(cap, Screen.width / m_Rect.width);
            }
            if (m_Rect.height > 1f)
            {
                cap = Mathf.Min(cap, Screen.height / m_Rect.height);
            }
            return Mathf.Clamp(cap, 1f, 6f);
        }

        /// <summary>
        /// v0.18.26: 相对 1920x1080 的基准倍率。
        /// IMGUI 的坐标是像素，而窗口尺寸是按 1080p 手调的：4K 下同样的像素只占半屏，
        /// 所以“1 倍”在高分辨率下会显得特别小。这里按屏幕尺寸等比放大，
        /// 让 1 倍在任何分辨率下看起来都差不多大。
        /// 取宽、高两个比例里小的那个（超宽屏不会被过度放大），且只放大不缩小，
        /// 免得 720p 这类小窗口把界面缩到看不清。
        /// </summary>
        float ResScale
        {
            get
            {
                if (Settings.Instance.ScaleWithResolution == null
                    || !Settings.Instance.ScaleWithResolution.Value)
                {
                    return 1f;
                }
                float byWidth = Screen.width / 1920f;
                float byHeight = Screen.height / 1080f;
                return Mathf.Clamp(Mathf.Min(byWidth, byHeight), 1f, 3f);
            }
        }

        /// <summary>
        /// v0.18.26: 用户倍率的可用上限。
        /// 用户调的是“相对默认大小”的倍率，屏幕装得下的是绝对像素倍率，
        /// 所以要除以分辨率基准换算一下；再保证至少能到 1 倍（默认大小永远可用）。
        /// </summary>
        float MaxUserScale
        {
            get { return Mathf.Max(1f, MaxFittingScale() / ResScale); }
        }

        /// <summary>
        /// v0.18.26: 实际生效的像素倍率 = 用户倍率 × 分辨率基准，再受“屏幕装得下”约束。
        /// 这样"窗口永远完整留在屏幕内"在任何一帧都成立。
        /// </summary>
        float UIScale
        {
            get { return Mathf.Min(m_UIScale * ResScale, MaxFittingScale()); }
        }

        /// <summary>
        /// v0.18.26: 界面上显示的倍率 —— 相对当前分辨率默认大小的倍率，1.0 就是“默认大小”。
        /// 这也正是配置里存的值，和按钮每一步 0.2 的刻度对得上。
        /// </summary>
        float DisplayScale
        {
            get { return UIScale / ResScale; }
        }

        /// <summary>
        /// v0.18.25: 整体缩放。
        /// 旧写法是 TRS(Vector3.zero, ...)，等于以“屏幕左上角”为支点放大：
        /// 窗口逻辑坐标 (x,y) 会被画到 (x*scale, y*scale)，所以一按 +/- 窗口就整块往右下/左上跳
        /// （1.2x 时原来在 (300,100) 的窗口会画到 (360,120)）。
        /// 这里把平移量取成 pos*(1-scale)，让 (x,y) 仍然映射回屏幕 (x,y)：
        /// 效果是“左上角钉死、只往右下变大”；scale==1 时矩阵恰好是单位矩阵，与旧行为完全一致。
        /// </summary>
        void ApplyUIScale()
        {
            float scale = UIScale;
            GUI.matrix = Matrix4x4.TRS(
                new Vector3(m_Rect.x * (1f - scale), m_Rect.y * (1f - scale), 0f),
                Quaternion.identity,
                new Vector3(scale, scale, 1f));
        }

        //标题栏拖动状态。m_Rect.x/y 是屏幕像素，下面这些坐标也全部用屏幕像素。
        bool m_DragArmed;
        bool m_DragMoved;
        Vector2 m_DragStart;
        Vector2 m_DragOrigin;

        /// <summary>
        /// v0.18.25: 自己处理标题栏拖动，不再用 GUI.DragWindow。
        /// 1) DragWindow 是拿鼠标的“屏幕像素 delta”去推未缩放的窗口矩形，缩放后拖动速度和鼠标对不上；
        /// 2) 它在窗口函数里改位置，而这一帧的缩放矩阵是按窗口位置提前算好的，
        ///    拖动过程中窗口会先冲出去再回弹。
        /// 放到 OnGUI 开头做就没有这两个问题：单位矩阵、无 Clip，事件坐标就是屏幕像素。
        /// </summary>
        void HandleWindowDrag()
        {
            Event e = Event.current;
            if (e == null)
            {
                return;
            }
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                //标题栏在屏幕上就是 (x, y) 起、宽高各乘倍率的一块
                float scale = UIScale;
                Rect titleBar = new Rect(m_Rect.x, m_Rect.y, m_Rect.width * scale, 20f * scale);
                m_DragArmed = titleBar.Contains(e.mousePosition);
                m_DragMoved = false;
                m_DragStart = e.mousePosition;
                m_DragOrigin = new Vector2(m_Rect.x, m_Rect.y);
                return;
            }
            if (!m_DragArmed)
            {
                return;
            }
            if (e.type == EventType.MouseUp)
            {
                m_DragArmed = false;
                m_DragMoved = false;
                return;
            }
            if (e.type != EventType.MouseDrag || e.button != 0)
            {
                return;
            }

            //位移超过 3px 才算拖动：点 +/- 时手抖一下不该把窗口带跑
            Vector2 offset = e.mousePosition - m_DragStart;
            if (!m_DragMoved)
            {
                if (offset.sqrMagnitude < 9f)
                {
                    return;
                }
                m_DragMoved = true;
            }

            float maxX, maxY;
            GetWindowPosLimits(out maxX, out maxY);
            Vector2 want = m_DragOrigin + offset;
            //拖动时同样不允许拖出屏幕
            m_DesiredPos = new Vector2(Mathf.Clamp(want.x, 0f, maxX), Mathf.Clamp(want.y, 0f, maxY));
            m_Rect.x = m_DesiredPos.x;
            m_Rect.y = m_DesiredPos.y;
            //贴边后把参考点跟着挪，往回拖的第一下就能立刻跟手
            m_DragOrigin = m_DesiredPos - offset;
        }

        static Font m_UIFont;
        static bool m_UIFontTried;

        /// <summary>
        /// 取一个含中文字形的系统字体。找不到就返回 null，退回默认字体（方块但仍可操作）。
        /// 只在第一次调用时尝试，避免每帧都去枚举系统字体。
        /// </summary>
        static Font GetUIFont()
        {
            if (m_UIFontTried)
            {
                return m_UIFont;
            }
            m_UIFontTried = true;
            string[] candidates = new string[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "SimSun", "Arial Unicode MS" };
            for (int i = 0; i < candidates.Length; i++)
            {
                try
                {
                    Font font = Font.CreateDynamicFontFromOSFont(candidates[i], 14);
                    if (font != null)
                    {
                        m_UIFont = font;
                        LogUtil.LogVerbose("[var browser] using UI font: " + candidates[i]);
                        return m_UIFont;
                    }
                }
                catch (Exception ex)
                {
                    LogUtil.LogVerbose("[var browser] font " + candidates[i] + " unavailable: " + ex.Message);
                }
            }
            LogUtil.LogWarning("[var browser] no CJK font found, UI text may show as boxes");
            return null;
        }
        /// <summary>
        /// v0.18.25: 窗口左上角在屏幕上允许的范围 —— 让整块窗口都留在屏幕内。
        /// 窗口尺寸是“未缩放尺寸 × 倍率”，所以上限是 Screen - 尺寸*倍率。
        /// 只有屏幕本身就装不下（倍率被 MaxFittingScale 压到 1x 仍然超大）时结果才会是 0。
        /// </summary>
        void GetWindowPosLimits(out float maxX, out float maxY)
        {
            float scale = UIScale;
            maxX = Mathf.Max(0f, Screen.width - m_Rect.width * scale);
            maxY = Mathf.Max(0f, Screen.height - m_Rect.height * scale);
        }

        /// <summary>
        /// v0.18.25: 把窗口夹进屏幕，保证整块窗口都在可见范围内。
        /// 位置来源是 m_DesiredPos（用户放的位置），不是上一帧画出来的位置：
        /// 放大到装不下时窗口只是“临时”被推回来，缩小回去还能回到用户放的地方，不会累积漂移
        /// —— 旧逻辑直接改写 m_Rect 且只往小里改，点几次 +/- 就再也回不到原位，还会被存进配置。
        /// </summary>
        void RestrcitUIRect()
        {
            float maxX, maxY;
            GetWindowPosLimits(out maxX, out maxY);

            m_Rect.x = Mathf.Clamp(m_DesiredPos.x, 0f, maxX);
            m_Rect.y = Mathf.Clamp(m_DesiredPos.y, 0f, maxY);
        }
        //点击预览界面item之后的回调
        protected void LoadFromSceneWorldDialog(string saveName)
        {
            LogUtil.LogWarning("LoadFromSceneWorldDialog " + saveName);

            //Debug.Log("FileExists " + MVR.FileManagement.FileManager.FileExists(saveName));
            //Debug.Log("onStartScene " + Traverse.Create(SuperController.singleton).Field("onStartScene").GetValue());
            //Traverse.Create(SuperController.singleton).Method("LoadInternal", 
            //    new Type[3] {typeof(string),typeof(bool),typeof(bool) }, 
            //    new object[3] { saveName,false,false });

            MethodInfo loadInternalMethod = typeof(SuperController).GetMethod("LoadInternal", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            loadInternalMethod.Invoke(SuperController.singleton, new object[3] { saveName, false, false });

            //加载场景的时候把界面隐藏掉
            if (m_FileBrowser != null)
            {
                m_FileBrowser.Hide();
            }
            if (m_HubBrowse != null)
            {
                m_HubBrowse.Hide();
            }
        }

        MVRPluginManager m_MVRPluginManager;
        public void InitDynamicPrefab()
        {
            m_MVRPluginManager = SuperController.singleton.transform.Find("ScenePluginManager").GetComponent<MVRPluginManager>();
            //m_MVRPluginManager.configurableFilterablePopupPrefab

        }
    }
}
