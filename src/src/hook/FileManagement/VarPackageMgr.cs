using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace var_browser
{
    [System.Serializable]
    public class AllSerializableVarPackage
    {
        public SerializableVarPackage[] Packages;
    }
    class VarPackageMgr
    {
        public static VarPackageMgr singleton=new VarPackageMgr();

        // P0: 缓存文件加 magic + 版本号，格式不匹配时直接丢弃重扫，避免旧格式被错位解析
        const int CacheMagic = 0x56425043; // "VBPC"
        const int CacheVersion = 2;

        static string CachePath = CachePaths.PackageCacheIndex;
        public Dictionary<string, SerializableVarPackage> lookup = new Dictionary<string, SerializableVarPackage>();

        public SerializableVarPackage TryGetCache(string uid)
        {
            if (lookup.ContainsKey(uid))
            {
                return lookup[uid];
            }
            return null;
        }
        public bool existCache = false;

        public void Init()
        {
            existCache = false;
            lookup.Clear();
            if (!File.Exists(CachePath))
            {
                return;
            }
            try
            {
                using (FileStream stream = new FileStream(CachePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    BinaryReader reader = new BinaryReader(stream);
                    if (reader.ReadInt32() != CacheMagic)
                    {
                        throw new InvalidDataException("bad cache magic");
                    }
                    int version = reader.ReadInt32();
                    if (version != CacheVersion)
                    {
                        throw new InvalidDataException("unsupported cache version " + version);
                    }
                    var count = reader.ReadInt32();
                    if (count > 0)
                    {
                        for (int i = 0; i < count; i++)
                        {
                            var key = reader.ReadString();
                            SerializableVarPackage pkg = new SerializableVarPackage();
                            pkg.Read(reader);
                            if (!lookup.ContainsKey(key))
                                lookup.Add(key, pkg);
                        }
                    }
                }
                existCache = true;
            }
            catch (Exception ex)
            {
                // P0: 缓存损坏不再让异常冒到 FileManager.Refresh，直接当作无缓存重扫
                LogUtil.LogWarning("[var browser] package cache unreadable, rescanning: " + ex.Message);
                lookup.Clear();
                existCache = false;
                TryDelete(CachePath);
            }
        }

        public void Refresh()
        {
            bool dirty = false;
            foreach (var item in FileManager.PackagesByUid)
            {
                var uid = item.Key;
                if (!lookup.ContainsKey(uid))
                {
                    string cacheJson = CachePaths.PackageCacheJson(uid);
                    if (File.Exists(cacheJson))
                    {
                        try
                        {
                            string text = File.ReadAllText(cacheJson);
                            SerializableVarPackage vp = Valve.Newtonsoft.Json.JsonConvert.DeserializeObject<SerializableVarPackage>(text);
                            if (vp != null)
                            {
                                lookup.Add(uid, vp);
                                dirty = true;
                            }
                        }
                        catch (Exception ex)
                        {
                            // P0: 单个 json 损坏只跳过这一项，不影响整轮刷新
                            LogUtil.LogWarning("[var browser] failed to read " + cacheJson + ": " + ex.Message);
                        }
                    }
                }
            }
            if (dirty)
            {
                WriteCache();
            }
        }

        // P0: 先写临时文件再替换，避免写到一半崩溃/断电留下半截缓存
        void WriteCache()
        {
            string tempPath = CachePath + ".tmp";
            try
            {
                using (FileStream stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write))
                {
                    BinaryWriter writer = new BinaryWriter(stream);
                    writer.Write(CacheMagic);
                    writer.Write(CacheVersion);
                    writer.Write(lookup.Count);
                    foreach (var item in lookup)
                    {
                        writer.Write(item.Key);
                        item.Value.Write(writer);
                    }
                    writer.Flush();
                    writer.Close();
                }
                if (File.Exists(CachePath))
                {
                    File.Replace(tempPath, CachePath, null);
                }
                else
                {
                    File.Move(tempPath, CachePath);
                }
                existCache = true;
            }
            catch (Exception ex)
            {
                LogUtil.LogWarning("[var browser] failed to write package cache: " + ex.Message);
                TryDelete(tempPath);
            }
        }

        static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
