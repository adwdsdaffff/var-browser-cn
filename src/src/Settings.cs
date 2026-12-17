using BepInEx.Configuration;
using System;
using UnityEngine;
namespace var_browser
{
    class Settings
    {
        private static Settings instance;
        public static Settings Instance
        {
            get
            {
                if (instance == null) instance = new Settings();
                return instance;
            }
        }

        public ConfigEntry<string> UIKey;
        public ConfigEntry<string> CustomSceneKey;
        public ConfigEntry<string> CategorySceneKey;
        public ConfigEntry<float> UIScale;
        // 0.18.26: 界面尺寸跟随屏幕分辨率（以 1920x1080 为基准等比放大，只放大不缩小）
        // 默认改为 false：界面保持原来的固定像素大小，不随分辨率变大（高分辨率下想放大可手动改 true）。
        public ConfigEntry<bool> ScaleWithResolution;
        public ConfigEntry<Vector2> UIPosition;
        public ConfigEntry<bool> MiniMode;
        public ConfigEntry<bool> PluginsAlwaysEnabled;
        public ConfigEntry<int> CodePage;
        public ConfigEntry<bool> ReduceTextureSize;
        public ConfigEntry<bool> CacheAssetBundle;
        // 0.18.23: AssetBundle 缓存上限（MB），0 = 不限制
        public ConfigEntry<int> AssetBundleCacheLimitMB;
        public ConfigEntry<int> ThumbnailSize;
        public ConfigEntry<int> MaxTextureSize;
        public ConfigEntry<bool> isVAMCacheDir;
        // P1: 打开后恢复全部调试日志（热路径日志默认静默）
        public ConfigEntry<bool> VerboseLog;
		public ConfigEntry<string> Language;
        // P1: Hub 大包下载并发数（1 = 完全串行，保持 0.15 的行为）
        public ConfigEntry<int> DownloadConcurrency;
        // P1: 启动扫描策略。0 = 完整扫描（0.15 的行为）；1 = 快速启动，只加载已有缓存的包
        public ConfigEntry<int> StartupScanMode;
        
        internal static void Init(ConfigFile config)
        {
            Instance.Load(config);
        }
        private void Load(ConfigFile config)
        {
            UIKey = config.Bind<string>("UI", "UIKey", "Ctrl+Shift+V", "Shortcut key for Show/Hide Var Browser.");
            CustomSceneKey = config.Bind<string>("UI", "CustomSceneKey", "Ctrl+Shift+Alpha1", "Shortcut key for open Custom Scene.");
            CategorySceneKey = config.Bind<string>("UI", "CategorySceneKey", "Ctrl+Shift+Alpha2", "Shortcut key for open Category Scene.");
            UIScale = config.Bind<float>("UI", "Scale", 1, "Set UI Scale.");
            // 0.18.26: IMGUI 的坐标是像素，窗口尺寸是按 1080p 调的；4K 下同样的像素只占半屏。
            // 打开后按屏幕尺寸把界面等比放大（只放大不缩小），Scale 变成相对这个基准的倍率。
            ScaleWithResolution = config.Bind<bool>("UI", "ScaleWithResolution", false, "Scale UI with screen resolution (1920x1080 reference). Scale becomes a multiplier on top of it. Default false = keep the original fixed pixel size.");
            UIPosition = config.Bind<Vector2>("UI", "Position", Vector2.zero, "Set UI Position.");
            MiniMode = config.Bind<bool>("UI", "MiniMode", false, "Set Mini Mode.");
            PluginsAlwaysEnabled = config.Bind<bool>("Settings", "PluginsAlwaysEnabled", false, "Plugins will always enabled.");
            CodePage = config.Bind<int>("Settings", "CodePage", 0, "CodePage.Chinese user would better set 936.");
            ThumbnailSize = config.Bind<int>("Settings", "ThumbnailSize", 256, "Thumbnail size.");
            // P0: issue #8 的开关，之前只存在于作者的回复里，源码中并没有实现
            isVAMCacheDir = config.Bind<bool>("Settings", "isVAMCacheDir", true, "Put var_browser cache under VaM cache directory. Set false to use <game>/Cache/var_browser_cache.");
            
            VerboseLog = config.Bind<bool>("Settings", "VerboseLog", false, "Write verbose debug logs (hot paths). Only enable when troubleshooting.");
            Language = config.Bind<string>("Settings", "Language", "auto", "UI language for the var browser window: auto (follow system), zh, en.");
            DownloadConcurrency = config.Bind<int>("Settings", "DownloadConcurrency", 2, "How many Hub package downloads may run at the same time (1-4).");
            StartupScanMode = config.Bind<int>("Settings", "StartupScanMode", 0, "0 = full scan on startup (original behaviour). 1 = fast startup: only load packages that already have a cache; use the Refresh button to build the rest.");
            ReduceTextureSize = config.Bind<bool>("Optimze", "ReduceTextureSize", false, "reduce texture size.");
            MaxTextureSize = config.Bind<int>("Optimze", "MaxTextureSize", 1024, "max size for texture.");
            CacheAssetBundle = config.Bind<bool>("Optimze", "CacheAssetBundle", true, "cache assetbundle.");
            AssetBundleCacheLimitMB = config.Bind<int>("Optimze", "AssetBundleCacheLimitMB", 4096, "Max size of the AssetBundle cache in MB. 0 = unlimited.");
        }
    }
}
