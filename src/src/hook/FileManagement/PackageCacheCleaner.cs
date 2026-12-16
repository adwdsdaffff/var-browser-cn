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
    }
}
