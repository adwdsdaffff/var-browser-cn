using System;
using System.IO;

namespace var_browser
{
    /// <summary>
    /// 缓存路径集中管理。
    /// 布局或格式一变就抬 SchemaVersion，目录随之换新——老缓存留在旧目录里自然失效，
    /// 这样永远不需要写"迁移旧格式"的代码（迁移代码是最容易出数据损坏的地方）。
    /// </summary>
    static class CachePaths
    {
        public const int SchemaVersion = 2;

        public static string PackageCacheDir
        {
            get { return "Cache/AllPackagesJSON/v" + SchemaVersion; }
        }

        public static string PackageCacheIndex
        {
            get { return PackageCacheDir + "/AllPackages.bytes2"; }
        }

        public static string PackageCacheJson(string uid)
        {
            return PackageCacheDir + "/" + uid + ".json";
        }

        public static void EnsurePackageCacheDir()
        {
            if (!Directory.Exists(PackageCacheDir))
            {
                Directory.CreateDirectory(PackageCacheDir);
            }
        }

        // 0.18.31: VaM 原生 ImageLoaderThreaded 的缓存 meta 路径是「数据文件路径 + meta」
        // （即 .vamcachemeta）。之前 var_browser 改成 .vamcache.meta 并删除旧 meta，
        // 原生加载器（游戏自带 Hub 等）看到 .vamcache 却没有 .vamcachemeta 就会报
        // Missing cache meta file、缩略图空白。这里统一回原生命名，并兼容旧的 .meta。
        public static string TextureMetaPath(string dataPath)
        {
            return dataPath + "meta";
        }

        public static string LegacyTextureMetaPath(string dataPath)
        {
            return dataPath + ".meta";
        }

        public static string FindTextureMetaPath(string dataPath)
        {
            string nativePath = dataPath + "meta";
            if (File.Exists(nativePath)) return nativePath;
            string legacyPath = dataPath + ".meta";
            if (File.Exists(legacyPath)) return legacyPath;
            return nativePath;
        }

        /// <summary>v1 布局的旧目录，per-uid json 与旧索引都直接放在这一层。</summary>
        public static string LegacyPackageCacheDir
        {
            get { return "Cache/AllPackagesJSON"; }
        }

        /// <summary>
        /// 清掉 v1 布局遗留：根目录下的 per-uid json 和旧索引 AllPackages.bytes2。
        /// v2 起所有包缓存都在 v2 子目录里，根目录这些文件已经没有任何读取方，
        /// 实测占 5870 个文件 / 67MB。只删当前层，不动 v2 子目录。
        /// 任何单个文件删不掉都跳过，不让清理失败拖垮启动。
        /// </summary>
        public static int CleanupLegacyPackageCache()
        {
            int removed = 0;
            try
            {
                string dir = LegacyPackageCacheDir;
                if (!Directory.Exists(dir)) return 0;

                string[] files = Directory.GetFiles(dir, "*.json", SearchOption.TopDirectoryOnly);
                for (int i = 0; i < files.Length; i++)
                {
                    try
                    {
                        File.Delete(files[i]);
                        removed++;
                    }
                    catch (Exception)
                    {
                    }
                }

                string legacyIndex = Path.Combine(dir, "AllPackages.bytes2");
                if (File.Exists(legacyIndex))
                {
                    try
                    {
                        File.Delete(legacyIndex);
                        removed++;
                    }
                    catch (Exception)
                    {
                    }
                }
            }
            catch (Exception ex)
            {
                LogUtil.LogWarning("[var browser] legacy cache cleanup failed: " + ex.Message);
            }
            return removed;
        }
    }
}
