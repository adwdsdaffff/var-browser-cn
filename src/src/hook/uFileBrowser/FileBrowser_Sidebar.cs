using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace var_browser
{
    // 0.19: 左侧统一的浏览侧栏（Author / Tags / Path）+ 通用搜索 + 用户标签编辑。
    // 只用现有 UIDynamicButton 预制体 + 固定按钮池，不用 popup、不用 ScrollRect，避免裁剪和布局风险。
    public partial class FileBrowser
    {
        const int SideListMaxRows = 28;

        enum SideTab
        {
            Author,
            Tags,
            Path
        }

        sealed class SideRow
        {
            public string Label;
            public Action Click;
            public bool IsSpacer; // 纯空白间隙行
            public bool Half;     // 标签按钮：两列排布（相邻两个 Half 行并到同一行）
            public SideRow Second; // 两列行的右格（null = 右格空着，左格保留半宽）
            public SideRow Third;  // 三列行（仅作者/标签/路径 页签用）的第三格
        }

        SideTab _sideTab = SideTab.Author;
        int _sidePage = 0;
        RectTransform _sideContainer;
        readonly List<UIDynamicButton> _sideButtons = new List<UIDynamicButton>();
        readonly List<LayoutElement> _sideLayouts = new List<LayoutElement>();
        // 分组标题用纯文字（仿原生右侧菜单的「分类 / 预设」标题，不再用灰按钮当标题）
        readonly List<Text> _sideHeaders = new List<Text>();
        // 两列标签行用的横向行容器（每行放 1~2 个按钮）
        readonly List<RectTransform> _sidePairContainers = new List<RectTransform>();
        readonly List<RectTransform> _sideGapRows = new List<RectTransform>();

        string _pathFilter = null;
        readonly HashSet<string> _userTagFilter = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool _userTagAny = false;
        bool _userTagUntagged = false;

        int _sideTotal = 0;
        int _sidePackageTotal = 0;
        readonly Dictionary<string, int> _pathSubtreeCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        // 每个目录子树下的包数（AllPackages + AddonPackages 的已注册包，按 uid 去重；与「全部」类别口径一致）
        readonly Dictionary<string, int> _pathPackageCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> _knownPackageFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // 包索引（PackagesByUid）派生的目录包数缓存：只有包索引刷新时间/包数变了才重算
        DateTime _pathIndexStamp = DateTime.MinValue;
        int _pathIndexCount = -1;
        bool _pathIndexValid = false;
        readonly HashSet<string> _knownPackageFoldersBase = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, int> _userTagCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, int> _nativeClothingTagCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, int> _nativeHairTagCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        string[] _searchIncludes = null;
        string[] _searchExcludes = null;

        // --- 标签编辑：固定在底部「取消」那一栏的内嵌编辑条（原生 UI，右键包条目后出现）---
        // 不再使用 IMGUI 浮动窗口，也不再需要先点一个「添加标签」按钮：右键包条目 → 编辑条直接出现。
        RectTransform _tagEditorBar;
        InputField _tagEditorInput;
        bool _tagEditorOpen = false;
        string _tagEditorGroup = null;
        string _tagEditorTitle = "";
        string _tagEditorDraft = "";
        int _tagEditorCurPage = 0;
        int _tagEditorAvailPage = 0;
        const int TagEditorTextSize = 24;
        const float TagEditorBarWidth = 1500f;
        const float TagEditorBarHeight = 130f;
        // 编辑条所在的原生窗口是浅灰底色（MainPanel 0.897），文字统一用黑色，避免看不清
        static readonly Color TagEditorTextColor = new Color(0.06f, 0.06f, 0.06f, 1f);
        static readonly Color TagEditorHintColor = new Color(0.32f, 0.32f, 0.32f, 1f);

        // 创建底部编辑条容器（只建一次，之后只重建里面的动态控件）。锚在主窗口左下角、
        // 紧挨「取消」按钮右侧，与「取消」同一栏。
        void EnsureTagEditorBar()
        {
            if (_tagEditorBar != null) return;
            if (window == null || window.transform == null) return;
            try
            {
                GameObject go = new GameObject("TagEditorBar", typeof(RectTransform));
                RectTransform rt = go.GetComponent<RectTransform>();
                rt.SetParent(window.transform, false);
                float cancelX = 15f;
                float cancelW = 160f;
                float cancelY = 15f;
                if (cancelButton != null)
                {
                    RectTransform crt = cancelButton.transform as RectTransform;
                    if (crt != null)
                    {
                        cancelX = crt.anchoredPosition.x;
                        cancelW = crt.rect.width > 0f ? crt.rect.width : crt.sizeDelta.x;
                        cancelY = crt.anchoredPosition.y;
                    }
                }
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 0f);
                rt.pivot = new Vector2(0f, 0f);
                rt.anchoredPosition = new Vector2(cancelX + cancelW + 10f, Mathf.Max(4f, cancelY - 7f));
                rt.sizeDelta = new Vector2(TagEditorBarWidth, TagEditorBarHeight);
                rt.localScale = Vector3.one;
                rt.localRotation = Quaternion.identity;
                rt.SetAsLastSibling();
                go.SetActive(false);
                _tagEditorBar = rt;
                LogUtil.LogVerbose("[var browser] tag editor bar created: left=" + rt.anchoredPosition.x + ", bottom=" + rt.anchoredPosition.y
                    + ", size=" + rt.sizeDelta.x + "x" + rt.sizeDelta.y);
            }
            catch (Exception ex)
            {
                LogUtil.LogWarning("[var browser] create tag editor bar failed: " + ex.Message);
            }
        }

        // ====================== 初始化 ======================

        void BuildBrowseSidebar()
        {
            InitTags();

            hairOnlyAllowSingleFilter = new JSONStorableBool("Only Allow Single Filter", false, SetHairOnlyAllowSingleFilter);
            onlyAllowSingleFilter = new JSONStorableBool("Only Allow Single Filter", false, SetClothingOnlyAllowSingleFilter);

            // 未知标签选择器：第一项固定为 "" = (任意)，默认必须是 (任意)。
            // 不能默认选中第一个未知标签（原来传 choices[0]），否则一点 服装 / 头发 分类就自带一个原生标签筛选。
            List<string> hairChoices = new List<string>();
            hairChoices.Add("");
            hairChoices.AddRange(TagRegistry.GetHairUnknownChoices());
            unknownHairTagFilterChooser = new JSONStorableStringChooser("Unknown Tags", hairChoices, "", "Unknown Tags", SyncUnknownHairFilter);
            unknownHairTagFilterChooser.isStorable = false;
            unknownHairTagFilterChooser.isRestorable = false;

            List<string> clothChoices = new List<string>();
            clothChoices.Add("");
            clothChoices.AddRange(TagRegistry.GetClothingUnknownChoices());
            unknownClothingTagFilterChooser = new JSONStorableStringChooser("Unknown Tags", clothChoices, "", "Unknown Tags", SyncUnknownClothingFilter);
            unknownClothingTagFilterChooser.isStorable = false;
            unknownClothingTagFilterChooser.isRestorable = false;

            for (int i = 0; i < HairRegionTagsJsonStorable.Count; i++)
                HairRegionTagsJsonStorable[i].setJSONCallbackFunction = OnHairTagChange;
            for (int i = 0; i < HairTypeTagsJsonStorable.Count; i++)
                HairTypeTagsJsonStorable[i].setJSONCallbackFunction = OnHairTagChange;
            for (int i = 0; i < HairOtherTagsJsonStorable.Count; i++)
                HairOtherTagsJsonStorable[i].setJSONCallbackFunction = OnHairTagChange;
            for (int i = 0; i < ClothingRegionTagsJsonStorable.Count; i++)
                ClothingRegionTagsJsonStorable[i].setJSONCallbackFunction = OnClothingTagChange;
            for (int i = 0; i < ClothingTypeTagsJsonStorable.Count; i++)
                ClothingTypeTagsJsonStorable[i].setJSONCallbackFunction = OnClothingTagChange;
            for (int i = 0; i < ClothingOtherTagsJsonStorable.Count; i++)
                ClothingOtherTagsJsonStorable[i].setJSONCallbackFunction = OnClothingTagChange;

            List<string> creatorChoices = new List<string>();
            creatorChoices.Add("All");
            creatorFilterChooser = new JSONStorableStringChooser("creator", creatorChoices, _creatorFilter, "Creator", SyncCreatorFilter);
            creatorFilterChooser.isStorable = false;
            creatorFilterChooser.isRestorable = false;

            UserTagStore.EnsureLoaded();
            // 0.20.1（mockup 骨架）：左侧栏挪进主面板内部左上，加宽到 560（实机截图热调值）
            _sideContainer = CreateUIContainer(36, -106, 420, 1504);
            if (_sideContainer != null)
            {
                _sideContainer.gameObject.SetActive(true);
            }
            PrepareSidebarForShow();
        }

        void PrepareSidebarForShow()
        {
            // 每次打开浏览器都从「没有右键目标」开始：隐藏底部标签编辑条
            CloseTagEditor();
            // 新打开浏览器时清掉上一次残留的场景确认加载状态
            ClearSceneLoadConfirmState();
            // 0.20: 收起右下角依赖预览并清掉缓存（下次悬停重新算）
            ClearDependencyPreviewCache();
            if (inGame)
            {
                // Custom Scene 是本地 Saves/scene 文件：没有包目录/作者/包标签，
                // 不清掉上一次的 Path/用户标签过滤会把本地场景全部滤掉。
                _sideTab = SideTab.Tags;
                _pathFilter = null;
                _userTagFilter.Clear();
                _userTagUntagged = false;
            }
            _sidePage = 0;
            RefreshSidePanel();
        }

        // ====================== 侧栏 UI ======================

        void EnsureSideButtons()
        {
            if (_sideButtons.Count > 0 || _sideContainer == null) return;
            MVRPluginManager manager = null;
            if (SuperController.singleton != null)
            {
                Transform sp = SuperController.singleton.transform.Find("ScenePluginManager");
                if (sp != null) manager = sp.GetComponent<MVRPluginManager>();
            }
            if (manager == null || manager.configurableButtonPrefab == null) return;
            Transform prefab = manager.configurableButtonPrefab.transform;
            for (int i = 0; i < SideListMaxRows; i++)
            {
                Transform t = UnityEngine.Object.Instantiate(prefab, _sideContainer);
                if (t == null) break;
                t.gameObject.SetActive(true);
                UIDynamicButton b = t.GetComponent<UIDynamicButton>();
                if (b == null)
                {
                    UnityEngine.Object.Destroy(t.gameObject);
                    continue;
                }
                b.gameObject.SetActive(false);
                _sideButtons.Add(b);
                LayoutElement le = t.GetComponent<LayoutElement>();
                if (le == null) le = t.gameObject.AddComponent<LayoutElement>();
                _sideLayouts.Add(le);
            }
        }

        // 侧栏分组标题（纯文字，左对齐、加粗黑字，像原生右侧菜单的「分类 / 预设」）
        Text GetSideHeader(int index)
        {
            while (_sideHeaders.Count <= index)
            {
                GameObject go = new GameObject("SideHeader" + _sideHeaders.Count, typeof(RectTransform));
                RectTransform rt = go.GetComponent<RectTransform>();
                rt.SetParent(_sideContainer, false);
                rt.localScale = Vector3.one;
                rt.localRotation = Quaternion.identity;
                Text t = go.AddComponent<Text>();
                Font f = VamHookPlugin.GetUIFont();
                if (f == null) f = Resources.GetBuiltinResource<Font>("Arial.ttf");
                t.font = f;
                t.fontSize = 30;
                t.fontStyle = FontStyle.Bold;
                t.color = new Color(0.06f, 0.06f, 0.06f, 1f);
                t.alignment = TextAnchor.MiddleLeft;
                t.resizeTextForBestFit = true;
                t.resizeTextMinSize = 14;
                t.resizeTextMaxSize = 30;
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                t.verticalOverflow = VerticalWrapMode.Truncate;
                t.raycastTarget = false;
                t.supportRichText = false;
                LayoutElement le = go.AddComponent<LayoutElement>();
                le.preferredHeight = 40f;
                le.minHeight = 40f;
                le.preferredWidth = 400f;
                le.minWidth = 100f;
                le.flexibleWidth = 0f;
                go.SetActive(false);
                _sideHeaders.Add(t);
            }
            return _sideHeaders[index];
        }

        static SideRow HeaderRow(string label)
        {
            SideRow row = new SideRow();
            row.Label = label;
            row.Click = null;
            return row;
        }

        static SideRow ButtonRow(string label, Action click)
        {
            SideRow row = new SideRow();
            row.Label = label;
            row.Click = click;
            return row;
        }

        static SideRow SpacerRow()
        {
            SideRow row = new SideRow();
            row.Label = "";
            row.IsSpacer = true;
            return row;
        }

        // 标签按钮：两列排布（相邻两个 Half 行并到同一行）
        static SideRow TagHalfRow(string label, Action click)
        {
            SideRow row = new SideRow();
            row.Label = label;
            row.Click = click;
            row.Half = true;
            return row;
        }

        // 把连续的 Half（标签按钮）行两两配成一行：两列排布；落单的仍只占左半格
        static List<SideRow> BuildPairRows(List<SideRow> rows)
        {
            List<SideRow> result = new List<SideRow>();
            if (rows == null) return result;
            for (int i = 0; i < rows.Count; i++)
            {
                SideRow r = rows[i];
                if (r.Half && r.Second == null)
                {
                    SideRow pair = new SideRow();
                    pair.Label = r.Label;
                    pair.Click = r.Click;
                    pair.Half = true;
                    if (i + 1 < rows.Count && rows[i + 1].Half && rows[i + 1].Second == null)
                    {
                        pair.Second = rows[++i];
                    }
                    result.Add(pair);
                }
                else
                {
                    result.Add(r);
                }
            }
            return result;
        }

        // 两列标签行的行容器（横向布局，两个按钮平分宽度）
        RectTransform GetSidePairContainer(int index)
        {
            while (_sidePairContainers.Count <= index)
            {
                GameObject go = new GameObject("SidePairRow" + _sidePairContainers.Count, typeof(RectTransform));
                RectTransform rt = go.GetComponent<RectTransform>();
                rt.SetParent(_sideContainer, false);
                rt.localScale = Vector3.one;
                rt.localRotation = Quaternion.identity;
                HorizontalLayoutGroup h = go.AddComponent<HorizontalLayoutGroup>();
                h.padding = new RectOffset(0, 0, 0, 0);
                h.spacing = 4f;
                h.childAlignment = TextAnchor.MiddleLeft;
                h.childControlWidth = true;
                h.childControlHeight = true;
                h.childForceExpandWidth = true;
                h.childForceExpandHeight = false;
                LayoutElement le = go.AddComponent<LayoutElement>();
                le.preferredHeight = 48f;
                le.minHeight = 48f;
                le.preferredWidth = 550f;
                le.minWidth = 120f;
                le.flexibleWidth = 1f;
                if (index == 0)
                {
                    // 作者/标签/路径 的浅暖灰圆角轨道（选中项是上面的白色圆角块）
                    Image track = go.AddComponent<Image>();
                    UiTheme.StyleImage(track, UiTheme.TabTrackBg, Color.white);
                    track.raycastTarget = false;
                    h.padding = new RectOffset(6, 6, 5, 5);
                    h.spacing = 4f;
                }
                go.SetActive(false);
                _sidePairContainers.Add(rt);
            }
            return _sidePairContainers[index];
        }

        // 两列标签按钮的文字用小一号并自动缩小，避免长标签在 200 宽里溢出；单列按钮恢复默认字号
        void StyleSideButtonText(UIDynamicButton b, bool half)
        {
            if (b == null) return;
            Text t = null;
            try { t = b.buttonText; } catch { t = null; }
            if (t == null)
            {
                Transform tt = b.transform.Find("Text");
                if (tt != null) t = tt.GetComponent<Text>();
            }
            if (t == null) return;
            if (half)
            {
                t.fontSize = 24;
                t.resizeTextForBestFit = true;
                t.resizeTextMinSize = 11;
                t.resizeTextMaxSize = 24;
            }
            else
            {
                t.fontSize = 28;
                t.resizeTextForBestFit = false;
            }
        }

        void BindSideButton(UIDynamicButton b, SideRow row)
        {
            Button button = b != null ? b.button : null;
            if (button == null || row == null) return;
            button.onClick.RemoveAllListeners();
            button.interactable = true;
            Action click = row.Click;
            button.onClick.AddListener(delegate { click(); });
        }

        void RefreshSidePanel()
        {
            if (_sideContainer == null) return;
            EnsureSideButtons();
            if (_sideButtons.Count == 0) return;
            VerticalLayoutGroup vlg = _sideContainer.GetComponent<VerticalLayoutGroup>();
            if (vlg != null && Mathf.Abs(vlg.spacing - SkinSidebarSpacing) > 0.01f) vlg.spacing = SkinSidebarSpacing;

            if (inGame && _sideTab != SideTab.Tags) _sideTab = SideTab.Tags;

            // 三个筛选页签统一成同一套结构和逻辑：
            //   常驻区（不参与分页）：`筛选` 标题 + 作者/标签/路径 三个窄按钮
            //                        + 当前维度的 `全部`（/ 当前类别 / 上级）行
            //                        + 当前生效的筛选条件行（作者：.. ×、标签：.. × …）
            //   间隙行
            //   二级区标题：作者 / 标签 / 目录
            //   二级列表（作者列表 / 标签选项 / 目录列表，分页）
            List<SideRow> pinned = new List<SideRow>();
            List<SideRow> footer = new List<SideRow>(); // 预设分组：按 mockup 放到作者列表下面
            if (!inGame)
            {
                // 0.20.1（mockup 骨架）：三个页签排成一行：作者｜标签｜路径
                List<SideRow> tabRows = new List<SideRow>();
                AddTabRow(tabRows, "作者", SideTab.Author);
                AddTabRow(tabRows, "标签", SideTab.Tags);
                AddTabRow(tabRows, "路径", SideTab.Path);
                if (tabRows.Count == 3)
                {
                    tabRows[0].Second = tabRows[1];
                    tabRows[0].Third = tabRows[2];
                    pinned.Add(tabRows[0]);
                }
                else
                {
                    pinned.AddRange(BuildPairRows(tabRows));
                }
                // 0.20: 筛选预设（保存 / 应用 / 管理）。最多常驻显示 3 个，其余到「预设管理」里删。
                List<FilterPreset> presets = FilterPresetStore.GetAll();
                footer.Add(HeaderRow("预设 · " + presets.Count));
                int presetShown = Math.Min(presets.Count, PresetMaxRows);
                for (int pi = 0; pi < presetShown; pi++)
                {
                    FilterPreset captured = presets[pi];
                    footer.Add(ButtonRow((IsPresetActive(captured) ? "> " : "▶ ") + captured.Name, delegate
                    {
                        ApplyPreset(captured);
                    }));
                }
                if (presets.Count > presetShown)
                {
                    footer.Add(HeaderRow("…还有 " + (presets.Count - presetShown) + " 个预设，点下方管理"));
                }
                footer.Add(ButtonRow(presets.Count == 0 ? "保存当前筛选…" : "预设管理（保存 / 删除）…", OpenPresetBar));
            }

            List<SideRow> content;
            if (_sideTab == SideTab.Tags) content = BuildTagRows(inGame ? null : pinned);
            else if (_sideTab == SideTab.Path) content = BuildPathRows(pinned);
            else content = BuildAuthorRows(pinned);
            // 标签按钮两列排布：连续的 Half 行两两并成一行
            content = BuildPairRows(content);

            AddActiveFilterRows(pinned);

            List<SideRow> display = new List<SideRow>(pinned);
            if (pinned.Count > 0) display.Add(SpacerRow()); // 常驻区与二级列表之间的间隙行
            // 二级区标题：作者 / 标签 / 目录（三个页签统一：在间隙下面、二级列表正上方）
            if (!inGame)
            {
                string sectionTitle = _sideTab == SideTab.Tags ? "标签" : (_sideTab == SideTab.Path ? "目录" : "作者");
                display.Add(HeaderRow(sectionTitle));
            }

            int maxContent = SideListMaxRows - display.Count - footer.Count;
            if (maxContent < 1) maxContent = 1;
            if (content.Count <= maxContent)
            {
                display.AddRange(content);
                _sidePage = 0;
            }
            else
            {
                int pageSize = maxContent - 2;
                if (pageSize < 1) pageSize = 1;
                int pages = (content.Count + pageSize - 1) / pageSize;
                if (_sidePage < 0) _sidePage = 0;
                if (_sidePage >= pages) _sidePage = pages - 1;
                int start = _sidePage * pageSize;
                int end = Math.Min(content.Count, start + pageSize);
                for (int i = start; i < end; i++) display.Add(content[i]);
                if (_sidePage > 0)
                {
                    int delta = -1;
                    display.Add(ButtonRow("上一页", delegate { OnSidePageDelta(delta); }));
                }
                if (_sidePage < pages - 1)
                {
                    int delta = 1;
                    display.Add(ButtonRow("下一页", delegate { OnSidePageDelta(delta); }));
                }
            }
            display.AddRange(footer);

            int buttonIndex = 0;
            int headerIndex = 0;
            int pairIndex = 0;
            List<Transform> order = new List<Transform>();
            for (int i = 0; i < display.Count; i++)
            {
                SideRow row = display[i];
                if (row.Click == null)
                {
                    // 分组标题 / 提示文字：纯文字行
                    Text ht = GetSideHeader(headerIndex++);
                    ht.gameObject.SetActive(true);
                    ht.text = row.Label ?? "";
                    ht.color = UiTheme.Ink;
                    LayoutElement hle = ht.GetComponent<LayoutElement>();
                    if (hle != null)
                    {
                        float hh = row.IsSpacer ? 22f : 40f;
                        hle.preferredHeight = hh;
                        hle.minHeight = hh;
                    }
                    order.Add(ht.transform);
                }
                else if (row.Half)
                {
                    // 两列标签行：一个横向行容器里放左/右两个按钮（右格可为空）
                    RectTransform pc = GetSidePairContainer(pairIndex++);
                    pc.gameObject.SetActive(true);
                    LayoutElement ple = pc.GetComponent<LayoutElement>();
                    if (ple != null)
                    {
                        ple.preferredHeight = 48f;
                        ple.minHeight = 48f;
                        ple.preferredWidth = 550f;
                        ple.flexibleWidth = 1f;
                    }
                    if (buttonIndex >= _sideButtons.Count) break;
                    UIDynamicButton lb = _sideButtons[buttonIndex];
                    LayoutElement lle = buttonIndex < _sideLayouts.Count ? _sideLayouts[buttonIndex] : null;
                    buttonIndex++;
                    lb.gameObject.SetActive(true);
                    lb.transform.SetParent(pc, false);
                    lb.label = row.Label;
                    if (lle != null)
                    {
                        lle.preferredHeight = 48f;
                        lle.minHeight = 48f;
                        lle.preferredWidth = 200f;
                        lle.flexibleWidth = row.Second != null ? 1f : 0f;
                        lle.minWidth = 100f;
                    }
                    StyleSideButtonText(lb, true);
                    BindSideButton(lb, row);
                    bool lbSel = row.Third != null ? (row.Label == ActiveSideTabLabel()) : row.Label.StartsWith(">");
                    UiTheme.StyleLeftButton(lb, row.Third != null, lbSel);
                    if (row.Second != null && buttonIndex < _sideButtons.Count)
                    {
                        UIDynamicButton rb = _sideButtons[buttonIndex];
                        LayoutElement rle = buttonIndex < _sideLayouts.Count ? _sideLayouts[buttonIndex] : null;
                        buttonIndex++;
                        rb.gameObject.SetActive(true);
                        rb.transform.SetParent(pc, false);
                        rb.label = row.Second.Label;
                        if (rle != null)
                        {
                            rle.preferredHeight = 48f;
                            rle.minHeight = 48f;
                            rle.preferredWidth = 200f;
                            rle.flexibleWidth = 1f;
                            rle.minWidth = 100f;
                        }
                        StyleSideButtonText(rb, true);
                        BindSideButton(rb, row.Second);
                        bool rbSel = row.Third != null ? (row.Second.Label == ActiveSideTabLabel()) : row.Second.Label.StartsWith(">");
                        UiTheme.StyleLeftButton(rb, row.Third != null, rbSel);
                    }
                    if (row.Third != null && buttonIndex < _sideButtons.Count)
                    {
                        UIDynamicButton tb = _sideButtons[buttonIndex];
                        LayoutElement tle = buttonIndex < _sideLayouts.Count ? _sideLayouts[buttonIndex] : null;
                        buttonIndex++;
                        tb.gameObject.SetActive(true);
                        tb.transform.SetParent(pc, false);
                        tb.label = row.Third.Label;
                        if (tle != null)
                        {
                            tle.preferredHeight = 48f;
                            tle.minHeight = 48f;
                            tle.preferredWidth = 200f;
                            tle.flexibleWidth = 1f;
                            tle.minWidth = 100f;
                        }
                        StyleSideButtonText(tb, true);
                        BindSideButton(tb, row.Third);
                        UiTheme.StyleLeftButton(tb, true, row.Third.Label == ActiveSideTabLabel());
                    }
                    order.Add(pc.transform);
                }
                else
                {
                    if (buttonIndex >= _sideButtons.Count) break;
                    UIDynamicButton b = _sideButtons[buttonIndex];
                    LayoutElement ble = buttonIndex < _sideLayouts.Count ? _sideLayouts[buttonIndex] : null;
                    buttonIndex++;
                    b.gameObject.SetActive(true);
                    // 上一轮可能放在两列行容器里，单列行要挂回主容器
                    if (b.transform.parent != _sideContainer) b.transform.SetParent(_sideContainer, false);
                    b.label = row.Label;
                    if (ble != null)
                    {
                        // 统一行高（原预制体 80 太高，28 行放不下）、统一宽度（全宽，撑满侧栏）
                        ble.preferredHeight = 48f;
                        ble.minHeight = 48f;
                        ble.preferredWidth = 550f;
                        ble.flexibleWidth = 1f;
                        ble.minWidth = 120f;
                    }
                    StyleSideButtonText(b, false);
                    BindSideButton(b, row);
                    UiTheme.StyleLeftButton(b, false, row.Label.StartsWith(">"));
                    order.Add(b.transform);
                }
            }
            for (int i = buttonIndex; i < _sideButtons.Count; i++)
            {
                if (_sideButtons[i].gameObject.activeSelf) _sideButtons[i].gameObject.SetActive(false);
            }
            for (int i = headerIndex; i < _sideHeaders.Count; i++)
            {
                if (_sideHeaders[i].gameObject.activeSelf) _sideHeaders[i].gameObject.SetActive(false);
            }
            for (int i = pairIndex; i < _sidePairContainers.Count; i++)
            {
                if (_sidePairContainers[i].gameObject.activeSelf) _sidePairContainers[i].gameObject.SetActive(false);
            }
            ApplySideOrderWithGaps(order);
        }

        string ActiveSideTabLabel()
        {
            if (_sideTab == SideTab.Tags) return "标签";
            if (_sideTab == SideTab.Path) return "路径";
            return "作者";
        }

        // 左侧栏分组间隔：用预分配的 SideGapRow 行（高 7）配合 VerticalLayoutGroup spacing=3，
        // 组成标题上方 13 / 标题到第一项 13 / 普通按钮之间 3；完全在 RefreshSidePanel 内同步完成，无逐帧修正。
        void ApplySideOrderWithGaps(List<Transform> order)
        {
            if (_sideContainer == null) return;
            List<Transform> rows = new List<Transform>(order.Count);
            for (int i = 0; i < order.Count; i++)
            {
                Transform tr = order[i];
                if (tr == null) continue;
                Text t = tr.GetComponent<Text>();
                if (t != null && string.IsNullOrEmpty(t.text))
                {
                    // 旧的空白 SpacerRow 由统一的分组间隔行替代
                    if (tr.gameObject.activeSelf) tr.gameObject.SetActive(false);
                    continue;
                }
                rows.Add(tr);
            }
            float gapH = Mathf.Max(0f, SkinSidebarHeaderGap - 2f * SkinSidebarSpacing);
            List<Transform> final = new List<Transform>(rows.Count + 8);
            int gapIndex = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                bool isHeader = rows[i].GetComponent<Text>() != null;
                if (isHeader && i > 0 && gapH > 0.01f) final.Add(GetSideGapRow(gapIndex++, gapH));
                final.Add(rows[i]);
                if (isHeader && i + 1 < rows.Count && gapH > 0.01f && rows[i + 1].GetComponent<Text>() == null)
                    final.Add(GetSideGapRow(gapIndex++, gapH));
            }
            for (int i = gapIndex; i < _sideGapRows.Count; i++)
            {
                RectTransform rt = _sideGapRows[i];
                if (rt != null && rt.gameObject.activeSelf) rt.gameObject.SetActive(false);
            }
            for (int i = 0; i < final.Count; i++) final[i].SetAsLastSibling();
        }

        Transform GetSideGapRow(int index, float height)
        {
            while (_sideGapRows.Count <= index)
            {
                GameObject go = new GameObject("SideGapRow" + _sideGapRows.Count, typeof(RectTransform));
                RectTransform rt = go.GetComponent<RectTransform>();
                rt.SetParent(_sideContainer, false);
                rt.localScale = Vector3.one;
                rt.localRotation = Quaternion.identity;
                LayoutElement le = go.AddComponent<LayoutElement>();
                le.preferredWidth = 0f;
                le.minWidth = 0f;
                le.flexibleWidth = 1f;
                le.preferredHeight = height;
                le.minHeight = height;
                le.flexibleHeight = 0f;
                go.SetActive(false);
                _sideGapRows.Add(rt);
            }
            RectTransform gap = _sideGapRows[index];
            LayoutElement gle = gap.GetComponent<LayoutElement>();
            if (gle != null)
            {
                gle.preferredHeight = height;
                gle.minHeight = height;
            }
            if (!gap.gameObject.activeSelf) gap.gameObject.SetActive(true);
            return gap.transform;
        }

        // 当前生效的筛选条件：常驻显示在页签下方（切换页签、翻页都看得到），点一下“×”清除该项。
        void AddActiveFilterRows(List<SideRow> pinned)
        {
            if (inGame) return;
            List<string> native = SelectedNativeTagNames();
            bool hasCreator = _creatorFilter != "All" && !string.IsNullOrEmpty(_creatorFilter);
            bool hasPath = _pathFilter != null;
            bool hasUserTag = _userTagFilter.Count > 0 || _userTagUntagged;
            if (!hasCreator && !hasPath && !hasUserTag && native.Count == 0) return;
            // 0.20.1（mockup 骨架）：生效的筛选条件集中放在「当前筛选」小标题下面
            pinned.Add(HeaderRow("当前筛选"));
            if (hasCreator)
            {
                string creator = CreatorNameFromFilter(_creatorFilter);
                pinned.Add(ButtonRow("作者：" + creator + "  ×", delegate
                {
                    _creatorFilter = "All";
                    if (creatorFilterChooser != null) creatorFilterChooser.valNoCallback = "All";
                    ResetDisplayedPage();
                    RefreshSidePanel();
                }));
            }
            if (hasPath)
            {
                string title = _pathFilter.Length == 0 ? "(根目录)" : _pathFilter;
                pinned.Add(ButtonRow("路径：" + title + "  ×", delegate
                {
                    _pathFilter = null;
                    _sidePage = 0;
                    ResetDisplayedPage();
                    RefreshSidePanel();
                }));
            }
            if (_userTagFilter.Count > 0)
            {
                List<string> selectedTags = new List<string>(_userTagFilter);
                selectedTags.Sort(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < selectedTags.Count; i++)
                {
                    string t = selectedTags[i];
                    pinned.Add(ButtonRow("标签：" + t + "  ×", delegate
                    {
                        _userTagFilter.Remove(t);
                        ResetDisplayedPage();
                        RefreshSidePanel();
                    }));
                }
            }
            if (_userTagUntagged)
            {
                pinned.Add(ButtonRow("标签：未打标签  ×", delegate
                {
                    _userTagUntagged = false;
                    ResetDisplayedPage();
                    RefreshSidePanel();
                }));
            }
            // 原生标签逐个常驻、逐个删除（之前是合并成一行「原生标签：a, b ×」，点一下全清）
            for (int i = 0; i < native.Count; i++)
            {
                string nativeTag = native[i];
                pinned.Add(ButtonRow("原生标签：" + nativeTag + "  ×", delegate
                {
                    ClearNativeTagFilter(nativeTag);
                    ResetDisplayedPage();
                    RefreshSidePanel();
                }));
            }
        }

        static void CollectSelectedBoolNames(List<string> names, List<JSONStorableBool> bools)
        {
            if (bools == null) return;
            for (int i = 0; i < bools.Count; i++)
            {
                if (bools[i] != null && bools[i].val) names.Add(bools[i].name);
            }
        }

        List<string> SelectedNativeTagNames()
        {
            List<string> names = new List<string>();
            if (needFilterClothing)
            {
                CollectSelectedBoolNames(names, ClothingRegionTagsJsonStorable);
                CollectSelectedBoolNames(names, ClothingTypeTagsJsonStorable);
                CollectSelectedBoolNames(names, ClothingOtherTagsJsonStorable);
                if (unknownClothingTagFilterChooser != null && !string.IsNullOrEmpty(unknownClothingTagFilterChooser.val)) names.Add(unknownClothingTagFilterChooser.val);
            }
            else if (needFilterHair)
            {
                CollectSelectedBoolNames(names, HairRegionTagsJsonStorable);
                CollectSelectedBoolNames(names, HairTypeTagsJsonStorable);
                CollectSelectedBoolNames(names, HairOtherTagsJsonStorable);
                if (unknownHairTagFilterChooser != null && !string.IsNullOrEmpty(unknownHairTagFilterChooser.val)) names.Add(unknownHairTagFilterChooser.val);
            }
            return names;
        }

        static void ClearSelectedBoolFilters(List<JSONStorableBool> bools)
        {
            if (bools == null) return;
            for (int i = 0; i < bools.Count; i++)
            {
                if (bools[i] != null && bools[i].val) bools[i].valNoCallback = false;
            }
        }

        void ClearNativeTagFilters()
        {
            ClearSelectedBoolFilters(ClothingRegionTagsJsonStorable);
            ClearSelectedBoolFilters(ClothingTypeTagsJsonStorable);
            ClearSelectedBoolFilters(ClothingOtherTagsJsonStorable);
            ClearSelectedBoolFilters(HairRegionTagsJsonStorable);
            ClearSelectedBoolFilters(HairTypeTagsJsonStorable);
            ClearSelectedBoolFilters(HairOtherTagsJsonStorable);
            if (unknownClothingTagFilterChooser != null) unknownClothingTagFilterChooser.valNoCallback = "";
            if (unknownHairTagFilterChooser != null) unknownHairTagFilterChooser.valNoCallback = "";
        }

        static void ClearSelectedBoolFilterByName(List<JSONStorableBool> bools, string tag)
        {
            if (bools == null || string.IsNullOrEmpty(tag)) return;
            for (int i = 0; i < bools.Count; i++)
            {
                JSONStorableBool b = bools[i];
                if (b != null && b.val && string.Equals(b.name, tag, StringComparison.OrdinalIgnoreCase))
                {
                    b.valNoCallback = false;
                }
            }
        }

        // 只清掉一个已选中的原生/未知标签（常驻的单个「原生标签：xxx ×」行用）
        void ClearNativeTagFilter(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return;
            ClearSelectedBoolFilterByName(ClothingRegionTagsJsonStorable, tag);
            ClearSelectedBoolFilterByName(ClothingTypeTagsJsonStorable, tag);
            ClearSelectedBoolFilterByName(ClothingOtherTagsJsonStorable, tag);
            ClearSelectedBoolFilterByName(HairRegionTagsJsonStorable, tag);
            ClearSelectedBoolFilterByName(HairTypeTagsJsonStorable, tag);
            ClearSelectedBoolFilterByName(HairOtherTagsJsonStorable, tag);
            if (unknownClothingTagFilterChooser != null && string.Equals(unknownClothingTagFilterChooser.val, tag, StringComparison.OrdinalIgnoreCase))
            {
                unknownClothingTagFilterChooser.valNoCallback = "";
            }
            if (unknownHairTagFilterChooser != null && string.Equals(unknownHairTagFilterChooser.val, tag, StringComparison.OrdinalIgnoreCase))
            {
                unknownHairTagFilterChooser.valNoCallback = "";
            }
        }

        void OnSidePageDelta(int delta)
        {
            _sidePage += delta;
            if (_sidePage < 0) _sidePage = 0;
            RefreshSidePanel();
        }

        void AddTabRow(List<SideRow> rows, string label, SideTab tab)
        {
            SideTab t = tab;
            // 选中态由 ApplySideOrderWithGaps 之后的主题样式表示，文字不再带 "> " 前缀
            string text = label;
            // 0.20.1: 页签走两列 Half 行（横向并排）
            SideRow row = ButtonRow(text, delegate
            {
                _sideTab = t;
                _sidePage = 0;
                RefreshSidePanel();
            });
            row.Half = true;
            rows.Add(row);
        }

        List<SideRow> BuildAuthorRows(List<SideRow> pinned)
        {
            List<SideRow> rows = new List<SideRow>();
            List<string> choices = new List<string>();
            if (creatorFilterChooser != null && creatorFilterChooser.choices != null)
                choices.AddRange(creatorFilterChooser.choices);
            if (choices.Count == 0) choices.Add("All");
            for (int i = 0; i < choices.Count; i++)
            {
                string c = choices[i];
                bool selected = string.Equals(c, _creatorFilter, StringComparison.OrdinalIgnoreCase);
                bool isAll = string.Equals(c, "All", StringComparison.OrdinalIgnoreCase);
                string shown = isAll ? ("全部 (" + _sideTotal + ")") : c;
                string label = (selected ? "> " : "   ") + shown;
                SideRow row = ButtonRow(label, delegate
                {
                    _creatorFilter = c;
                    if (creatorFilterChooser != null) creatorFilterChooser.valNoCallback = c;
                    ResetDisplayedPage();
                    RefreshSidePanel();
                });
                // 0.20.1（mockup 骨架）：「全部」作为作者列表第一行（choices[0] 恒为 All），
                // 这样它会出现在「作者」小标题正下方，而不是跑到「预设」下面
                rows.Add(row);
            }
            return rows;
        }

        List<SideRow> BuildPathRows(List<SideRow> pinned)
        {
            List<SideRow> rows = new List<SideRow>();
            // “当前类别 / 全部 / 上级”固定到常驻区，不随目录列表翻页消失
            pinned.Add(HeaderRow("当前类别：" + CurrentCategoryLabel()));
            bool selectedAll = _pathFilter == null;
            pinned.Add(ButtonRow((selectedAll ? "> " : "   ") + FormatPathCountLabel("全部", _sideTotal, _sidePackageTotal), delegate
            {
                _pathFilter = null;
                _sidePage = 0;
                ResetDisplayedPage();
                RefreshSidePanel();
            }));
            if (_pathFilter != null)
            {
                string parentView = ParentFolderKey(_pathFilter);
                string title = _pathFilter.Length == 0 ? "(根目录)" : _pathFilter;
                pinned.Add(ButtonRow("← 上级    [" + title + "]", delegate
                {
                    _pathFilter = parentView;
                    _sidePage = 0;
                    ResetDisplayedPage();
                    RefreshSidePanel();
                }));
            }
            // 只列当前层级里当前类别计数 > 0 的直接子目录；顶层实时读取 AllPackages 的真实文件夹名，
            // 改名后这里立即跟着变（计数要等下一次包刷新才更新）。
            // 点一个目录才展开下一级；计数为 0 的目录（空目录、其它类别才有的目录）不生成条目。
            List<string> folders = new List<string>();
            if (_pathFilter == null)
            {
                try
                {
                    const string allDir = "AllPackages";
                    if (Directory.Exists(allDir))
                    {
                        string[] dirs = Directory.GetDirectories(allDir);
                        for (int i = 0; i < dirs.Length; i++)
                        {
                            string n = Path.GetFileName(dirs[i].TrimEnd('\\', '/'));
                            if (!string.IsNullOrEmpty(n)) folders.Add(n);
                        }
                    }
                }
                catch (Exception)
                {
                }
                int rootCount;
                if (_pathSubtreeCounts.TryGetValue("", out rootCount) && rootCount > 0) folders.Add("");
                folders.Sort(StringComparer.OrdinalIgnoreCase);
                for (int i = folders.Count - 1; i > 0; i--)
                {
                    if (string.Equals(folders[i], folders[i - 1], StringComparison.OrdinalIgnoreCase)) folders.RemoveAt(i);
                }
            }
            else
            {
                foreach (string key in _knownPackageFolders)
                {
                    string k = key;
                    int idx = k.LastIndexOf('/');
                    string parent = idx < 0 ? null : k.Substring(0, idx);
                    if (parent == _pathFilter) folders.Add(k);
                }
                folders.Sort(StringComparer.OrdinalIgnoreCase);
            }
            int shownFolders = 0;
            for (int i = 0; i < folders.Count; i++)
            {
                string key = folders[i];
                int count;
                _pathSubtreeCounts.TryGetValue(key, out count);
                if (count <= 0) continue;
                int pkgCount;
                _pathPackageCounts.TryGetValue(key, out pkgCount);
                string name;
                if (key.Length == 0) name = "(根目录)";
                else
                {
                    int slash = key.LastIndexOf('/');
                    name = slash < 0 ? key : key.Substring(slash + 1);
                }
                string label = "   " + FormatPathCountLabel(name, count, pkgCount);
                string k = key;
                rows.Add(ButtonRow(label, delegate
                {
                    _pathFilter = k;
                    _sidePage = 0;
                    ResetDisplayedPage();
                    RefreshSidePanel();
                }));
                shownFolders++;
            }
            if (shownFolders == 0) rows.Add(HeaderRow("(没有下一级目录)"));
            return rows;
        }

        void AddNativeBoolRows(List<SideRow> rows, string title, List<JSONStorableBool> bools, Dictionary<string, int> counts)
        {
            rows.Add(HeaderRow(title));
            for (int i = 0; i < bools.Count; i++)
            {
                JSONStorableBool jsb = bools[i];
                string tag = jsb.name;
                int count;
                counts.TryGetValue(tag, out count);
                string label = (jsb.val ? "[x] " : "[ ] ") + tag;
                if (tag != "unknown" && tag != "no tag") label += " (" + count + ")";
                JSONStorableBool b = jsb;
                rows.Add(TagHalfRow(label, delegate
                {
                    b.val = !b.val;
                    ResetDisplayedPage();
                    RefreshSidePanel();
                }));
            }
        }

        void AddUnknownChoiceRows(List<SideRow> rows, JSONStorableStringChooser chooser, Dictionary<string, int> counts)
        {
            if (chooser == null || chooser.choices == null) return;
            List<string> options = new List<string>();
            for (int i = 0; i < chooser.choices.Count; i++)
            {
                string s = chooser.choices[i];
                if (!string.IsNullOrEmpty(s)) options.Add(s);
            }
            if (options.Count == 0) return;
            rows.Add(HeaderRow("其它标签（来自包）"));
            string selectedVal = chooser.val;
            rows.Add(TagHalfRow((string.IsNullOrEmpty(selectedVal) ? "[x] " : "[ ] ") + "(任意)", delegate
            {
                chooser.valNoCallback = "";
                ResetDisplayedPage();
                RefreshSidePanel();
            }));
            for (int i = 0; i < options.Count; i++)
            {
                string opt = options[i];
                int count;
                counts.TryGetValue(opt, out count);
                bool selected = string.Equals(selectedVal, opt, StringComparison.OrdinalIgnoreCase);
                rows.Add(TagHalfRow((selected ? "[x] " : "[ ] ") + opt + " (" + count + ")", delegate
                {
                    chooser.valNoCallback = selected ? "" : opt;
                    ResetDisplayedPage();
                    RefreshSidePanel();
                }));
            }
        }

        void AddSingleFilterRow(List<SideRow> rows, JSONStorableBool jsb, string label)
        {
            if (jsb == null) return;
            JSONStorableBool b = jsb;
            string text = (jsb.val ? "[x] " : "[ ] ") + label;
            rows.Add(ButtonRow(text, delegate
            {
                b.val = !b.val;
                ResetDisplayedPage();
                RefreshSidePanel();
            }));
        }

        List<SideRow> BuildTagRows(List<SideRow> pinned)
        {
            // 标签维度自己的“全部”行（清掉用户标签 / 未打标签 / 原生标签 / 未知标签过滤），
            // 和作者、路径页签的 `全部` 一样固定在常驻区、不随二级列表翻页消失。
            if (pinned != null)
            {
                bool anyNative = SelectedNativeTagNames().Count > 0;
                bool tagFiltered = _userTagFilter.Count > 0 || _userTagUntagged || anyNative;
                pinned.Add(ButtonRow((tagFiltered ? "   " : "> ") + "全部 (" + _sideTotal + ")", delegate
                {
                    _userTagFilter.Clear();
                    _userTagUntagged = false;
                    ClearNativeTagFilters();
                    _sidePage = 0;
                    ResetDisplayedPage();
                    RefreshSidePanel();
                }));
            }
            List<SideRow> rows = new List<SideRow>();
            if (needFilterClothing)
            {
                rows.Add(HeaderRow("服装标签"));
                AddSingleFilterRow(rows, onlyAllowSingleFilter, "仅允许单选");
                AddNativeBoolRows(rows, "部位", ClothingRegionTagsJsonStorable, _nativeClothingTagCounts);
                AddNativeBoolRows(rows, "类型", ClothingTypeTagsJsonStorable, _nativeClothingTagCounts);
                AddNativeBoolRows(rows, "其它", ClothingOtherTagsJsonStorable, _nativeClothingTagCounts);
                AddUnknownChoiceRows(rows, unknownClothingTagFilterChooser, _nativeClothingTagCounts);
            }
            else if (needFilterHair)
            {
                rows.Add(HeaderRow("头发标签"));
                AddSingleFilterRow(rows, hairOnlyAllowSingleFilter, "仅允许单选");
                AddNativeBoolRows(rows, "部位", HairRegionTagsJsonStorable, _nativeHairTagCounts);
                AddNativeBoolRows(rows, "类型", HairTypeTagsJsonStorable, _nativeHairTagCounts);
                AddNativeBoolRows(rows, "其它", HairOtherTagsJsonStorable, _nativeHairTagCounts);
                AddUnknownChoiceRows(rows, unknownHairTagFilterChooser, _nativeHairTagCounts);
            }

            rows.Add(HeaderRow("我的标签"));
            rows.Add(ButtonRow((_userTagUntagged ? "[x] " : "[ ] ") + "未打标签", delegate
            {
                _userTagUntagged = !_userTagUntagged;
                if (_userTagUntagged) _userTagFilter.Clear();
                ResetDisplayedPage();
                RefreshSidePanel();
            }));
            rows.Add(ButtonRow("匹配：" + (_userTagAny ? "任一" : "全部"), delegate
            {
                _userTagAny = !_userTagAny;
                ResetDisplayedPage();
                RefreshSidePanel();
            }));

            List<KeyValuePair<string, int>> tags = new List<KeyValuePair<string, int>>(_userTagCounts);
            tags.Sort(delegate(KeyValuePair<string, int> a, KeyValuePair<string, int> b)
            {
                int cmp = b.Value.CompareTo(a.Value);
                if (cmp != 0) return cmp;
                return string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase);
            });
            for (int i = 0; i < tags.Count; i++)
            {
                string tag = tags[i].Key;
                bool selected = _userTagFilter.Contains(tag);
                rows.Add(TagHalfRow((selected ? "[x] " : "[ ] ") + tag + " (" + tags[i].Value + ")", delegate
                {
                    _userTagUntagged = false;
                    if (_userTagFilter.Contains(tag)) _userTagFilter.Remove(tag);
                    else _userTagFilter.Add(tag);
                    ResetDisplayedPage();
                    RefreshSidePanel();
                }));
            }
            if (tags.Count == 0) rows.Add(HeaderRow("(右键点击条目可添加标签)"));
            return rows;
        }

        // ====================== 统计/过滤 ======================

        static string GetFolderKeyFromPackagePath(string packagePath)
        {
            if (string.IsNullOrEmpty(packagePath)) return null;
            string p = packagePath.Replace('\\', '/');
            const string addonPrefix = "AddonPackages/";
            const string allPrefix = "AllPackages/";
            if (p.StartsWith(addonPrefix, StringComparison.OrdinalIgnoreCase)) p = p.Substring(addonPrefix.Length);
            else if (p.StartsWith(allPrefix, StringComparison.OrdinalIgnoreCase)) p = p.Substring(allPrefix.Length);
            int slash = p.LastIndexOf('/');
            if (slash < 0) return "";
            return p.Substring(0, slash).Trim('/');
        }

        static string ParentFolderKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            int i = key.LastIndexOf('/');
            return i < 0 ? null : key.Substring(0, i);
        }

        // _creatorFilter 由作者下拉的选项组成，格式是「作者名(数量)」。
        // 作者名本身可能带 '('（如 "foo(bar)"），所以只剥掉末尾那一组 "(纯数字)"；
        // 不符合该格式时原样返回，避免截断作者名。
        static string CreatorNameFromFilter(string filter)
        {
            if (string.IsNullOrEmpty(filter)) return filter;
            if (filter[filter.Length - 1] != ')') return filter;
            int open = filter.LastIndexOf('(');
            if (open <= 0) return filter;
            for (int i = open + 1; i < filter.Length - 1; i++)
            {
                if (filter[i] < '0' || filter[i] > '9') return filter;
            }
            return filter.Substring(0, open);
        }

        // 路径页签的计数：前面是当前类别的条目数，后面是全部包数（AllPackages + AddonPackages）。
        // 两者相同（例如「全部」类别）时只显示一个数字；不同则显示「N 项 · M 包」，
        // 避免把当前类别的条目数当成目录里的包数。
        static string FormatPathCountLabel(string name, int itemCount, int packageCount)
        {
            if (packageCount <= 0 || itemCount == packageCount) return name + " (" + itemCount + ")";
            return name + " (" + itemCount + " 项 · " + packageCount + " 包)";
        }

        // 当前右侧分类的简称，用于路径页签顶部「当前类别：xxx」提示。
        string CurrentCategoryLabel()
        {
            if (inGame) return "自定义";
            if (fileFormat == "var") return "全部";
            if (fileFormat == "json" && defaultPath == "Saves/scene") return "场景";
            if (fileFormat == "vam" && defaultPath == "Custom/Clothing") return "服装";
            if (fileFormat == "vam" && defaultPath == "Custom/Hair") return "头发";
            if (fileFormat == "json|vap" && defaultPath == "Custom/Atom/Person/Pose") return "姿势";
            if (fileFormat == "assetbundle") return "资源包";
            if (fileFormat == "vap")
            {
                if (defaultPath == "Custom/Atom/Person") return "人物预设";
                if (defaultPath == "Custom/Clothing") return "服装预设";
                if (defaultPath == "Custom/Hair") return "头发预设";
                if (defaultPath == "Custom") return "其他预设";
            }
            return string.IsNullOrEmpty(defaultPath) ? fileFormat : defaultPath;
        }

        // 条目所属的 VarPackage：
        // - 包内文件（场景/服装/姿势/资源包等类别）是 VarFileEntry.Package；
        // - 「全部」类别（format=var）的列表项是 SystemFileEntry（.var 文件本身），包挂在 package 字段上。
        static VarPackage GetPackageFromInfo(FileAndDirInfo info)
        {
            if (info == null || info.FileEntry == null) return null;
            VarFileEntry vfe = info.FileEntry as VarFileEntry;
            if (vfe != null) return vfe.Package;
            SystemFileEntry sfe = info.FileEntry as SystemFileEntry;
            if (sfe != null) return sfe.package;
            return null;
        }

        static void IncCount(Dictionary<string, int> dict, string key)
        {
            if (key == null) return;
            int c;
            dict.TryGetValue(key, out c);
            dict[key] = c + 1;
        }

        // 给目录本身及所有上级目录累加计数（与「子树计数」口径一致）。
        static void IncPathCounts(Dictionary<string, int> dict, string pk)
        {
            if (pk == null) return;
            IncCount(dict, pk);
            int pos = 0;
            while (pk.Length > 0)
            {
                int slash = pk.IndexOf('/', pos);
                if (slash < 0) break;
                IncCount(dict, pk.Substring(0, slash));
                pos = slash + 1;
            }
        }

        // 重建 cachedFiles 后调用：算 path / 用户标签 / 原生标签计数（当前类别）。
        void RebuildSidebarData()
        {
            // 0.20: 列表重建后旧的依赖预览结果作废（面板显隐由「确认加载?」状态控制，这里不主动隐藏）
            _depCache.Clear();
            _sideTotal = cachedFiles != null ? cachedFiles.Count : 0;
            _pathSubtreeCounts.Clear();
            _knownPackageFolders.Clear();
            _userTagCounts.Clear();
            _nativeClothingTagCounts.Clear();
            _nativeHairTagCounts.Clear();
            UserTagStore.EnsureLoaded();
            if (cachedFiles != null)
            {
                bool clothing = needFilterClothing;
                bool hair = needFilterHair;
                // 同一个包在这个类别里通常有很多条目（服装、贴图预设等）：目录键 / 包组 / 用户标签按包缓存，
                // 避免逐条重复解析路径、拼包组名、查字典。
                Dictionary<string, string> folderKeyCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                Dictionary<string, string> groupKeyCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                Dictionary<string, List<string>> groupTagCache = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < cachedFiles.Count; i++)
                {
                    FileAndDirInfo info = cachedFiles[i];
                    if (info == null) continue;
                    info.searchBlob = null;
                    VarFileEntry vfe = info.FileEntry != null ? info.FileEntry as VarFileEntry : null;
                    VarPackage pkg = GetPackageFromInfo(info);
                    if (pkg == null) continue;
                    string pkgPath = pkg.Path;
                    string pk;
                    if (pkgPath == null) pk = null;
                    else if (!folderKeyCache.TryGetValue(pkgPath, out pk))
                    {
                        pk = GetFolderKeyFromPackagePath(pkgPath);
                        folderKeyCache[pkgPath] = pk;
                    }
                    info.pathKey = pk;
                    if (pk != null) IncPathCounts(_pathSubtreeCounts, pk);
                    string groupKey;
                    if (pkgPath == null || !groupKeyCache.TryGetValue(pkgPath, out groupKey))
                    {
                        groupKey = UserTagStore.GetGroupKey(pkg);
                        if (pkgPath != null) groupKeyCache[pkgPath] = groupKey;
                    }
                    info.packageGroupKey = groupKey;
                    if (!string.IsNullOrEmpty(groupKey))
                    {
                        List<string> userTags;
                        if (!groupTagCache.TryGetValue(groupKey, out userTags))
                        {
                            userTags = UserTagStore.GetTags(groupKey);
                            groupTagCache[groupKey] = userTags;
                        }
                        if (userTags != null)
                        {
                            for (int t = 0; t < userTags.Count; t++) IncCount(_userTagCounts, userTags[t]);
                        }
                    }
                    if (clothing && vfe != null && vfe.ClothingTags != null)
                    {
                        for (int t = 0; t < vfe.ClothingTags.Count; t++) IncCount(_nativeClothingTagCounts, vfe.ClothingTags[t]);
                    }
                    if (hair && vfe != null && vfe.HairTags != null)
                    {
                        for (int t = 0; t < vfe.HairTags.Count; t++) IncCount(_nativeHairTagCounts, vfe.HairTags[t]);
                    }
                }
            }
            _sidePackageTotal = 0;
            if (!inGame)
            {
                Dictionary<string, VarPackage> dict = FileManager.PackagesByUid;
                if (dict != null)
                {
                    _sidePackageTotal = dict.Count;
                    DateTime stamp = FileManager.lastPackageRefreshTime;
                    // 目录包数只取决于包索引：包索引刷新时间/包数没变就复用上次结果，切类别不用重扫 2800+ 个包
                    if (!_pathIndexValid || _pathIndexCount != dict.Count || _pathIndexStamp != stamp)
                    {
                        _pathPackageCounts.Clear();
                        _knownPackageFoldersBase.Clear();
                        foreach (KeyValuePair<string, VarPackage> kv in dict)
                        {
                            VarPackage pkg = kv.Value;
                            if (pkg == null) continue;
                            string pk = GetFolderKeyFromPackagePath(pkg.Path);
                            if (pk == null) continue;
                            _knownPackageFoldersBase.Add(pk);
                            IncPathCounts(_pathPackageCounts, pk);
                        }
                        _pathIndexValid = true;
                        _pathIndexCount = dict.Count;
                        _pathIndexStamp = stamp;
                    }
                    _knownPackageFolders.UnionWith(_knownPackageFoldersBase);
                    _knownPackageFolders.UnionWith(_pathPackageCounts.Keys);
                }
            }
            foreach (string key in _pathSubtreeCounts.Keys)
            {
                if (key != null) _knownPackageFolders.Add(key);
            }
            // 目录过滤在当前类别下已不存在、或计数为 0 时，自动退回上一级，
            // 直到落到有包的目录（或「全部」），避免切类别后停在空目录过滤里。
            while (_pathFilter != null)
            {
                int filterCount;
                if (_knownPackageFolders.Contains(_pathFilter)
                    && _pathSubtreeCounts.TryGetValue(_pathFilter, out filterCount) && filterCount > 0)
                {
                    break;
                }
                _pathFilter = ParentFolderKey(_pathFilter);
                _sidePage = 0;
            }
            RefreshSidePanel();
        }

        bool MatchesPathFilter(FileAndDirInfo info)
        {
            if (_pathFilter == null) return true;
            string key = info != null ? info.pathKey : null;
            if (key == null) key = "";
            if (_pathFilter.Length == 0) return key.Length == 0;
            if (key.Length == 0) return false;
            return key.Equals(_pathFilter, StringComparison.OrdinalIgnoreCase)
                || key.StartsWith(_pathFilter + "/", StringComparison.OrdinalIgnoreCase);
        }

        static bool ListContainsIgnoreCase(List<string> list, string value)
        {
            if (list == null) return false;
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], value, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        bool MatchesUserTagFilter(FileAndDirInfo info)
        {
            if (_userTagFilter.Count == 0 && !_userTagUntagged) return true;
            List<string> tags = info != null ? UserTagStore.GetTags(info.packageGroupKey) : null;
            if (_userTagUntagged) return tags == null || tags.Count == 0;
            if (tags == null || tags.Count == 0) return false;
            if (_userTagAny)
            {
                for (int i = 0; i < tags.Count; i++)
                {
                    if (_userTagFilter.Contains(tags[i])) return true;
                }
                return false;
            }
            foreach (string want in _userTagFilter)
            {
                if (!ListContainsIgnoreCase(tags, want)) return false;
            }
            return true;
        }

        // ====================== 搜索 ======================

        void ParseSearchQuery()
        {
            List<string> includes = new List<string>();
            List<string> excludes = new List<string>();
            if (!string.IsNullOrEmpty(search))
            {
                StringBuilder sb = new StringBuilder();
                bool quote = false;
                for (int i = 0; i <= search.Length; i++)
                {
                    char c = i < search.Length ? search[i] : ' ';
                    if (i < search.Length && c == '"')
                    {
                        quote = !quote;
                        continue;
                    }
                    if (!quote && (i == search.Length || char.IsWhiteSpace(c)))
                    {
                        if (sb.Length > 0)
                        {
                            string token = sb.ToString().ToLowerInvariant();
                            sb.Length = 0;
                            if (token.Length > 1 && token[0] == '-') excludes.Add(token.Substring(1));
                            else includes.Add(token);
                        }
                        continue;
                    }
                    if (i < search.Length) sb.Append(c);
                }
            }
            _searchIncludes = includes.ToArray();
            _searchExcludes = excludes.ToArray();
        }

        string BuildSearchBlob(FileAndDirInfo info)
        {
            StringBuilder sb = new StringBuilder(160);
            if (info != null)
            {
                sb.Append(info.Name).Append('\n');
                sb.Append(info.FullName).Append('\n');
                if (!string.IsNullOrEmpty(info.pathKey)) sb.Append(info.pathKey).Append('\n');
                if (!string.IsNullOrEmpty(info.packageGroupKey)) sb.Append(info.packageGroupKey).Append('\n');
                VarFileEntry vfe = info.FileEntry != null ? info.FileEntry as VarFileEntry : null;
                VarPackage pkg = GetPackageFromInfo(info);
                if (vfe != null)
                {
                    sb.Append(vfe.InternalPath).Append('\n');
                    if (vfe.ClothingTags != null)
                    {
                        for (int i = 0; i < vfe.ClothingTags.Count; i++) sb.Append(vfe.ClothingTags[i]).Append('\n');
                    }
                    if (vfe.HairTags != null)
                    {
                        for (int i = 0; i < vfe.HairTags.Count; i++) sb.Append(vfe.HairTags[i]).Append('\n');
                    }
                }
                if (pkg != null)
                {
                    sb.Append(pkg.Uid).Append('\n');
                    sb.Append(pkg.Path).Append('\n');
                    // 「全部」类别只有包本身，没有单个文件的标签；把包级原生标签也放进搜索串
                    if (pkg.ClothingTags != null)
                    {
                        for (int i = 0; i < pkg.ClothingTags.Count; i++) sb.Append(pkg.ClothingTags[i]).Append('\n');
                    }
                    if (pkg.HairTags != null)
                    {
                        for (int i = 0; i < pkg.HairTags.Count; i++) sb.Append(pkg.HairTags[i]).Append('\n');
                    }
                }
                List<string> tags = UserTagStore.GetTags(info.packageGroupKey);
                if (tags != null)
                {
                    for (int i = 0; i < tags.Count; i++) sb.Append(tags[i]).Append('\n');
                }
            }
            return sb.ToString().ToLowerInvariant();
        }

        bool MatchesSearch(FileAndDirInfo info)
        {
            if ((_searchIncludes == null || _searchIncludes.Length == 0)
                && (_searchExcludes == null || _searchExcludes.Length == 0)) return true;
            string hay = info != null ? info.searchBlob : null;
            if (hay == null && info != null)
            {
                hay = BuildSearchBlob(info);
                info.searchBlob = hay;
            }
            if (hay == null) return false;
            if (_searchIncludes != null)
            {
                for (int i = 0; i < _searchIncludes.Length; i++)
                {
                    if (hay.IndexOf(_searchIncludes[i], StringComparison.Ordinal) < 0) return false;
                }
            }
            if (_searchExcludes != null)
            {
                for (int i = 0; i < _searchExcludes.Length; i++)
                {
                    if (hay.IndexOf(_searchExcludes[i], StringComparison.Ordinal) >= 0) return false;
                }
            }
            return true;
        }

        // ====================== 用户标签编辑 ======================

        public void OpenTagEditorForPath(string fullPath)
        {
            if (cachedFiles == null || string.IsNullOrEmpty(fullPath)) return;
            // 0.20: 标签编辑条与预设管理条共用同一个底部编辑条容器，打开标签编辑时先关掉预设条
            if (_presetBarOpen)
            {
                _presetBarOpen = false;
                _presetDraft = "";
            }
            for (int i = 0; i < cachedFiles.Count; i++)
            {
                FileAndDirInfo info = cachedFiles[i];
                if (info == null || !string.Equals(info.FullName, fullPath, StringComparison.OrdinalIgnoreCase)) continue;
                VarPackage pkg = GetPackageFromInfo(info);
                if (pkg == null) return;
                string group = UserTagStore.GetGroupKey(pkg);
                if (string.IsNullOrEmpty(group)) return;
                string title = pkg.Creator + "." + pkg.Name;
                bool sameTarget = _tagEditorOpen && string.Equals(_tagEditorGroup, group, StringComparison.OrdinalIgnoreCase);
                _tagEditorGroup = group;
                _tagEditorTitle = title;
                _tagEditorOpen = true;
                if (!sameTarget)
                {
                    _tagEditorDraft = "";
                    _tagEditorCurPage = 0;
                    _tagEditorAvailPage = 0;
                }
                LogUtil.LogVerbose("[var browser] right-click tag editor target: " + title);
                // 右键后编辑条直接出现在底部「取消」那一栏里
                RefreshTagEditorBar();
                return;
            }
        }

        void CloseTagEditor()
        {
            _tagEditorOpen = false;
            // 0.20: 预设管理条也一并收起
            _presetBarOpen = false;
            _presetDraft = "";
            _presetBarPage = 0;
            _tagEditorGroup = null;
            _tagEditorTitle = "";
            _tagEditorDraft = "";
            _tagEditorCurPage = 0;
            _tagEditorAvailPage = 0;
            if (_tagEditorInput != null) _tagEditorInput.text = "";
            _tagEditorInput = null;
            if (_tagEditorBar != null) _tagEditorBar.gameObject.SetActive(false);
        }

        void RefreshAfterTagEdit()
        {
            // 重算用户标签计数并重建侧栏，编辑后「我的标签」立即反映新增/移除的标签
            RebuildSidebarData();
            ResetDisplayedPage();
            RefreshTagEditorBar();
        }

        void OnTagEditorAddClicked()
        {
            if (string.IsNullOrEmpty(_tagEditorGroup)) return;
            string tag = _tagEditorInput != null ? _tagEditorInput.text : null;
            if (string.IsNullOrEmpty(tag)) return;
            bool added = UserTagStore.AddTag(_tagEditorGroup, tag);
            _tagEditorDraft = "";
            if (_tagEditorInput != null) _tagEditorInput.text = "";
            if (added) RefreshAfterTagEdit();
        }

        void OnTagEditorRemoveClicked(string tag)
        {
            if (string.IsNullOrEmpty(_tagEditorGroup)) return;
            if (UserTagStore.RemoveTag(_tagEditorGroup, tag)) RefreshAfterTagEdit();
        }

        void OnTagEditorAddExistingClicked(string tag)
        {
            if (string.IsNullOrEmpty(_tagEditorGroup)) return;
            if (UserTagStore.AddTag(_tagEditorGroup, tag)) RefreshAfterTagEdit();
        }

        void OnTagEditorPageDelta(bool current, int delta)
        {
            if (current) _tagEditorCurPage += delta;
            else _tagEditorAvailPage += delta;
            RefreshTagEditorBar();
        }

        Text CreateTagEditorText(Transform parent, string name, string text, int fontSize, Color color, float x, float y, float w, float h, TextAnchor align, bool bestFit)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            Text t = go.AddComponent<Text>();
            Font f = VamHookPlugin.GetUIFont();
            if (f == null) f = Resources.GetBuiltinResource<Font>("Arial.ttf");
            t.font = f;
            t.fontSize = fontSize;
            t.color = color;
            t.alignment = align;
            t.supportRichText = false;
            t.raycastTarget = false;
            if (bestFit)
            {
                t.resizeTextForBestFit = true;
                t.resizeTextMinSize = 10;
                t.resizeTextMaxSize = fontSize;
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                t.verticalOverflow = VerticalWrapMode.Truncate;
            }
            else
            {
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.verticalOverflow = VerticalWrapMode.Overflow;
            }
            t.text = text;
            return t;
        }

        // 克隆原生「取消」按钮来当编辑条里的按钮（同款底图/文字样式），文字统一换成中文字体。
        Button CreateTagEditorButton(Transform parent, string name, string label, float x, float y, float w, float h, Action onClick)
        {
            if (cancelButton == null) return null;
            GameObject go = UnityEngine.Object.Instantiate(cancelButton.gameObject, parent);
            if (go == null) return null;
            go.name = name;
            go.SetActive(true);
            RectTransform rt = go.transform as RectTransform;
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(x, -y);
                rt.sizeDelta = new Vector2(w, h);
                rt.localScale = Vector3.one;
                rt.localRotation = Quaternion.identity;
            }
            Transform textTransform = go.transform.Find("Text");
            if (textTransform != null)
            {
                Text t = textTransform.GetComponent<Text>();
                if (t != null)
                {
                    Font f = VamHookPlugin.GetUIFont();
                    if (f != null) t.font = f;
                    t.color = TagEditorTextColor;
                    t.fontSize = TagEditorTextSize;
                    t.resizeTextForBestFit = true;
                    t.resizeTextMinSize = 9;
                    t.resizeTextMaxSize = TagEditorTextSize;
                    t.horizontalOverflow = HorizontalWrapMode.Wrap;
                    t.verticalOverflow = VerticalWrapMode.Truncate;
                    t.raycastTarget = false;
                    t.text = label;
                }
            }
            Button b = go.GetComponent<Button>();
            if (b != null)
            {
                b.onClick.RemoveAllListeners();
                if (onClick != null) b.onClick.AddListener(delegate { onClick(); });
            }
            return b;
        }

        // 克隆原生重命名输入框（RenameCanvas/RenameField）来当「新标签」输入框。
        InputField CreateTagEditorInput(Transform parent, float x, float y, float w, float h, string placeholderText, string initialText, Action<string> onChanged, Action onSubmit)
        {
            if (window == null) return null;
            Transform renameField = window.transform.Find("RenameCanvas/RenameField");
            if (renameField == null)
            {
                LogUtil.LogWarning("[var browser] RenameCanvas/RenameField not found, new-tag input unavailable");
                return null;
            }
            GameObject go = UnityEngine.Object.Instantiate(renameField.gameObject, parent);
            if (go == null) return null;
            go.name = "TagEditorInput";
            go.SetActive(true);
            Transform oldCancel = go.transform.Find("CancelButton");
            if (oldCancel != null) { oldCancel.gameObject.SetActive(false); UnityEngine.Object.Destroy(oldCancel.gameObject); }
            Transform oldRename = go.transform.Find("RenameButton");
            if (oldRename != null) { oldRename.gameObject.SetActive(false); UnityEngine.Object.Destroy(oldRename.gameObject); }
            RectTransform rt = go.transform as RectTransform;
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(x, -y);
                rt.sizeDelta = new Vector2(w, h);
                rt.localScale = Vector3.one;
                rt.localRotation = Quaternion.identity;
            }
            Font f = VamHookPlugin.GetUIFont();
            Transform ph = go.transform.Find("Placeholder");
            if (ph != null)
            {
                // 原生重命名框很宽，子文本靠 sizeDelta=-185 撑开；这里只有 212 宽，
                // 不改子文本 RectTransform 的话宽度只剩 27px，中文会一个字一行竖着排。
                RectTransform prt = ph as RectTransform;
                if (prt != null)
                {
                    prt.anchorMin = Vector2.zero;
                    prt.anchorMax = Vector2.one;
                    prt.pivot = new Vector2(0.5f, 0.5f);
                    prt.offsetMin = new Vector2(10f, 0f);
                    prt.offsetMax = new Vector2(-10f, 0f);
                }
                Text t = ph.GetComponent<Text>();
                if (t != null)
                {
                    if (f != null) t.font = f;
                    t.fontSize = 22;
                    t.fontStyle = FontStyle.Normal;
                    t.alignment = TextAnchor.MiddleLeft;
                    t.horizontalOverflow = HorizontalWrapMode.Overflow;
                    t.verticalOverflow = VerticalWrapMode.Overflow;
                    t.color = new Color(0.38f, 0.38f, 0.38f, 1f);
                    t.text = placeholderText ?? "输入新标签…";
                }
            }
            Transform tx = go.transform.Find("Text");
            if (tx != null)
            {
                RectTransform trt = tx as RectTransform;
                if (trt != null)
                {
                    trt.anchorMin = Vector2.zero;
                    trt.anchorMax = Vector2.one;
                    trt.pivot = new Vector2(0.5f, 0.5f);
                    trt.offsetMin = new Vector2(10f, 0f);
                    trt.offsetMax = new Vector2(-10f, 0f);
                }
                Text t = tx.GetComponent<Text>();
                if (t != null)
                {
                    if (f != null) t.font = f;
                    t.fontSize = 22;
                    t.fontStyle = FontStyle.Normal;
                    t.alignment = TextAnchor.MiddleLeft;
                    t.horizontalOverflow = HorizontalWrapMode.Overflow;
                    t.verticalOverflow = VerticalWrapMode.Overflow;
                    t.color = TagEditorTextColor;
                    t.supportRichText = false;
                }
            }
            InputField input = go.GetComponent<InputField>();
            if (input != null)
            {
                input.characterLimit = 48;
                input.lineType = InputField.LineType.SingleLine;
                input.onValueChanged.RemoveAllListeners();
                input.onEndEdit.RemoveAllListeners();
                input.text = initialText ?? "";
                input.onValueChanged.AddListener(delegate(string s) { if (onChanged != null) onChanged(s); });
                // 便捷：在输入框里按回车直接提交（点按钮照旧）。只有回车才触发，鼠标点到别处失焦不算。
                input.onEndEdit.AddListener(delegate(string s)
                {
                    if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                    {
                        if (onSubmit != null) onSubmit();
                    }
                });
            }
            return input;
        }

        // 重建底部编辑条里的内容（标题 / 已打标签 / 已有标签 / 分页 / 输入框 / 添加 / 关闭）。
        void RefreshTagEditorBar()
        {
            if (!_tagEditorOpen && !_presetBarOpen)
            {
                if (_tagEditorBar != null) _tagEditorBar.gameObject.SetActive(false);
                return;
            }
            EnsureTagEditorBar();
            if (_tagEditorBar == null) return;
            Transform bar = _tagEditorBar;
            for (int i = bar.childCount - 1; i >= 0; i--)
            {
                GameObject child = bar.GetChild(i).gameObject;
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }
            _tagEditorInput = null;
            _tagEditorBar.gameObject.SetActive(true);
            // 0.20: 预设管理条与标签编辑条共用这个容器
            if (_presetBarOpen)
            {
                BuildPresetBar(bar);
                return;
            }

            const float pad = 14f, row1Y = 12f, row2Y = 72f, rowH = 44f, gap = 8f, tagBtnW = 172f, pageBtnW = 40f, actionW = 122f;
            float W = TagEditorBarWidth;
            float uiRight = W - pad;
            float actionX = uiRight - actionW;

            CreateTagEditorText(bar, "TagEditorTitle", "标签：" + _tagEditorTitle, 28, TagEditorTextColor, pad, row1Y, 360f, rowH, TextAnchor.MiddleLeft, true);
            CreateTagEditorButton(bar, "TagEditorClose", "关闭", actionX, row1Y, actionW, rowH, CloseTagEditor);

            // ---------- 第一行：已打标签（点一下移除） ----------
            float curLabelX = pad + 360f + 6f;
            CreateTagEditorText(bar, "TagEditorCurLabel", "已打标签:", 24, TagEditorTextColor, curLabelX, row1Y, 104f, rowH, TextAnchor.MiddleLeft, false);
            float curRegionStart = curLabelX + 104f + 8f;
            float curNextX = actionX - 12f - pageBtnW;
            float curPrevX = curNextX - 4f - pageBtnW;
            float curRegionEnd = curPrevX - 8f;
            float curRegionW = curRegionEnd - curRegionStart;
            int curPerPage = Mathf.Max(1, Mathf.FloorToInt((curRegionW + gap) / (tagBtnW + gap)));
            List<string> current = UserTagStore.GetTags(_tagEditorGroup);
            if (current == null) current = new List<string>();
            int curPages = Mathf.Max(1, (current.Count + curPerPage - 1) / curPerPage);
            if (_tagEditorCurPage >= curPages) _tagEditorCurPage = curPages - 1;
            if (_tagEditorCurPage < 0) _tagEditorCurPage = 0;
            if (current.Count == 0)
            {
                CreateTagEditorText(bar, "TagEditorCurEmpty", "（无，可点下方已有标签或输入新标签）", 22, TagEditorHintColor, curRegionStart, row1Y, curRegionEnd - curRegionStart, rowH, TextAnchor.MiddleLeft, true);
            }
            else
            {
                int start = _tagEditorCurPage * curPerPage;
                int end = Mathf.Min(current.Count, start + curPerPage);
                for (int i = start; i < end; i++)
                {
                    string tag = current[i];
                    float x = curRegionStart + (i - start) * (tagBtnW + gap);
                    CreateTagEditorButton(bar, "TagEditorCur_" + i, tag + "  ×", x, row1Y, tagBtnW, rowH, delegate { OnTagEditorRemoveClicked(tag); });
                }
            }
            if (curPages > 1)
            {
                Button prev = CreateTagEditorButton(bar, "TagEditorCurPrev", "◀", curPrevX, row1Y, pageBtnW, rowH, delegate { OnTagEditorPageDelta(true, -1); });
                Button next = CreateTagEditorButton(bar, "TagEditorCurNext", "▶", curNextX, row1Y, pageBtnW, rowH, delegate { OnTagEditorPageDelta(true, 1); });
                if (prev != null) prev.interactable = _tagEditorCurPage > 0;
                if (next != null) next.interactable = _tagEditorCurPage < curPages - 1;
            }

            // ---------- 第二行：已有标签（点一下加上）+ 新标签输入 + 添加 ----------
            CreateTagEditorText(bar, "TagEditorAvailLabel", "已有标签:", 24, TagEditorTextColor, pad, row2Y, 112f, rowH, TextAnchor.MiddleLeft, false);
            float availRegionStart = pad + 112f + 8f;
            float inputW = 212f;
            float inputX = actionX - gap - inputW;
            float availNextX = inputX - 12f - pageBtnW;
            float availPrevX = availNextX - 4f - pageBtnW;
            float availRegionEnd = availPrevX - 8f;
            float availRegionW = availRegionEnd - availRegionStart;
            int availPerPage = Mathf.Max(1, Mathf.FloorToInt((availRegionW + gap) / (tagBtnW + gap)));
            List<string> allTags = UserTagStore.GetAllTags();
            List<string> avail = new List<string>();
            for (int i = 0; i < allTags.Count; i++)
            {
                if (!ListContainsIgnoreCase(current, allTags[i])) avail.Add(allTags[i]);
            }
            int availPages = Mathf.Max(1, (avail.Count + availPerPage - 1) / availPerPage);
            if (_tagEditorAvailPage >= availPages) _tagEditorAvailPage = availPages - 1;
            if (_tagEditorAvailPage < 0) _tagEditorAvailPage = 0;
            LogUtil.LogVerbose("[var browser] tag editor bar refreshed: target=" + _tagEditorTitle
                + ", current=" + current.Count + " (" + curPerPage + "/page), available=" + avail.Count + " (" + availPerPage + "/page)");
            if (avail.Count == 0)
            {
                CreateTagEditorText(bar, "TagEditorAvailEmpty", "（暂无其它标签）", 22, TagEditorHintColor, availRegionStart, row2Y, availRegionEnd - availRegionStart, rowH, TextAnchor.MiddleLeft, true);
            }
            else
            {
                int start = _tagEditorAvailPage * availPerPage;
                int end = Mathf.Min(avail.Count, start + availPerPage);
                for (int i = start; i < end; i++)
                {
                    string tag = avail[i];
                    float x = availRegionStart + (i - start) * (tagBtnW + gap);
                    CreateTagEditorButton(bar, "TagEditorAvail_" + i, "+ " + tag, x, row2Y, tagBtnW, rowH, delegate { OnTagEditorAddExistingClicked(tag); });
                }
            }
            if (availPages > 1)
            {
                Button prev = CreateTagEditorButton(bar, "TagEditorAvailPrev", "◀", availPrevX, row2Y, pageBtnW, rowH, delegate { OnTagEditorPageDelta(false, -1); });
                Button next = CreateTagEditorButton(bar, "TagEditorAvailNext", "▶", availNextX, row2Y, pageBtnW, rowH, delegate { OnTagEditorPageDelta(false, 1); });
                if (prev != null) prev.interactable = _tagEditorAvailPage > 0;
                if (next != null) next.interactable = _tagEditorAvailPage < availPages - 1;
            }
            _tagEditorInput = CreateTagEditorInput(bar, inputX, row2Y, inputW, rowH, "输入新标签…", _tagEditorDraft ?? "",
                delegate(string s) { _tagEditorDraft = s; }, OnTagEditorAddClicked);
            CreateTagEditorButton(bar, "TagEditorAdd", "添加", actionX, row2Y, actionW, rowH, OnTagEditorAddClicked);
        }
    }
}
