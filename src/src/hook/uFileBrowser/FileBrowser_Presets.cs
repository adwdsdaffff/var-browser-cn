using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace var_browser
{
    /// <summary>0.20: 筛选预设（作者 + 路径 + 用户标签 + 未打标签 + 原生标签 + 搜索词 的组合）。</summary>
    class FilterPreset
    {
        public string Name = "";
        public string CreatorFilter = "All";
        public bool PathIsNull = true;
        public string PathFilter = "";
        public bool Untagged;
        public bool UserTagAny;
        public List<string> UserTags = new List<string>();
        public List<string> NativeTags = new List<string>();
        public string Search = "";
    }

    /// <summary>
    /// 0.20: 筛选预设存储。写 Custom/PluginData/sfishere/FilterPresets.tsv（一行一个预设，字段用 Tab 分隔，
    /// 列表字段用 0x1F 分隔）；写失败/读失败只记警告，不影响主流程。
    /// </summary>
    static class FilterPresetStore
    {
        const string FileName = "FilterPresets.tsv";
        const string Header = "# var_browser filter presets v1";
        const char ListSep = '\u001F';
        static readonly List<FilterPreset> Presets = new List<FilterPreset>();
        static bool loaded;

        static string FilePath
        {
            get { return Path.Combine(GlobalInfo.PluginInfoDirectory, FileName); }
        }

        static string CleanField(string s)
        {
            if (s == null) return "";
            return s.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Replace(ListSep, ' ');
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
                    string[] p = line.Split('\t');
                    if (p.Length < 11) continue;
                    FilterPreset fp = new FilterPreset();
                    fp.Name = p[0].Trim();
                    if (fp.Name.Length == 0) continue;
                    fp.CreatorFilter = p[1];
                    fp.PathIsNull = p[2] != "0";
                    fp.PathFilter = p[3];
                    fp.Untagged = p[4] == "1";
                    fp.UserTagAny = p[5] == "1";
                    AddList(fp.UserTags, p[6]);
                    AddList(fp.NativeTags, p[7]);
                    fp.Search = p[10];
                    Presets.Add(fp);
                }
            }
            catch (Exception ex)
            {
                LogUtil.LogWarning("[var browser] filter presets load failed: " + ex.Message);
            }
        }

        static void AddList(List<string> list, string raw)
        {
            if (string.IsNullOrEmpty(raw)) return;
            string[] parts = raw.Split(ListSep);
            for (int i = 0; i < parts.Length; i++)
            {
                string s = parts[i].Trim();
                if (s.Length > 0) list.Add(s);
            }
        }

        static string JoinList(List<string> list)
        {
            if (list == null || list.Count == 0) return "";
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0) sb.Append(ListSep);
                sb.Append(CleanField(list[i]));
            }
            return sb.ToString();
        }

        static void Save()
        {
            try
            {
                string path = FilePath;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                StringBuilder sb = new StringBuilder();
                sb.Append(Header).Append('\n');
                for (int i = 0; i < Presets.Count; i++)
                {
                    FilterPreset p = Presets[i];
                    sb.Append(CleanField(p.Name)).Append('\t')
                      .Append(CleanField(p.CreatorFilter)).Append('\t')
                      .Append(p.PathIsNull ? "1" : "0").Append('\t')
                      .Append(CleanField(p.PathFilter)).Append('\t')
                      .Append(p.Untagged ? "1" : "0").Append('\t')
                      .Append(p.UserTagAny ? "1" : "0").Append('\t')
                      .Append(JoinList(p.UserTags)).Append('\t')
                      .Append(JoinList(p.NativeTags)).Append('\t')
                      .Append('\t') // 第 9 列：预留（未知标签服装；该值已并入 NativeTags）
                      .Append('\t') // 第 10 列：预留（未知标签头发）；保证 Search 在第 11 列（下标 10）
                      .Append(CleanField(p.Search)).Append('\n');
                }
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
                if (File.Exists(path))
                {
                    try { File.Replace(tmp, path, path + ".bak"); return; }
                    catch
                    {
                        try { File.Copy(path, path + ".bak", true); } catch { }
                        try { File.Delete(path); } catch { }
                    }
                }
                File.Move(tmp, path);
            }
            catch (Exception ex)
            {
                LogUtil.LogWarning("[var browser] filter presets save failed: " + ex.Message);
            }
        }

        public static List<FilterPreset> GetAll()
        {
            EnsureLoaded();
            return Presets;
        }

        public static int Count
        {
            get { EnsureLoaded(); return Presets.Count; }
        }

        public static FilterPreset FindByName(string name)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(name)) return null;
            for (int i = 0; i < Presets.Count; i++)
            {
                if (string.Equals(Presets[i].Name, name, StringComparison.OrdinalIgnoreCase)) return Presets[i];
            }
            return null;
        }

        /// <summary>保存预设：同名（忽略大小写）覆盖，否则追加。返回 true = 新增、false = 覆盖。</summary>
        public static bool SavePreset(FilterPreset p)
        {
            EnsureLoaded();
            if (p == null || string.IsNullOrEmpty(p.Name)) return false;
            FilterPreset old = FindByName(p.Name);
            if (old != null)
            {
                old.CreatorFilter = p.CreatorFilter;
                old.PathIsNull = p.PathIsNull;
                old.PathFilter = p.PathFilter;
                old.Untagged = p.Untagged;
                old.UserTagAny = p.UserTagAny;
                old.UserTags = new List<string>(p.UserTags);
                old.NativeTags = new List<string>(p.NativeTags);
                old.Search = p.Search;
                Save();
                return false;
            }
            Presets.Add(p);
            Save();
            return true;
        }

        public static bool RemoveAt(int index)
        {
            EnsureLoaded();
            if (index < 0 || index >= Presets.Count) return false;
            Presets.RemoveAt(index);
            Save();
            return true;
        }
    }

    public partial class FileBrowser
    {
        // ---------- 0.20: 筛选预设 UI ----------
        const int PresetMaxRows = 3;
        bool _presetBarOpen;
        string _presetDraft = "";
        int _presetBarPage = 0;

        FilterPreset CaptureCurrentPreset(string name)
        {
            FilterPreset p = new FilterPreset();
            p.Name = (name ?? "").Trim();
            p.CreatorFilter = string.IsNullOrEmpty(_creatorFilter) ? "All" : _creatorFilter;
            p.PathIsNull = _pathFilter == null;
            p.PathFilter = _pathFilter ?? "";
            p.Untagged = _userTagUntagged;
            p.UserTagAny = _userTagAny;
            p.UserTags = new List<string>(_userTagFilter);
            p.UserTags.Sort(StringComparer.OrdinalIgnoreCase);
            List<string> native = SelectedNativeTagNames();
            p.NativeTags = new List<string>();
            for (int i = 0; i < native.Count; i++)
            {
                if (!p.NativeTags.Contains(native[i])) p.NativeTags.Add(native[i]);
            }
            p.NativeTags.Sort(StringComparer.OrdinalIgnoreCase);
            p.Search = search ?? "";
            return p;
        }

        static void ApplyNativeTagByName(List<JSONStorableBool> bools, string tag)
        {
            if (bools == null) return;
            for (int i = 0; i < bools.Count; i++)
            {
                JSONStorableBool b = bools[i];
                if (b != null && string.Equals(b.name, tag, StringComparison.OrdinalIgnoreCase)) b.valNoCallback = true;
            }
        }

        void ApplyPreset(FilterPreset p)
        {
            if (p == null) return;
            _creatorFilter = string.IsNullOrEmpty(p.CreatorFilter) ? "All" : p.CreatorFilter;
            if (creatorFilterChooser != null) creatorFilterChooser.valNoCallback = _creatorFilter;
            _pathFilter = p.PathIsNull ? null : (p.PathFilter ?? "");
            _userTagFilter.Clear();
            if (p.UserTags != null)
            {
                for (int i = 0; i < p.UserTags.Count; i++) _userTagFilter.Add(p.UserTags[i]);
            }
            _userTagUntagged = p.Untagged;
            _userTagAny = p.UserTagAny;
            ClearNativeTagFilters();
            if (p.NativeTags != null)
            {
                for (int i = 0; i < p.NativeTags.Count; i++)
                {
                    string tag = p.NativeTags[i];
                    bool any = false;
                    List<JSONStorableBool>[] groups = new List<JSONStorableBool>[] {
                        ClothingRegionTagsJsonStorable, ClothingTypeTagsJsonStorable, ClothingOtherTagsJsonStorable,
                        HairRegionTagsJsonStorable, HairTypeTagsJsonStorable, HairOtherTagsJsonStorable };
                    for (int g = 0; g < groups.Length; g++)
                    {
                        List<JSONStorableBool> list = groups[g];
                        if (list == null) continue;
                        for (int k = 0; k < list.Count; k++)
                        {
                            if (list[k] != null && string.Equals(list[k].name, tag, StringComparison.OrdinalIgnoreCase))
                            {
                                list[k].valNoCallback = true;
                                any = true;
                            }
                        }
                    }
                    if (!any)
                    {
                        // 不是 bool 标签 → 尝试当作未知标签选择器里的值
                        if (unknownClothingTagFilterChooser != null && unknownClothingTagFilterChooser.choices != null && unknownClothingTagFilterChooser.choices.Contains(tag))
                        {
                            unknownClothingTagFilterChooser.valNoCallback = tag;
                        }
                        if (unknownHairTagFilterChooser != null && unknownHairTagFilterChooser.choices != null && unknownHairTagFilterChooser.choices.Contains(tag))
                        {
                            unknownHairTagFilterChooser.valNoCallback = tag;
                        }
                    }
                }
            }
            string s = p.Search ?? "";
            search = s;
            searchLower = s.ToLowerInvariant();
            ignoreSearchChange = true;
            if (searchField != null) searchField.text = s;
            ignoreSearchChange = false;
            ParseSearchQuery();
            _sidePage = 0;
            // 重建统计并按当前类别校验 _pathFilter（预设是在别的类别保存的时，失效目录会自动退回上一级）
            RebuildSidebarData();
            ResetDisplayedPage();
            RefreshSidePanel();
            LogUtil.Log("[var browser] applied filter preset: " + p.Name);
        }

        bool IsPresetActive(FilterPreset p)
        {
            if (p == null) return false;
            string creator = string.IsNullOrEmpty(_creatorFilter) ? "All" : _creatorFilter;
            if (!string.Equals(creator, p.CreatorFilter ?? "All", StringComparison.OrdinalIgnoreCase)) return false;
            if (p.PathIsNull != (_pathFilter == null)) return false;
            if (!p.PathIsNull && !string.Equals(_pathFilter ?? "", p.PathFilter ?? "", StringComparison.OrdinalIgnoreCase)) return false;
            if (p.Untagged != _userTagUntagged) return false;
            if ((p.UserTags == null ? 0 : p.UserTags.Count) != _userTagFilter.Count) return false;
            if (p.UserTags != null)
            {
                for (int i = 0; i < p.UserTags.Count; i++)
                {
                    if (!_userTagFilter.Contains(p.UserTags[i])) return false;
                }
            }
            if (!string.Equals(search ?? "", p.Search ?? "", StringComparison.Ordinal)) return false;
            List<string> native = SelectedNativeTagNames();
            int pc = p.NativeTags == null ? 0 : p.NativeTags.Count;
            if (pc != native.Count) return false;
            if (p.NativeTags != null)
            {
                for (int i = 0; i < p.NativeTags.Count; i++)
                {
                    bool found = false;
                    for (int k = 0; k < native.Count; k++)
                    {
                        if (string.Equals(native[k], p.NativeTags[i], StringComparison.OrdinalIgnoreCase)) { found = true; break; }
                    }
                    if (!found) return false;
                }
            }
            return true;
        }

        void OpenPresetBar()
        {
            // 与标签编辑条互斥（共用底部编辑条容器）
            _tagEditorOpen = false;
            _tagEditorGroup = null;
            _tagEditorTitle = "";
            _tagEditorDraft = "";
            _tagEditorCurPage = 0;
            _tagEditorAvailPage = 0;
            _presetBarOpen = true;
            _presetDraft = "";
            _presetBarPage = 0;
            RefreshTagEditorBar();
        }

        void ClosePresetBar()
        {
            _presetBarOpen = false;
            _presetDraft = "";
            _presetBarPage = 0;
            RefreshTagEditorBar();
        }

        void OnPresetSaveClicked()
        {
            string name = (_presetDraft ?? "").Trim();
            if (name.Length == 0) return;
            if (name.Length > 24) name = name.Substring(0, 24);
            FilterPreset p = CaptureCurrentPreset(name);
            bool added = FilterPresetStore.SavePreset(p);
            _presetDraft = "";
            _presetBarPage = 0;
            RefreshSidePanel();
            RefreshTagEditorBar();
            LogUtil.Log("[var browser] filter preset " + (added ? "saved: " : "updated: ") + name);
        }

        void OnPresetDeleteClicked(int index)
        {
            List<FilterPreset> presets = FilterPresetStore.GetAll();
            if (index < 0 || index >= presets.Count) return;
            string name = presets[index].Name;
            if (FilterPresetStore.RemoveAt(index))
            {
                RefreshSidePanel();
                RefreshTagEditorBar();
                LogUtil.Log("[var browser] filter preset removed: " + name);
            }
        }

        void BuildPresetBar(Transform bar)
        {
            const float pad = 14f, row1Y = 12f, row2Y = 72f, rowH = 44f, gap = 8f, btnW = 220f, pageBtnW = 40f, actionW = 122f;
            float W = TagEditorBarWidth;
            float uiRight = W - pad;
            float actionX = uiRight - actionW;

            List<FilterPreset> presets = FilterPresetStore.GetAll();
            CreateTagEditorText(bar, "PresetTitle", "筛选预设（点标签删除）", 28, TagEditorTextColor, pad, row1Y, 330f, rowH, TextAnchor.MiddleLeft, true);
            CreateTagEditorButton(bar, "PresetClose", "关闭", actionX, row1Y, actionW, rowH, ClosePresetBar);

            float regionStart = pad + 330f + 10f;
            float nextX = actionX - 12f - pageBtnW;
            float prevX = nextX - 4f - pageBtnW;
            float regionEnd = prevX - 8f;
            float regionW = regionEnd - regionStart;
            int perPage = Mathf.Max(1, Mathf.FloorToInt((regionW + gap) / (btnW + gap)));
            int pages = Mathf.Max(1, (presets.Count + perPage - 1) / perPage);
            if (_presetBarPage >= pages) _presetBarPage = pages - 1;
            if (_presetBarPage < 0) _presetBarPage = 0;
            if (presets.Count == 0)
            {
                CreateTagEditorText(bar, "PresetEmpty", "（还没有预设；在下方输入名称保存当前筛选）", 22, TagEditorHintColor, regionStart, row1Y, regionEnd - regionStart, rowH, TextAnchor.MiddleLeft, true);
            }
            else
            {
                int start = _presetBarPage * perPage;
                int end = Mathf.Min(presets.Count, start + perPage);
                for (int i = start; i < end; i++)
                {
                    int idx = i;
                    string name = presets[i].Name;
                    if (name.Length > 12) name = name.Substring(0, 11) + "…";
                    float x = regionStart + (i - start) * (btnW + gap);
                    CreateTagEditorButton(bar, "PresetDel_" + i, name + "  ×", x, row1Y, btnW, rowH, delegate { OnPresetDeleteClicked(idx); });
                }
            }
            if (pages > 1)
            {
                Button prev = CreateTagEditorButton(bar, "PresetPrev", "◀", prevX, row1Y, pageBtnW, rowH, delegate { _presetBarPage = Mathf.Max(0, _presetBarPage - 1); RefreshTagEditorBar(); });
                Button next = CreateTagEditorButton(bar, "PresetNext", "▶", nextX, row1Y, pageBtnW, rowH, delegate { _presetBarPage++; RefreshTagEditorBar(); });
                if (prev != null) prev.interactable = _presetBarPage > 0;
                if (next != null) next.interactable = _presetBarPage < pages - 1;
            }

            CreateTagEditorText(bar, "PresetSaveLabel", "保存当前筛选为预设：", 24, TagEditorTextColor, pad, row2Y, 262f, rowH, TextAnchor.MiddleLeft, false);
            float inputW = 360f;
            float inputX = pad + 262f + 8f;
            _tagEditorInput = CreateTagEditorInput(bar, inputX, row2Y, inputW, rowH, "输入预设名称…", _presetDraft ?? "",
                delegate(string s) { _presetDraft = s; }, OnPresetSaveClicked);
            CreateTagEditorButton(bar, "PresetSave", "保存", inputX + inputW + gap, row2Y, actionW, rowH, OnPresetSaveClicked);
            CreateTagEditorText(bar, "PresetHint", "保存当前：作者 / 路径 / 用户标签 / 未打标签 / 原生标签 / 搜索词", 20, TagEditorHintColor, inputX + inputW + gap + actionW + 16f, row2Y, regionEnd - (inputX + inputW + gap + actionW + 16f), rowH, TextAnchor.MiddleLeft, true);
        }
    }
}
