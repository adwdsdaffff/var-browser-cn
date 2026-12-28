using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace var_browser
{
    // 依赖面板的鼠标进出检测（用于「鼠标在面板上时面板/确认态不消失」）
    public class DependencyPanelHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public FileBrowser owner;
        public void OnPointerEnter(PointerEventData eventData)
        {
            if (owner != null) owner.OnDependencyPanelPointerEnter();
        }
        public void OnPointerExit(PointerEventData eventData)
        {
            if (owner != null) owner.OnDependencyPanelPointerExit();
        }
    }

    // 0.20: 场景依赖预览面板。
    // 0.20.1: SwiftUI 风格改版 —— 白卡圆角 + 状态胶囊（缺/需装/已装）+ 图标行 + hover 浅灰底；
    //         位置/尺寸/行为不变：在右侧「全部」按钮正下方（200×660）、第一次点场景出现、
    //         点击后 5 秒常驻、鼠标在面板上保持、点击行去 Hub 搜包名。
    public partial class FileBrowser
    {
        sealed class DepRowInfo
        {
            public string Label;        // 显示的包名（uid / 缺失 key）
            public string SearchKeyword;// 点击后去 Hub 搜索的关键词（只包名）
            public bool Missing;
            public bool NeedInstall;
        }

        sealed class DepPreviewInfo
        {
            public string Title;
            public int Total;
            public int MissingCount;
            public int NeedInstallCount;
            public int InstalledCount;
            public readonly List<DepRowInfo> Rows = new List<DepRowInfo>();
            public string Error;
        }

        // 自建的依赖行 UI（0.20.1：不再用 UIDynamicButton 预制体，自己拼 Image + Button + Text 以贴合设计稿）
        sealed class DepRowUI
        {
            public GameObject go;
            public RectTransform rt;
            public Image bg;
            public Button btn;
            public Image iconBg;
            public Text iconText;
            public Text nameText;
            public Text chevron;
        }

        RectTransform _depPanel;
        Text _depTitleText;        // 小标题「依赖」
        Text _depSceneText;
        Text _depSummaryText;
        Text _depHintText;
        Text _depEmptyText;
        GameObject _depChipMissingGo, _depChipNeedGo, _depChipInstalledGo;
        Text _depChipMissingText, _depChipNeedText, _depChipInstalledText;
        ScrollRect _depScrollRect;
        RectTransform _depContent;
        readonly List<DepRowUI> _depRows = new List<DepRowUI>();
        readonly Dictionary<string, DepPreviewInfo> _depCache = new Dictionary<string, DepPreviewInfo>(StringComparer.OrdinalIgnoreCase);
        bool _depPanelHover;
        string _depCurrentPath;

        // 0.20.1 语义色（白卡上）
        static readonly Color DepTextLabel = new Color32(0x1C, 0x1C, 0x1E, 0xFF);
        static readonly Color DepTextSecondary = new Color32(0x63, 0x63, 0x66, 0xFF);
        static readonly Color DepTextTertiary = new Color32(0x8E, 0x8E, 0x93, 0xFF);
        static readonly Color DepTextMissing = new Color32(0xD9, 0x2D, 0x20, 0xFF);
        static readonly Color DepTextNeed = new Color32(0xB2, 0x5A, 0x00, 0xFF);
        static readonly Color DepTextInstalled = new Color32(0x1C, 0x1C, 0x1E, 0xFF);
        static readonly Color DepTextGreen = new Color32(0x1F, 0x9E, 0x4A, 0xFF);
        static readonly Color DepTintRed = new Color(1f, 59f / 255f, 48f / 255f, 0.14f);
        static readonly Color DepTintOrange = new Color(1f, 149f / 255f, 0f, 0.16f);
        static readonly Color DepTintGreen = new Color(52f / 255f, 199f / 255f, 89f / 255f, 0.16f);
        static readonly Color DepTintGray = new Color(118f / 255f, 118f / 255f, 128f / 255f, 0.14f);

        // ---------- 依赖解析 ----------

        static VarPackage ResolveDependencyPackage(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            VarPackage p = null;
            try { p = FileManager.GetPackage(key); } catch { p = null; }
            if (p == null && !key.EndsWith(".latest", StringComparison.OrdinalIgnoreCase))
            {
                // 与 EnsureInstalledByText 一致：具体版本找不到时回退 latest
                int i = key.LastIndexOf('.');
                if (i > 0)
                {
                    try { p = FileManager.GetPackage(key.Substring(0, i) + ".latest"); } catch { p = null; }
                }
            }
            return p;
        }

        // 给 Hub 搜索用：去掉末尾的版本号 / .latest / .minNNN，再去掉开头的作者名（Creator.Name.Version → Name）
        static string DependencySearchKeyword(string uidOrKey)
        {
            if (string.IsNullOrEmpty(uidOrKey)) return "";
            string s = uidOrKey;
            int i = uidOrKey.LastIndexOf('.');
            if (i > 0)
            {
                string last = uidOrKey.Substring(i + 1);
                int v;
                bool isVersion = int.TryParse(last, out v)
                    || string.Equals(last, "latest", StringComparison.OrdinalIgnoreCase)
                    || last.StartsWith("min", StringComparison.OrdinalIgnoreCase);
                if (isVersion) s = uidOrKey.Substring(0, i);
            }
            // 只搜包名：Creator.Name → Name（作者/包名本身不含 '.'）
            int dot = s.IndexOf('.');
            if (dot > 0 && dot < s.Length - 1) s = s.Substring(dot + 1);
            return s;
        }

        static void AddDepKey(string key, Dictionary<string, VarPackage> resolved, HashSet<string> missingSet, List<string> missingList, Queue<VarPackage> queue)
        {
            if (string.IsNullOrEmpty(key)) return;
            VarPackage p = ResolveDependencyPackage(key);
            if (p == null)
            {
                if (missingSet.Add(key)) missingList.Add(key);
                return;
            }
            if (resolved.ContainsKey(p.Uid)) return;
            resolved[p.Uid] = p;
            queue.Enqueue(p);
        }

        string ReadEntryTextForDeps(string fullPath)
        {
            try
            {
                if (inGame)
                {
                    if (!File.Exists(fullPath)) return null;
                    return File.ReadAllText(fullPath);
                }
                using (FileEntryStream stream = FileManager.OpenStream(fullPath))
                {
                    if (stream == null || stream.Stream == null) return null;
                    using (StreamReader reader = new StreamReader(stream.Stream))
                    {
                        return reader.ReadToEnd();
                    }
                }
            }
            catch (Exception ex)
            {
                LogUtil.LogVerbose("[var browser] read for dependency preview failed: " + fullPath + " : " + ex.Message);
                return null;
            }
        }

        DepPreviewInfo ComputeSceneDependencyInfo(FileButton fb)
        {
            DepPreviewInfo info = new DepPreviewInfo();
            if (fb == null) return info;
            info.Title = string.IsNullOrEmpty(fb.text) ? fb.fullPath : fb.text;
            string path = fb.fullPath;
            if (string.IsNullOrEmpty(path)) return info;
            try
            {
                string text = ReadEntryTextForDeps(path);
                if (text == null)
                {
                    info.Error = "读不到场景内容";
                    return info;
                }
                HashSet<string> keys = VarNameParser.Parse(text);
                List<string> direct = keys != null ? new List<string>(keys) : new List<string>();
                Dictionary<string, VarPackage> resolved = new Dictionary<string, VarPackage>(StringComparer.OrdinalIgnoreCase);
                HashSet<string> missingSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                List<string> missingList = new List<string>();
                Queue<VarPackage> queue = new Queue<VarPackage>();
                for (int i = 0; i < direct.Count; i++)
                {
                    AddDepKey(direct[i], resolved, missingSet, missingList, queue);
                }
                while (queue.Count > 0)
                {
                    VarPackage p = queue.Dequeue();
                    List<string> deps = p.RecursivePackageDependencies;
                    if (deps == null) continue;
                    for (int i = 0; i < deps.Count; i++)
                    {
                        AddDepKey(deps[i], resolved, missingSet, missingList, queue);
                    }
                }
                // 缺失在前（红），需安装其次（橙），已安装最后（黑）
                missingList.Sort(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < missingList.Count; i++)
                {
                    DepRowInfo r = new DepRowInfo();
                    r.Label = missingList[i];
                    r.SearchKeyword = DependencySearchKeyword(missingList[i]);
                    r.Missing = true;
                    info.Rows.Add(r);
                }
                List<VarPackage> need = new List<VarPackage>();
                List<VarPackage> installed = new List<VarPackage>();
                foreach (var kv in resolved)
                {
                    VarPackage p = kv.Value;
                    if (p == null) continue;
                    bool isInstalled = false;
                    try { isInstalled = p.IsInstalled(); } catch { isInstalled = false; }
                    if (isInstalled) installed.Add(p); else need.Add(p);
                }
                Comparison<VarPackage> cmp = delegate(VarPackage a, VarPackage b)
                {
                    return string.Compare(a.Uid, b.Uid, StringComparison.OrdinalIgnoreCase);
                };
                need.Sort(cmp);
                installed.Sort(cmp);
                for (int i = 0; i < need.Count; i++)
                {
                    DepRowInfo r = new DepRowInfo();
                    r.Label = need[i].Uid;
                    r.SearchKeyword = DependencySearchKeyword(need[i].Uid);
                    r.NeedInstall = true;
                    info.Rows.Add(r);
                }
                for (int i = 0; i < installed.Count; i++)
                {
                    DepRowInfo r = new DepRowInfo();
                    r.Label = installed[i].Uid;
                    r.SearchKeyword = DependencySearchKeyword(installed[i].Uid);
                    info.Rows.Add(r);
                }
                info.MissingCount = missingList.Count;
                info.NeedInstallCount = need.Count;
                info.InstalledCount = installed.Count;
                info.Total = resolved.Count + missingList.Count;
            }
            catch (Exception ex)
            {
                info.Error = ex.Message;
            }
            return info;
        }

        // ---------- 面板创建（0.20.1 自绘） ----------

        Image CreateDepImage(Transform parent, string name, Sprite sprite, float x, float y, float w, float h)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            Image img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            img.raycastTarget = false;
            return img;
        }

        Text CreateDepText(Transform parent, string name, int fontSize, FontStyle style, float x, float y, float w, float h)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            Text t = go.AddComponent<Text>();
            Font f = VamHookPlugin.GetUIFont();
            if (f == null) f = Resources.GetBuiltinResource<Font>("Arial.ttf");
            t.font = f;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.color = DepTextLabel;
            t.alignment = TextAnchor.UpperLeft;
            t.supportRichText = false;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        Text CreateDepRowText(Transform parent, string name, int fontSize, FontStyle style, TextAnchor align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            Text t = go.AddComponent<Text>();
            Font f = VamHookPlugin.GetUIFont();
            if (f == null) f = Resources.GetBuiltinResource<Font>("Arial.ttf");
            t.font = f;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.color = DepTextInstalled;
            t.alignment = align;
            t.supportRichText = false;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        void MakeDepChip(Transform parent, string name, Sprite pill, Color textColor, float x, float w,
            out GameObject chipGo, out Text chipText)
        {
            chipGo = new GameObject(name, typeof(RectTransform));
            RectTransform rt = chipGo.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -50f);
            rt.sizeDelta = new Vector2(w, 22f);
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            Image img = chipGo.AddComponent<Image>();
            img.sprite = pill;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            img.raycastTarget = false;
            chipText = CreateDepRowText(chipGo.transform, name + "Text", 11, FontStyle.Bold, TextAnchor.MiddleCenter);
            RectTransform trt = chipText.rectTransform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            chipText.color = textColor;
            chipText.horizontalOverflow = HorizontalWrapMode.Overflow;
            chipText.verticalOverflow = VerticalWrapMode.Overflow;
        }

        void EnsureDependencyPanel()
        {
            if (_depPanel != null) return;
            if (window == null || window.transform == null) return;
            try
            {
                // 面板由右侧栏布局定位（SkinDepX / SkinDepGap / SkinDepW / SkinDepH），见 PlaceDependencyPanel()
                GameObject go = new GameObject("DependencyPreviewPanel", typeof(RectTransform));
                RectTransform rt = go.GetComponent<RectTransform>();
                rt.SetParent(window.transform, false);
                rt.anchorMin = new Vector2(1f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(0f, -860f);
                rt.sizeDelta = new Vector2(200f, 660f);
                rt.localScale = Vector3.one;
                rt.localRotation = Quaternion.identity;
                Image bg = go.AddComponent<Image>();
                bg.sprite = UiTheme.DepPanelBg;
                bg.type = Image.Type.Sliced;
                bg.color = Color.white;
                bg.raycastTarget = true;
                DependencyPanelHover hover = go.AddComponent<DependencyPanelHover>();
                hover.owner = this;
                _depPanel = rt;
                PlaceDependencyPanel();

                _depTitleText = CreateDepText(rt, "DepCap", 10, FontStyle.Bold, 10f, -9f, 100f, 14f);
                _depTitleText.color = DepTextTertiary;
                _depTitleText.text = "依赖预览";
                _depSceneText = CreateDepText(rt, "DepScene", 15, FontStyle.Bold, 10f, -24f, 180f, 22f);
                _depSceneText.color = DepTextLabel;
                // 0.20.1: 0.20.0 原版有「依赖 N · 缺 K · 需装 J」摘要行
                _depSummaryText = CreateDepText(rt, "DepSummary", 12, FontStyle.Normal, 10f, -48f, 180f, 18f);
                _depSummaryText.color = DepTextSecondary;

                MakeDepChip(rt, "ChipMissing", UiSprites.Pill(DepTintRed, 22), DepTextMissing, 10f, 46f, out _depChipMissingGo, out _depChipMissingText);
                MakeDepChip(rt, "ChipNeed", UiSprites.Pill(DepTintOrange, 22), DepTextNeed, 60f, 60f, out _depChipNeedGo, out _depChipNeedText);
                MakeDepChip(rt, "ChipInstalled", UiSprites.Pill(DepTintGray, 22), DepTextSecondary, 124f, 66f, out _depChipInstalledGo, out _depChipInstalledText);
                _depChipMissingGo.SetActive(false);
                _depChipNeedGo.SetActive(false);
                _depChipInstalledGo.SetActive(false);

                Image sep = CreateDepImage(rt, "DepSep", UiSprites.Rounded(0, new Color(60f / 255f, 60f / 255f, 67f / 255f, 0.16f), Color.clear, 0f, 0, 2), 10f, -80f, 180f, 1f);
                sep.type = Image.Type.Simple;

                // 滚动区
                GameObject scrollGo = new GameObject("DepScroll", typeof(RectTransform));
                RectTransform scrollRt = scrollGo.GetComponent<RectTransform>();
                scrollRt.SetParent(rt, false);
                scrollRt.anchorMin = new Vector2(0f, 0f);
                scrollRt.anchorMax = new Vector2(1f, 1f);
                scrollRt.pivot = new Vector2(0.5f, 0.5f);
                scrollRt.offsetMin = new Vector2(5f, 24f);
                scrollRt.offsetMax = new Vector2(-5f, -86f);
                scrollRt.localScale = Vector3.one;
                scrollRt.localRotation = Quaternion.identity;
                Image scrollImg = scrollGo.AddComponent<Image>();
                scrollImg.color = new Color(1f, 1f, 1f, 0.01f);
                scrollImg.raycastTarget = true;

                GameObject viewportGo = new GameObject("Viewport", typeof(RectTransform));
                RectTransform viewportRt = viewportGo.GetComponent<RectTransform>();
                viewportRt.SetParent(scrollRt, false);
                viewportRt.anchorMin = Vector2.zero;
                viewportRt.anchorMax = Vector2.one;
                viewportRt.pivot = new Vector2(0f, 1f);
                viewportRt.offsetMin = Vector2.zero;
                viewportRt.offsetMax = Vector2.zero;
                viewportRt.localScale = Vector3.one;
                viewportRt.localRotation = Quaternion.identity;
                Image viewportImg = viewportGo.AddComponent<Image>();
                viewportImg.color = new Color(1f, 1f, 1f, 0.01f);
                viewportImg.raycastTarget = true;
                viewportGo.AddComponent<RectMask2D>();

                // 内容区：手工排版（不用 VerticalLayoutGroup/ContentSizeFitter，省布局重建）
                GameObject contentGo = new GameObject("Content", typeof(RectTransform));
                RectTransform contentRt = contentGo.GetComponent<RectTransform>();
                contentRt.SetParent(viewportRt, false);
                contentRt.anchorMin = new Vector2(0f, 1f);
                contentRt.anchorMax = new Vector2(1f, 1f);
                contentRt.pivot = new Vector2(0f, 1f);
                contentRt.anchoredPosition = Vector2.zero;
                contentRt.sizeDelta = new Vector2(0f, 0f);
                contentRt.localScale = Vector3.one;
                contentRt.localRotation = Quaternion.identity;

                ScrollRect sr = scrollGo.AddComponent<ScrollRect>();
                sr.viewport = viewportRt;
                sr.content = contentRt;
                sr.horizontal = false;
                sr.vertical = true;
                sr.movementType = ScrollRect.MovementType.Clamped;
                sr.scrollSensitivity = 30f;
                sr.inertia = true;
                sr.decelerationRate = 0.1f;
                _depScrollRect = sr;
                _depContent = contentRt;

                _depEmptyText = CreateDepText(viewportRt, "DepEmpty", 13, FontStyle.Normal, 6f, -10f, 174f, 60f);
                _depEmptyText.color = DepTextGreen;
                _depEmptyText.lineSpacing = 1.15f;

                _depHintText = CreateDepText(rt, "DepHint", 11, FontStyle.Normal, 10f, -636f, 182f, 16f);
                _depHintText.color = DepTextTertiary;
                _depHintText.resizeTextForBestFit = true;
                _depHintText.resizeTextMinSize = 9;
                _depHintText.resizeTextMaxSize = 11;
                _depHintText.text = "红=缺失 橙=需装 点条目→Hub搜";

                rt.SetAsLastSibling();
                go.SetActive(false);
            }
            catch (Exception ex)
            {
                LogUtil.LogWarning("[var browser] create dependency preview failed: " + ex.Message);
                _depPanel = null;
            }
        }

        DepRowUI EnsureDepRow(int index)
        {
            while (_depRows.Count <= index)
            {
                if (_depContent == null) return null;
                DepRowUI r = new DepRowUI();
                GameObject go = new GameObject("DepRow" + index, typeof(RectTransform));
                RectTransform rt = go.GetComponent<RectTransform>();
                rt.SetParent(_depContent, false);
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = new Vector2(0f, 40f);
                rt.localScale = Vector3.one;
                rt.localRotation = Quaternion.identity;

                Image rowBg = go.AddComponent<Image>();
                rowBg.sprite = UiSprites.Rounded(8, new Color(118f / 255f, 118f / 255f, 128f / 255f, 0.12f), Color.clear, 0f, 0, 2);
                rowBg.type = Image.Type.Sliced;
                rowBg.color = Color.white;
                rowBg.raycastTarget = true;

                Button btn = go.AddComponent<Button>();
                btn.targetGraphic = rowBg;
                btn.transition = Selectable.Transition.ColorTint;
                ColorBlock cb = btn.colors;
                cb.normalColor = new Color(1f, 1f, 1f, 0f);
                cb.highlightedColor = new Color(1f, 1f, 1f, 1f);
                cb.pressedColor = new Color(1f, 1f, 1f, 1f);
                cb.disabledColor = new Color(1f, 1f, 1f, 0f);
                cb.colorMultiplier = 1f;
                cb.fadeDuration = 0f;
                btn.colors = cb;

                DependencyPanelHover rowHover = go.AddComponent<DependencyPanelHover>();
                rowHover.owner = this;

                Image iconBg = CreateDepImage(rt, "IconBg", UiSprites.Circle(24, Color.white), 8f, -12f, 16f, 16f);
                iconBg.type = Image.Type.Simple;
                Text iconText = CreateDepRowText(iconBg.transform, "IconGlyph", 10, FontStyle.Bold, TextAnchor.MiddleCenter);
                RectTransform it = iconText.rectTransform;
                it.anchorMin = Vector2.zero;
                it.anchorMax = Vector2.one;
                it.offsetMin = Vector2.zero;
                it.offsetMax = Vector2.zero;
                iconText.horizontalOverflow = HorizontalWrapMode.Overflow;
                iconText.verticalOverflow = VerticalWrapMode.Overflow;

                Text nameText = CreateDepRowText(rt, "Name", 13, FontStyle.Normal, TextAnchor.MiddleLeft);
                RectTransform nt = nameText.rectTransform;
                nt.anchorMin = new Vector2(0f, 0f);
                nt.anchorMax = new Vector2(1f, 1f);
                nt.offsetMin = new Vector2(8f, 2f);
                nt.offsetMax = new Vector2(-6f, -2f);
                nameText.lineSpacing = 1.0f;

                Text chevron = CreateDepRowText(rt, "Go", 15, FontStyle.Normal, TextAnchor.MiddleRight);
                RectTransform ct = chevron.rectTransform;
                ct.anchorMin = new Vector2(1f, 0.5f);
                ct.anchorMax = new Vector2(1f, 0.5f);
                ct.pivot = new Vector2(1f, 0.5f);
                ct.anchoredPosition = new Vector2(-4f, 0f);
                ct.sizeDelta = new Vector2(12f, 22f);
                chevron.color = new Color(0.78f, 0.78f, 0.8f, 1f);
                chevron.text = "›";

                r.go = go;
                r.rt = rt;
                r.bg = rowBg;
                r.btn = btn;
                r.iconBg = iconBg;
                r.iconText = iconText;
                r.nameText = nameText;
                r.chevron = chevron;
                go.SetActive(false);
                _depRows.Add(r);
            }
            return _depRows[index];
        }

        void ConfigureDepRow(DepRowUI r, DepRowInfo row, float y)
        {
            r.rt.anchoredPosition = new Vector2(0f, -y);
            r.rt.sizeDelta = new Vector2(0f, 40f);
            Color textCol;
            Color tint;
            string icon;
            if (row.Missing) { textCol = DepTextMissing; tint = DepTintRed; icon = "!"; }
            else if (row.NeedInstall) { textCol = DepTextNeed; tint = DepTintOrange; icon = "↓"; }
            else { textCol = DepTextInstalled; tint = DepTintGreen; icon = "✓"; }
            // 0.20.0 原版：纯文字行 —— 缺失红（无前缀）、需装橙「↓ 」、已装黑「√ 」
            string prefix = row.Missing ? "" : (row.NeedInstall ? "↓ " : "√ ");
            r.nameText.text = prefix + row.Label;
            r.nameText.color = textCol;
            r.iconText.text = "";
            r.iconText.color = textCol;
            r.iconBg.color = tint;
            if (r.iconBg.gameObject.activeSelf) r.iconBg.gameObject.SetActive(false);
            if (r.chevron.text.Length > 0) r.chevron.text = "";
            r.btn.onClick.RemoveAllListeners();
            r.btn.interactable = true;
            string kw = row.SearchKeyword;
            if (!string.IsNullOrEmpty(kw))
            {
                r.btn.onClick.AddListener(delegate { OnDependencyRowClicked(kw); });
            }
        }

        void ApplyDependencyPanel(DepPreviewInfo info)
        {
            string title = info.Title ?? "";
            // 200 宽、15 号粗体：场景名截到 10 字
            if (title.Length > 10) title = title.Substring(0, 9) + "…";
            if (_depSceneText != null) _depSceneText.text = title;
            if (_depSummaryText != null) _depSummaryText.text = "依赖 " + info.Rows.Count + " · 缺 " + info.MissingCount + " · 需装 " + info.NeedInstallCount;

            if (_depChipMissingGo != null)
            {
                bool show = info.MissingCount > 0;
                if (_depChipMissingGo.activeSelf != show) _depChipMissingGo.SetActive(show);
                if (_depChipMissingText != null) _depChipMissingText.text = "缺 " + info.MissingCount;
            }
            if (_depChipNeedGo != null)
            {
                bool show = info.NeedInstallCount > 0;
                if (_depChipNeedGo.activeSelf != show) _depChipNeedGo.SetActive(show);
                if (_depChipNeedText != null) _depChipNeedText.text = "需装 " + info.NeedInstallCount;
            }
            if (_depChipInstalledGo != null)
            {
                bool show = info.InstalledCount > 0;
                if (_depChipInstalledGo.activeSelf != show) _depChipInstalledGo.SetActive(show);
                if (_depChipInstalledText != null) _depChipInstalledText.text = "已装 " + info.InstalledCount;
            }

            int used = 0;
            float y = 0f;
            int n = info.Rows.Count;
            for (int i = 0; i < n; i++)
            {
                DepRowUI r = EnsureDepRow(i);
                if (r == null) break;
                if (!r.go.activeSelf) r.go.SetActive(true);
                ConfigureDepRow(r, info.Rows[i], y);
                y += 42f;
                used++;
            }
            for (int i = used; i < _depRows.Count; i++)
            {
                if (_depRows[i].go.activeSelf) _depRows[i].go.SetActive(false);
            }
            if (_depContent != null)
            {
                _depContent.anchoredPosition = Vector2.zero;
                _depContent.sizeDelta = new Vector2(0f, used > 0 ? y - 2f : 0f);
            }
            if (_depEmptyText != null)
            {
                bool showEmpty = used == 0;
                if (_depEmptyText.gameObject.activeSelf != showEmpty) _depEmptyText.gameObject.SetActive(showEmpty);
                if (showEmpty)
                {
                    if (!string.IsNullOrEmpty(info.Error))
                    {
                        _depEmptyText.color = DepTextMissing;
                        _depEmptyText.text = "读取失败：" + info.Error;
                    }
                    else
                    {
                        _depEmptyText.color = DepTextGreen;
                        _depEmptyText.text = "✓ 依赖已齐全\n可直接加载";
                    }
                }
            }
            ApplyDependencyChrome();
        }

        // 0.20 发布版：依赖预览的字体放大、按实际字号顺排、胶囊显示/样式（原代码只关不打开胶囊）
        void ApplyDependencyChrome()
        {
            const float scale = 1.6f;
            const int baseCap = 10, baseScene = 15, baseSummary = 12, baseChip = 11, baseEmpty = 13, baseHint = 11, baseIcon = 10, baseName = 13, baseGo = 15;
            int capFont = (int)(baseCap * scale + 0.5f);
            int sceneFont = (int)(baseScene * scale + 0.5f);
            int summaryFont = (int)(baseSummary * scale + 0.5f);
            int chipFont = (int)(baseChip * scale + 0.5f);
            int emptyFont = (int)(baseEmpty * scale + 0.5f);
            int hintFont = (int)(baseHint * scale + 0.5f);
            int iconFont = (int)(baseIcon * scale + 0.5f);
            int nameFont = (int)(baseName * scale + 0.5f);
            int goFont = (int)(baseGo * scale + 0.5f);
            const int titleFont = 28;

            if (_depTitleText != null)
            {
                _depTitleText.fontSize = titleFont;
                RectTransform r = _depTitleText.rectTransform;
                r.anchoredPosition = new Vector2(10f, -9f);
                r.sizeDelta = new Vector2(Mathf.Min(SkinDepW - 20f, 220f), titleFont + 4f);
            }
            float y = -9f - (titleFont + 4f) - 1f;
            if (_depSceneText != null)
            {
                _depSceneText.fontSize = sceneFont;
                RectTransform r = _depSceneText.rectTransform;
                r.anchoredPosition = new Vector2(10f, y);
                r.sizeDelta = new Vector2(SkinDepW - 20f, sceneFont + 4f);
            }
            y -= (sceneFont + 4f) + 2f;
            if (_depSummaryText != null)
            {
                _depSummaryText.fontSize = summaryFont;
                RectTransform r = _depSummaryText.rectTransform;
                r.anchoredPosition = new Vector2(10f, y);
                r.sizeDelta = new Vector2(SkinDepW - 20f, summaryFont + 4f);
            }
            y -= (summaryFont + 4f) + 4f;

            bool anyChip = false;
            float k = chipFont / 11f;
            float chipH = 22f * k;
            float cx = 10f;
            float[] widths = { 46f * k, 60f * k, 66f * k };
            ApplyDepChip(_depChipMissingGo, _depChipMissingText, UiTheme.ChipMissingBg, new Color(0.80f, 0.18f, 0.18f, 1f), cx, y, widths[0], chipH, chipFont, ref anyChip);
            if (_depChipMissingGo != null && _depChipMissingGo.activeSelf) cx += widths[0] + 6f;
            ApplyDepChip(_depChipNeedGo, _depChipNeedText, UiTheme.ChipNeedBg, new Color(0.80f, 0.42f, 0.08f, 1f), cx, y, widths[1], chipH, chipFont, ref anyChip);
            if (_depChipNeedGo != null && _depChipNeedGo.activeSelf) cx += widths[1] + 6f;
            ApplyDepChip(_depChipInstalledGo, _depChipInstalledText, UiTheme.ChipInstalledBg, new Color(0.25f, 0.30f, 0.38f, 1f), cx, y, widths[2], chipH, chipFont, ref anyChip);
            if (anyChip) y -= chipH + 6f;
            else y -= 2f;

            Transform sep = _depPanel != null ? _depPanel.Find("DepSep") : null;
            if (sep != null)
            {
                RectTransform r = sep as RectTransform;
                if (r != null)
                {
                    r.anchoredPosition = new Vector2(10f, y);
                    r.sizeDelta = new Vector2(SkinDepW - 20f, 1f);
                }
            }
            y -= 1f + 5f;
            if (_depScrollRect != null)
            {
                RectTransform r = _depScrollRect.transform as RectTransform;
                if (r != null)
                {
                    Vector2 omax = r.offsetMax;
                    if (Mathf.Abs(omax.y - y) > 0.01f) r.offsetMax = new Vector2(omax.x, y);
                }
            }
            if (_depHintText != null)
            {
                _depHintText.fontSize = hintFont;
                _depHintText.resizeTextMaxSize = hintFont;
                RectTransform r = _depHintText.rectTransform;
                float hh = hintFont + 6f;
                r.anchoredPosition = new Vector2(10f, -(SkinDepH - 8f - hh));
                r.sizeDelta = new Vector2(SkinDepW - 20f, hh);
            }
            if (_depEmptyText != null) _depEmptyText.fontSize = emptyFont;
            for (int i = 0; i < _depRows.Count; i++)
            {
                DepRowUI row = _depRows[i];
                if (row == null) continue;
                if (row.nameText != null) row.nameText.fontSize = nameFont;
                if (row.iconText != null) row.iconText.fontSize = iconFont;
                if (row.chevron != null)
                {
                    row.chevron.fontSize = goFont;
                    RectTransform cr = row.chevron.rectTransform;
                    cr.sizeDelta = new Vector2(Mathf.Max(12f, goFont), Mathf.Max(22f, goFont + 4f));
                }
            }
        }

        void ApplyDepChip(GameObject chipGo, Text chipText, Sprite bg, Color fg, float x, float y, float w, float h, int fontSize, ref bool any)
        {
            if (chipGo == null) return;
            if (!chipGo.activeSelf) return;
            any = true;
            RectTransform r = chipGo.transform as RectTransform;
            if (r != null)
            {
                r.anchoredPosition = new Vector2(x, y);
                r.sizeDelta = new Vector2(w, h);
            }
            Image im = chipGo.GetComponent<Image>();
            if (im != null) UiTheme.StyleImage(im, bg, Color.white);
            if (chipText != null)
            {
                chipText.fontSize = fontSize;
                chipText.color = fg;
            }
        }

        IEnumerator ResetDepScrollTop()
        {
            yield return null;
            try
            {
                Canvas.ForceUpdateCanvases();
                if (_depScrollRect != null) _depScrollRect.verticalNormalizedPosition = 1f;
            }
            catch
            {
            }
        }

        // 第一次点击场景后调用：显示该场景的依赖面板
        void ShowDependencyPanelForScene(FileButton fb)
        {
            if (fb == null || string.IsNullOrEmpty(fb.fullPath)) return;
            EnsureDependencyPanel();
            if (_depPanel == null) return;
            DepPreviewInfo info;
            if (!_depCache.TryGetValue(fb.fullPath, out info))
            {
                info = ComputeSceneDependencyInfo(fb);
                _depCache[fb.fullPath] = info;
            }
            _depCurrentPath = fb.fullPath;
            ApplyDependencyPanel(info);
            if (!_depPanel.gameObject.activeSelf) _depPanel.gameObject.SetActive(true);
            _depPanel.SetAsLastSibling();
            StartCoroutine(ResetDepScrollTop());
            // 0.20: 不再跟「确认加载?」同步消失——点击后常驻 5 秒；鼠标移到面板上会刷新这 5 秒，移开后 5 秒消失
            CancelInvoke("DepPanelAutoHide");
            Invoke("DepPanelAutoHide", 5f);
            LogUtil.LogVerbose("[var browser] dependency panel shown: " + fb.fullPath + " deps=" + info.Total + " missing=" + info.MissingCount + " needInstall=" + info.NeedInstallCount);
        }

        // 面板自己的 5 秒常驻计时：鼠标还在面板上就继续等，否则收起
        void DepPanelAutoHide()
        {
            if (_depPanelHover)
            {
                Invoke("DepPanelAutoHide", 5f);
                return;
            }
            HideDependencyPreview();
        }

        void HideDependencyPreview()
        {
            CancelInvoke("DepPanelAutoHide");
            _depPanelHover = false;
            _depCurrentPath = null;
            if (_depPanel != null && _depPanel.gameObject.activeSelf) _depPanel.gameObject.SetActive(false);
        }

        void ClearDependencyPreviewCache()
        {
            _depCache.Clear();
            HideDependencyPreview();
        }

        // 鼠标在面板上 / 离开（由 DependencyPanelHover 调用）：只负责重置面板的 5 秒常驻计时，不再影响「确认加载?」
        public void OnDependencyPanelPointerEnter()
        {
            _depPanelHover = true;
            CancelInvoke("DepPanelAutoHide");
            if (_depPanel != null && _depPanel.gameObject.activeSelf) Invoke("DepPanelAutoHide", 5f);
        }

        public void OnDependencyPanelPointerExit()
        {
            _depPanelHover = false;
            // 鼠标移开后 5 秒消失
            CancelInvoke("DepPanelAutoHide");
            if (_depPanel != null && _depPanel.gameObject.activeSelf) Invoke("DepPanelAutoHide", 5f);
        }

        // 点击依赖行：打开 Hub 界面并按包名搜索
        void OnDependencyRowClicked(string keyword)
        {
            LogUtil.Log("[var browser] dependency row clicked, open hub search: " + keyword);
            try
            {
                CancelInvoke("ResetSceneLoadConfirm");
                EndSceneLoadConfirm(); // 恢复按钮/标题
                Hide();                // 关掉文件浏览器（Hub 是另一个 world UI 面板）
                HubBrowse hub = HubBrowse.singleton;
                if (hub == null)
                {
                    LogUtil.LogWarning("[var browser] dependency click: HubBrowse not ready");
                    return;
                }
                if (VamHookPlugin.singleton != null) VamHookPlugin.singleton.OpenHubBrowse();
                // 先显示 Hub（组件所在对象要激活后才能跑协程/刷新），再清掉其它筛选，只按关键词搜索
                hub.CreatorFilterOnly = "All"; // 内部会 ResetFilters：payType/category/creator/tags/hosted 全部回到 All
                hub.SearchFilter = keyword;    // 搜索框内容同步显示
                hub.RefreshResources();        // 立刻按「清空筛选 + 关键词」重新请求
            }
            catch (Exception ex)
            {
                LogUtil.LogWarning("[var browser] dependency click open hub failed: " + ex.Message);
            }
        }
    }
}
