using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace var_browser
{
    /// <summary>
    /// 标签频次登记表。
    ///
    /// 原实现里未知标签（中文、作者自造）只被塞进 TagFilter 的两个 HashSet：
    /// 浏览器创建时读一次，之后扫到的新标签要重启才出现在下拉框里；
    /// 而且两三百个标签按插入顺序排在 popup 里，翻都翻不动。
    ///
    /// 这里补三件事：
    ///   1. 计频次 —— 常用的排前面；
    ///   2. 只暴露前 MaxChoices 个 —— 低频长尾不进 UI，避免 popup 构建卡顿；
    ///   3. 持久化到 PluginData —— 下次启动不必等全量扫描就能筛。
    /// 计数只增不减：标签总量有限，几十 KB 的文本不值得为精确性做清理逻辑。
    /// </summary>
    class TagRegistry
    {
        /// <summary>popup 里最多列多少个未知标签。再多用户翻不动，UIPopup 构建也慢。</summary>
        public const int MaxChoices = 300;

        const string FileName = "TagCounts.tsv";
        const string Header = "var_browser_tagcounts_v1";

        static readonly Dictionary<string, int> ClothingCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, int> HairCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        static bool loaded;
        static bool dirty;

        static string FilePath
        {
            get { return Path.Combine(GlobalInfo.PluginInfoDirectory, FileName); }
        }

        public static void RegisterClothing(string tag)
        {
            Register(ClothingCounts, tag);
        }

        public static void RegisterHair(string tag)
        {
            Register(HairCounts, tag);
        }

        static void Register(Dictionary<string, int> counts, string tag)
        {
            if (string.IsNullOrEmpty(tag)) return;
            int n;
            counts.TryGetValue(tag, out n);
            counts[tag] = n + 1;
            dirty = true;
        }

        /// <summary>已知标签之外的服装标签，按使用次数降序；只返回前 MaxChoices 个。</summary>
        public static List<string> GetClothingUnknownChoices()
        {
            return BuildChoices(ClothingCounts, TagFilter.AllClothingTags);
        }

        /// <summary>已知标签之外的头发标签，按使用次数降序；只返回前 MaxChoices 个。</summary>
        public static List<string> GetHairUnknownChoices()
        {
            return BuildChoices(HairCounts, TagFilter.AllHairTags);
        }

        static List<string> BuildChoices(Dictionary<string, int> counts, HashSet<string> known)
        {
            var all = new List<KeyValuePair<string, int>>();
            foreach (var kv in counts)
            {
                if (known != null && known.Contains(kv.Key)) continue;
                if (kv.Key == "unknown" || kv.Key == "no tag") continue;//这两个是特殊开关，不当作具体标签
                all.Add(kv);
            }
            //次数多的排前面；次数相同按名字，保证每次启动顺序稳定
            all.Sort(delegate (KeyValuePair<string, int> a, KeyValuePair<string, int> b)
            {
                int cmp = b.Value.CompareTo(a.Value);
                if (cmp != 0) return cmp;
                return string.CompareOrdinal(a.Key, b.Key);
            });

            var ret = new List<string>();
            int limit = all.Count < MaxChoices ? all.Count : MaxChoices;
            for (int i = 0; i < limit; i++)
            {
                ret.Add(all[i].Key);
            }
            return ret;
        }

        public static void Load()
        {
            if (loaded) return;
            loaded = true;
            try
            {
                if (!File.Exists(FilePath)) return;
                string[] lines = File.ReadAllLines(FilePath, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (string.IsNullOrEmpty(line)) continue;
                    if (line == Header) continue;
                    string[] parts = line.Split('\t');
                    if (parts.Length < 3) continue;
                    int count;
                    if (!int.TryParse(parts[2], out count) || count <= 0) continue;
                    if (parts[0] == "C") ClothingCounts[parts[1]] = count;
                    else if (parts[0] == "H") HairCounts[parts[1]] = count;
                }
            }
            catch (Exception ex)
            {
                //读不出来就当没有历史统计，不影响功能
                LogUtil.LogWarning("[var browser] tag registry load failed: " + ex.Message);
            }
        }

        public static void Save()
        {
            if (!dirty) return;
            try
            {
                if (!Directory.Exists(GlobalInfo.PluginInfoDirectory))
                {
                    Directory.CreateDirectory(GlobalInfo.PluginInfoDirectory);
                }
                var sb = new StringBuilder();
                sb.AppendLine(Header);
                foreach (var kv in ClothingCounts)
                {
                    sb.Append("C\t").Append(kv.Key).Append('\t').Append(kv.Value).Append('\n');
                }
                foreach (var kv in HairCounts)
                {
                    sb.Append("H\t").Append(kv.Key).Append('\t').Append(kv.Value).Append('\n');
                }
                //先写临时文件再替换，避免写到一半断电留下截断的统计文件
                string temp = FilePath + ".tmp";
                File.WriteAllText(temp, sb.ToString(), new UTF8Encoding(false));
                if (File.Exists(FilePath))
                {
                    File.Replace(temp, FilePath, null);
                }
                else
                {
                    File.Move(temp, FilePath);
                }
                dirty = false;
            }
            catch (Exception ex)
            {
                LogUtil.LogWarning("[var browser] tag registry save failed: " + ex.Message);
            }
        }

        /// <summary>把登记表里的高频标签同步进 TagFilter 的未知标签集合，供过滤逻辑判断"是否未知"。</summary>
        public static void SyncToTagFilter()
        {
            foreach (var tag in GetClothingUnknownChoices())
            {
                TagFilter.ClothingUnknownTags.Add(tag);
            }
            foreach (var tag in GetHairUnknownChoices())
            {
                TagFilter.HairUnknownTags.Add(tag);
            }
        }
    }
}
