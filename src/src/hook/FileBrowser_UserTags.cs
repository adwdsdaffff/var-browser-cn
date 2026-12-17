using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace var_browser
{
    /// <summary>
    /// 0.19: 用户标签。按「包组 Creator.Name」存（不带版本），包升级/重复份共享标签。
    /// 存在 Custom/PluginData/sfishere/UserTags.tsv，写临时文件后替换，保留 .bak。
    /// 只在修改时写盘，不参与扫描；读失败回退空表，不影响启动。
    /// </summary>
    static class UserTagStore
    {
        const string FileName = "UserTags.tsv";
        const string Header = "# var_browser user tags v1";

        static readonly Dictionary<string, List<string>> Tags =
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        static bool loaded;

        static string FilePath
        {
            get { return Path.Combine(GlobalInfo.PluginInfoDirectory, FileName); }
        }

        public static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            try
            {
                string path = FilePath;
                if (!File.Exists(path)) return;
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (string.IsNullOrEmpty(line) || line.StartsWith("#")) continue;
                    string[] parts = line.Split('\t');
                    if (parts.Length < 2) continue;
                    string key = parts[0].Trim();
                    if (string.IsNullOrEmpty(key)) continue;
                    for (int j = 1; j < parts.Length; j++)
                    {
                        string tag = SanitizeTag(parts[j]);
                        if (tag.Length > 0) AddTagInternal(key, tag);
                    }
                }
            }
            catch (Exception ex)
            {
                LogUtil.LogWarning("[var browser] user tags load failed: " + ex.Message);
            }
        }

        public static string GetGroupKey(VarPackage pkg)
        {
            if (pkg == null) return null;
            try
            {
                return pkg.Creator + "." + pkg.Name;
            }
            catch
            {
                return null;
            }
        }

        public static string GetGroupKey(VarFileEntry vfe)
        {
            if (vfe == null) return null;
            return GetGroupKey(vfe.Package);
        }

        static string SanitizeTag(string tag)
        {
            if (tag == null) return string.Empty;
            tag = tag.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (tag.Length > 48) tag = tag.Substring(0, 48);
            return tag;
        }

        static bool ContainsIgnoreCase(List<string> list, string tag)
        {
            if (list == null) return false;
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], tag, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        static void AddTagInternal(string key, string tag)
        {
            List<string> list;
            if (!Tags.TryGetValue(key, out list))
            {
                list = new List<string>();
                Tags[key] = list;
            }
            if (!ContainsIgnoreCase(list, tag)) list.Add(tag);
        }

        /// <summary>返回包组的标签列表（可能为 null）；调用方只读、不要修改。</summary>
        public static List<string> GetTags(string groupKey)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(groupKey)) return null;
            List<string> list;
            return Tags.TryGetValue(groupKey, out list) ? list : null;
        }

        public static bool AddTag(string groupKey, string tag)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(groupKey)) return false;
            tag = SanitizeTag(tag);
            if (tag.Length == 0) return false;
            List<string> list;
            if (!Tags.TryGetValue(groupKey, out list))
            {
                list = new List<string>();
                Tags[groupKey] = list;
            }
            if (ContainsIgnoreCase(list, tag)) return false;
            list.Add(tag);
            Save();
            return true;
        }

        public static bool RemoveTag(string groupKey, string tag)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(groupKey)) return false;
            List<string> list;
            if (!Tags.TryGetValue(groupKey, out list)) return false;
            bool removed = false;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (string.Equals(list[i], tag, StringComparison.OrdinalIgnoreCase))
                {
                    list.RemoveAt(i);
                    removed = true;
                }
            }
            if (removed) Save();
            return removed;
        }

        public static List<string> GetAllTags()
        {
            EnsureLoaded();
            List<string> all = new List<string>();
            foreach (KeyValuePair<string, List<string>> kv in Tags)
            {
                for (int i = 0; i < kv.Value.Count; i++)
                {
                    if (!ContainsIgnoreCase(all, kv.Value[i])) all.Add(kv.Value[i]);
                }
            }
            all.Sort(StringComparer.OrdinalIgnoreCase);
            return all;
        }

        static void Save()
        {
            try
            {
                string path = FilePath;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                StringBuilder sb = new StringBuilder();
                sb.AppendLine(Header);
                foreach (KeyValuePair<string, List<string>> kv in Tags)
                {
                    if (kv.Value == null || kv.Value.Count == 0) continue;
                    sb.Append(kv.Key);
                    for (int i = 0; i < kv.Value.Count; i++)
                    {
                        sb.Append('\t');
                        sb.Append(kv.Value[i]);
                    }
                    sb.AppendLine();
                }
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
                if (File.Exists(path))
                {
                    try
                    {
                        // 原子替换：旧文件由系统自动留成 .bak（比「复制→删除→重命名」安全，也少一次整文件复制）
                        File.Replace(tmp, path, path + ".bak");
                        return;
                    }
                    catch (Exception)
                    {
                        // 个别文件系统不支持 File.Replace：退回原来的写法
                        try { File.Copy(path, path + ".bak", true); } catch { }
                        try { File.Delete(path); } catch { }
                    }
                }
                File.Move(tmp, path);
            }
            catch (Exception ex)
            {
                LogUtil.LogWarning("[var browser] user tags save failed: " + ex.Message);
            }
        }
    }
}
