using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;

namespace var_browser
{
    /// <summary>
    /// 0.18.30: 被删/移出扫描根的包（场景）只清理它自己条目对应的缓存。
    /// 不打开 zip，只读包缓存里已有的 名称/大小/时间；不碰包文件、配置、VaM 自己的缓存。
    /// 全部在后台单工作线程上完成，一个批次只扫描一次 Cache/Textures 目录。
    /// </summary>
    static class PackageCacheCleaner
    {
        sealed class EntryInfo
        {
            public string InternalPath;
            public long Size;
            public DateTime LastWriteTime;
        }

        sealed class Batch
        {
            public string Uid;
            public string LatestUid;
            public long StartUtcTicks;
            public List<EntryInfo> Entries = new List<EntryInfo>();
        }

        static readonly object s_Lock = new object();
        static readonly Queue<Batch> s_Queue = new Queue<Batch>();
        static bool s_WorkerRunning;
        // 缓存名: <文件名(点换下划线)>_<大小>_<zip条目时间ToFileTime>_<签名>.vamcache
        static readonly Regex s_TextureCacheName = new Regex(@"^(.*)_(\d+)_(\d{17,18})_(.*)\.vamcache$", RegexOptions.Compiled);

        public static void Enqueue(VarPackage pkg)
        {
            if (pkg == null) return;
            try
            {
                EnqueueRange(new VarPackage[] { pkg });
            }
            catch (Exception ex)
            {
                LogUtil.LogWarning("[var browser] cache cleanup snapshot failed: " + ex.Message);
            }
        }

        public static void EnqueueRange(IList<VarPackage> packages)
        {
            if (packages == null || packages.Count == 0) return;
            long nowTicks = DateTime.UtcNow.Ticks;
            bool any = false;
            lock (s_Lock)
            {
                for (int p = 0; p < packages.Count; p++)
                {
                    VarPackage pkg = packages[p];
                    if (pkg == null || string.IsNullOrEmpty(pkg.Uid)) continue;
                    int count = 0;
                    try { count = pkg.CachedEntryCount; } catch { count = 0; }
                    if (count <= 0) continue;
                    Batch batch = new Batch();
                    batch.Uid = pkg.Uid;
                    batch.StartUtcTicks = nowTicks;
                    batch.LatestUid = MakeLatestUid(pkg.Uid);
                    for (int i = 0; i < count; i++)
                    {
                        string name;
                        long size;
                        DateTime time;
                        if (!pkg.TryGetCachedEntryInfo(i, out name, out size, out time)) continue;
                        if (string.IsNullOrEmpty(name) || size <= 0) continue;
                        EntryInfo entry = new EntryInfo();
                        entry.InternalPath = name;
                        entry.Size = size;
                        entry.LastWriteTime = time;
                        batch.Entries.Add(entry);
                    }
                    if (batch.Entries.Count == 0) continue;
                    s_Queue.Enqueue(batch);
                    any = true;
                }
                if (any && !s_WorkerRunning)
                {
                    s_WorkerRunning = true;
                    ThreadPool.QueueUserWorkItem(Worker);
                }
            }
        }

        static string MakeLatestUid(string uid)
        {
            try
            {
                int idx = uid.LastIndexOf('.');
                if (idx > 0) return uid.Substring(0, idx) + ".latest";
            }
            catch
            {
            }
            return null;
        }

        static void Worker(object state)
        {
            while (true)
            {
                List<Batch> batches;
                lock (s_Lock)
                {
                    if (s_Queue.Count == 0)
                    {
                        s_WorkerRunning = false;
                        return;
                    }
                    batches = new List<Batch>(s_Queue);
                    s_Queue.Clear();
                }
                try
                {
                    Process(batches);
                }
                catch (Exception ex)
                {
                    LogUtil.LogWarning("[var browser] cache cleanup failed: " + ex.Message);
                }
            }
        }

        static void Process(List<Batch> batches)
        {
            int removedTextures = 0;
            int removedAb = 0;
            int removedJsons = 0;
            int failed = 0;
            long bytesTextures = 0L;
            long bytesAb = 0L;
            long startTicks = long.MaxValue;
            for (int b = 0; b < batches.Count; b++)
            {
                if (batches[b].StartUtcTicks < startTicks) startTicks = batches[b].StartUtcTicks;
            }
            DateTime startUtc = new DateTime(startTicks, DateTimeKind.Utc);

            // 1) 贴图缓存：按 (文件名去点, 大小, ToFileTime) 精确匹配
            try
            {
                string texDir = MVR.FileManagement.CacheManager.GetTextureCacheDir();
                if (!string.IsNullOrEmpty(texDir) && Directory.Exists(texDir))
                {
                    HashSet<string> keys = new HashSet<string>();
                    for (int b = 0; b < batches.Count; b++)
                    {
                        Batch batch = batches[b];
                        for (int i = 0; i < batch.Entries.Count; i++)
                        {
                            EntryInfo entry = batch.Entries[i];
                            try
                            {
                                string fileName = Path.GetFileName(entry.InternalPath);
                                if (string.IsNullOrEmpty(fileName)) continue;
                                keys.Add(fileName.Replace('.', '_') + "|" + entry.Size + "|" + entry.LastWriteTime.ToFileTime());
                            }
                            catch
                            {
                            }
                        }
                    }
                    if (keys.Count > 0)
                    {
                        string[] files = Directory.GetFiles(texDir, "*.vamcache");
                        for (int i = 0; i < files.Length; i++)
                        {
                            try
                            {
                                string path = files[i];
                                Match match = s_TextureCacheName.Match(Path.GetFileName(path));
                                if (!match.Success) continue;
                                string key = match.Groups[1].Value + "|" + match.Groups[2].Value + "|" + match.Groups[3].Value;
                                if (!keys.Contains(key)) continue;
                                FileInfo info = new FileInfo(path);
                                if (info.LastWriteTimeUtc >= startUtc) continue;
                                long len = info.Length;
                                info.Delete();
                                removedTextures++;
                                bytesTextures += len;
                                TryDelete(path + "meta");
                                TryDelete(path + ".meta");
                            }
                            catch
                            {
                                failed++;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                LogUtil.LogWarning("[var browser] texture cache cleanup failed: " + ex.Message);
            }

            // 2) AssetBundle 缓存：key = v2_<FNV1a64(请求路径|大小|ToFileTimeUtc)>_<大小>.ab
            try
            {
                string abDir = VamHookPlugin.GetAssetBundleCacheDir();
                if (!string.IsNullOrEmpty(abDir) && Directory.Exists(abDir))
                {
                    HashSet<string> candidates = new HashSet<string>();
                    for (int b = 0; b < batches.Count; b++)
                    {
                        Batch batch = batches[b];
                        for (int i = 0; i < batch.Entries.Count; i++)
                        {
                            EntryInfo entry = batch.Entries[i];
                            try
                            {
                                string timeText = entry.LastWriteTime.ToFileTimeUtc().ToString();
                                AddAbCandidate(candidates, abDir, batch.Uid + ":/" + entry.InternalPath, entry.Size, timeText);
                                if (!string.IsNullOrEmpty(batch.LatestUid))
                                {
                                    AddAbCandidate(candidates, abDir, batch.LatestUid + ":/" + entry.InternalPath, entry.Size, timeText);
                                }
                            }
                            catch
                            {
                            }
                        }
                    }
                    foreach (string path in candidates)
                    {
                        try
                        {
                            FileInfo info = new FileInfo(path);
                            if (!info.Exists) continue;
                            if (info.LastWriteTimeUtc >= startUtc) continue;
                            long len = info.Length;
                            info.Delete();
                            removedAb++;
                            bytesAb += len;
                        }
                        catch
                        {
                            failed++;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                LogUtil.LogWarning("[var browser] assetbundle cache cleanup failed: " + ex.Message);
            }

            // 3) 包缓存 json
            for (int b = 0; b < batches.Count; b++)
            {
                try
                {
                    string jsonPath = CachePaths.PackageCacheJson(batches[b].Uid);
                    FileInfo info = new FileInfo(jsonPath);
                    if (info.Exists && info.LastWriteTimeUtc < startUtc)
                    {
                        info.Delete();
                        removedJsons++;
                    }
                }
                catch
                {
                    failed++;
                }
            }

            LogUtil.Log("[var browser] package cache cleanup: " + batches.Count + " packages, removed " + removedTextures
                + " texture files (" + (bytesTextures / (1024L * 1024L)) + " MB), " + removedAb
                + " ab files (" + (bytesAb / (1024L * 1024L)) + " MB), " + removedJsons + " package jsons"
                + (failed > 0 ? ", " + failed + " failed" : string.Empty));
        }

        static void AddAbCandidate(HashSet<string> candidates, string abDir, string requestPath, long size, string timeText)
        {
            ulong hash = Fnv1a64(requestPath + "|" + size + "|" + timeText);
            candidates.Add(Path.Combine(abDir, "v2_" + hash.ToString("x16") + "_" + size + ".ab"));
        }

        static ulong Fnv1a64(string text)
        {
            ulong hash = 14695981039346656037UL;
            if (text == null) return hash;
            for (int i = 0; i < text.Length; i++)
            {
                hash ^= (byte)(text[i] & 0xFF);
                hash *= 1099511628211UL;
                hash ^= (byte)((text[i] >> 8) & 0xFF);
                hash *= 1099511628211UL;
            }
            return hash;
        }

        static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch
            {
            }
        }

        // ====================== 0.20: 缓存体检（只读统计 + 孤儿清理） ======================

        public sealed class AuditItem
        {
            public string Name;
            public string Dir;
            public int TotalFiles;
            public long TotalBytes;
            public List<string> OrphanFiles = new List<string>();
            public long OrphanBytes;
            public bool CanCleanOrphans;
            public bool DefaultClean;
            public bool DeleteMeta;
            public string Note;
        }

        public sealed class AuditReport
        {
            public List<AuditItem> Items = new List<AuditItem>();
            public int TotalFiles;
            public long TotalBytes;
            public string BuiltAt;
        }

        /// <summary>
        /// 缓存体检：统计缩略图 / AssetBundle / 包索引 / VaM 包缓存的体积，并算出「孤儿」——
        /// 缩略图：匹配不到任何已注册包条目的 .vamcache（可能含 VaM 原生缓存，默认不清理）；
        /// AB：对不上任何已注册包条目的 .ab（var_browser 自己的缓存，默认清理）；
        /// 索引：uid 已不在注册表里的 v2/*.json（var_browser 自己的索引，默认清理）。
        /// 只读，不动文件；清理走 DeleteAuditItem。
        /// </summary>
        public static AuditReport BuildAudit()
        {
            AuditReport report = new AuditReport();
            report.BuiltAt = DateTime.Now.ToString("HH:mm:ss");
            List<VarPackage> pkgs = FileManager.SnapshotPackages();

            // 1) 缩略图缓存（Cache/Textures）：按（文件名去点, 大小, ToFileTime）匹配当前包条目
            AuditItem tex = new AuditItem();
            tex.Name = "缩略图缓存";
            tex.CanCleanOrphans = true;
            tex.DefaultClean = false;
            tex.DeleteMeta = true;
            tex.Note = "未匹配到当前包的缩略图（可能含 VaM 原生缓存）；删后首次浏览会重建，默认不勾";
            try
            {
                tex.Dir = MVR.FileManagement.CacheManager.GetTextureCacheDir();
                if (!string.IsNullOrEmpty(tex.Dir) && Directory.Exists(tex.Dir))
                {
                    HashSet<string> keys = new HashSet<string>();
                    for (int p = 0; p < pkgs.Count; p++)
                    {
                        VarPackage pkg = pkgs[p];
                        if (pkg == null) continue;
                        int count = 0;
                        try { count = pkg.CachedEntryCount; } catch { count = 0; }
                        for (int i = 0; i < count; i++)
                        {
                            try
                            {
                                string name;
                                long size;
                                DateTime time;
                                if (!pkg.TryGetCachedEntryInfo(i, out name, out size, out time)) continue;
                                if (string.IsNullOrEmpty(name) || size <= 0) continue;
                                string fileName = Path.GetFileName(name);
                                if (string.IsNullOrEmpty(fileName)) continue;
                                keys.Add(fileName.Replace('.', '_') + "|" + size + "|" + time.ToFileTime());
                            }
                            catch
                            {
                            }
                        }
                    }
                    string[] all = Directory.GetFiles(tex.Dir);
                    for (int i = 0; i < all.Length; i++)
                    {
                        tex.TotalFiles++;
                        try { tex.TotalBytes += new FileInfo(all[i]).Length; } catch { }
                    }
                    string[] caches = Directory.GetFiles(tex.Dir, "*.vamcache");
                    for (int i = 0; i < caches.Length; i++)
                    {
                        string path = caches[i];
                        Match match = s_TextureCacheName.Match(Path.GetFileName(path));
                        bool matched = false;
                        if (match.Success)
                        {
                            matched = keys.Contains(match.Groups[1].Value + "|" + match.Groups[2].Value + "|" + match.Groups[3].Value);
                        }
                        if (matched) continue;
                        long bytes = 0;
                        try { bytes += new FileInfo(path).Length; } catch { }
                        try { if (File.Exists(path + "meta")) bytes += new FileInfo(path + "meta").Length; } catch { }
                        try { if (File.Exists(path + ".meta")) bytes += new FileInfo(path + ".meta").Length; } catch { }
                        tex.OrphanFiles.Add(path);
                        tex.OrphanBytes += bytes;
                    }
                }
            }
            catch (Exception ex)
            {
                LogUtil.LogWarning("[var browser] cache audit textures failed: " + ex.Message);
            }
            report.Items.Add(tex);

            // 2) AssetBundle 缓存（var_browser_cache/ab）：v2_<FNV1a64(request|size|time)>_<size>.ab
            AuditItem ab = new AuditItem();
            ab.Name = "AssetBundle 缓存";
            ab.CanCleanOrphans = true;
            ab.DefaultClean = true;
            ab.Note = "var_browser 自己的 .ab 缓存；对不上当前包条目的可安全删除";
            try
            {
                ab.Dir = VamHookPlugin.GetAssetBundleCacheDir();
                if (!string.IsNullOrEmpty(ab.Dir) && Directory.Exists(ab.Dir))
                {
                    HashSet<string> candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    for (int p = 0; p < pkgs.Count; p++)
                    {
                        VarPackage pkg = pkgs[p];
                        if (pkg == null) continue;
                        string uid = pkg.Uid;
                        if (string.IsNullOrEmpty(uid)) continue;
                        string latestUid = MakeLatestUid(uid);
                        int count = 0;
                        try { count = pkg.CachedEntryCount; } catch { count = 0; }
                        for (int i = 0; i < count; i++)
                        {
                            try
                            {
                                string name;
                                long size;
                                DateTime time;
                                if (!pkg.TryGetCachedEntryInfo(i, out name, out size, out time)) continue;
                                if (string.IsNullOrEmpty(name) || size <= 0) continue;
                                string timeText = time.ToFileTimeUtc().ToString();
                                AddAbCandidate(candidates, ab.Dir, uid + ":/" + name, size, timeText);
                                if (!string.IsNullOrEmpty(latestUid))
                                {
                                    AddAbCandidate(candidates, ab.Dir, latestUid + ":/" + name, size, timeText);
                                }
                            }
                            catch
                            {
                            }
                        }
                    }
                    string[] all = Directory.GetFiles(ab.Dir);
                    for (int i = 0; i < all.Length; i++)
                    {
                        string path = all[i];
                        ab.TotalFiles++;
                        long len = 0;
                        try { len = new FileInfo(path).Length; } catch { }
                        ab.TotalBytes += len;
                        if (!candidates.Contains(path))
                        {
                            ab.OrphanFiles.Add(path);
                            ab.OrphanBytes += len;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                LogUtil.LogWarning("[var browser] cache audit ab failed: " + ex.Message);
            }
            report.Items.Add(ab);

            // 3) 包索引缓存（Cache/AllPackagesJSON/v2）：uid 已不在注册表的 json
            AuditItem idx = new AuditItem();
            idx.Name = "包索引缓存";
            idx.CanCleanOrphans = true;
            idx.DefaultClean = true;
            idx.Note = "var_browser 的 AllPackagesJSON/v2；包已不在注册表里的旧索引可删";
            try
            {
                idx.Dir = CachePaths.PackageCacheDir;
                if (Directory.Exists(idx.Dir))
                {
                    string[] all = Directory.GetFiles(idx.Dir);
                    for (int i = 0; i < all.Length; i++)
                    {
                        idx.TotalFiles++;
                        try { idx.TotalBytes += new FileInfo(all[i]).Length; } catch { }
                    }
                    string[] jsons = Directory.GetFiles(idx.Dir, "*.json");
                    for (int i = 0; i < jsons.Length; i++)
                    {
                        string path = jsons[i];
                        string uid = Path.GetFileNameWithoutExtension(path);
                        if (FileManager.GetPackage(uid) == null)
                        {
                            long len = 0;
                            try { len = new FileInfo(path).Length; } catch { }
                            idx.OrphanFiles.Add(path);
                            idx.OrphanBytes += len;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                LogUtil.LogWarning("[var browser] cache audit index failed: " + ex.Message);
            }
            report.Items.Add(idx);

            // 4) VaM 自己的包缓存（Cache/PackageJSON）：只统计大小，不清理
            AuditItem vam = new AuditItem();
            vam.Name = "VaM 包缓存";
            vam.Dir = "Cache/PackageJSON";
            vam.CanCleanOrphans = false;
            vam.Note = "VaM 自己的包元数据缓存，只统计不清理";
            try
            {
                if (Directory.Exists(vam.Dir))
                {
                    string[] all = Directory.GetFiles(vam.Dir);
                    for (int i = 0; i < all.Length; i++)
                    {
                        vam.TotalFiles++;
                        try { vam.TotalBytes += new FileInfo(all[i]).Length; } catch { }
                    }
                }
            }
            catch
            {
            }
            report.Items.Add(vam);

            for (int i = 0; i < report.Items.Count; i++)
            {
                report.TotalFiles += report.Items[i].TotalFiles;
                report.TotalBytes += report.Items[i].TotalBytes;
            }
            return report;
        }

        /// <summary>删除一个体检项里的孤儿文件；返回实际删除的文件数，freedBytes 为释放字节（含配套 meta）。</summary>
        public static int DeleteAuditItem(AuditItem item, out long freedBytes)
        {
            freedBytes = 0;
            int removed = 0;
            if (item == null || item.OrphanFiles == null) return 0;
            for (int i = 0; i < item.OrphanFiles.Count; i++)
            {
                string path = item.OrphanFiles[i];
                try
                {
                    FileInfo fi = new FileInfo(path);
                    if (!fi.Exists) continue;
                    long len = fi.Length;
                    fi.Delete();
                    removed++;
                    freedBytes += len;
                    if (item.DeleteMeta)
                    {
                        string[] metas = new string[] { path + "meta", path + ".meta" };
                        for (int m = 0; m < metas.Length; m++)
                        {
                            try
                            {
                                FileInfo mi = new FileInfo(metas[m]);
                                if (mi.Exists)
                                {
                                    long ml = mi.Length;
                                    mi.Delete();
                                    freedBytes += ml;
                                }
                            }
                            catch
                            {
                            }
                        }
                    }
                }
                catch
                {
                }
            }
            return removed;
        }
    }
}
