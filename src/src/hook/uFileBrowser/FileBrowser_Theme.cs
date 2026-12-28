using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace var_browser
{
    // 0.20 发布版：把 mockup 的布局参数与暖白/蓝点缀皮肤直接写进插件，不再依赖外部热加载脚本。
    public partial class FileBrowser
    {
        const float SkinRootShiftX = -210f;
        const float SkinRootWiden = 250f;
        const float SkinSidebarX = 36f;
        const float SkinSidebarY = -106f;
        const float SkinSidebarW = 420f;
        const float SkinSidebarH = 1504f;
        const float SkinRightX = 27f;
        const float SkinRightTop = 10f;
        const float SkinRightW = 340f;
        const float SkinRightH = 50f;
        const float SkinRightButtonGap = 3f;
        const float SkinRightHeaderH = 40f;
        const float SkinRightSectionGap = 13f;
        const float SkinDepX = 27f;
        const float SkinDepGap = 20f;
        const float SkinDepW = 340f;
        const float SkinDepH = 660f;
        const float SkinDividerY = -80f;
        const float SkinBottomDividerY = -1627f;
        const float SkinVDividerX = 492f;
        const float SkinDividerH = 2f;
        const float SkinSidebarSpacing = 3f;
        const float SkinSidebarHeaderGap = 13f;
        const float SkinCardBaseW = 370f;
        const float SkinCardBaseH = 420f;

        static readonly string[] RightKeys = {
            "custom_scene", "custom_saved_person", "custom_person_preset",
            "category_scene", "category_clothing", "category_hair", "category_pose",
            "preset_person", "preset_clothing", "preset_hair", "preset_other",
            "misc_cua", "misc_all"
        };

        List<UIDynamicButton> m_RightButtons;
        List<Text> m_RightHeaders;
        string m_RightSelectedKey = "";
        float m_RightBottomY = -850f;
        RectTransform m_RightPanel;
        Button m_CardSizeButton;

        static void SetThemeRect(RectTransform rt, Vector2 amin, Vector2 amax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            if (rt == null) return;
            rt.anchorMin = amin;
            rt.anchorMax = amax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        RectTransform GetOrCreateDivider(Transform win, string name)
        {
            Transform t = win.Find(name);
            if (t != null) return t as RectTransform;
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(win, false);
            Image img = go.AddComponent<Image>();
            img.sprite = null;
            img.type = Image.Type.Simple;
            img.color = UiTheme.DividerColor;
            img.raycastTarget = false;
            return rt;
        }

        void ApplyDividers()
        {
            if (window == null) return;
            Transform win = window.transform;

            RectTransform top = GetOrCreateDivider(win, "TopBarDivider");
            SetThemeRect(top, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, SkinDividerY), new Vector2(-30f, SkinDividerH));

            RectTransform bottom = GetOrCreateDivider(win, "BottomBarDivider");
            SetThemeRect(bottom, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, SkinBottomDividerY), new Vector2(-30f, SkinDividerH));

            RectTransform vert = GetOrCreateDivider(win, "SidebarDivider");
            float topY = SkinDividerY - SkinDividerH;
            float height = Mathf.Max(0f, topY - SkinBottomDividerY);
            SetThemeRect(vert, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(SkinVDividerX, topY), new Vector2(SkinDividerH, height));

            Image ti = top.GetComponent<Image>();
            if (ti != null) { ti.color = UiTheme.DividerColor; ti.raycastTarget = false; }
            Image bi = bottom.GetComponent<Image>();
            if (bi != null) { bi.color = UiTheme.DividerColor; bi.raycastTarget = false; }
            Image vi = vert.GetComponent<Image>();
            if (vi != null) { vi.color = UiTheme.DividerColor; vi.raycastTarget = false; }
        }

        void EnsureCardSizeButton()
        {
            if (window == null || cancelButton == null) return;
            Transform win = window.transform;
            Transform t = win.Find("CardSizeButton");
            if (t == null)
            {
                GameObject go = UnityEngine.Object.Instantiate(cancelButton.gameObject, cancelButton.transform.parent);
                if (go == null) return;
                go.name = "CardSizeButton";
                go.SetActive(true);
                t = go.transform;
                t.SetParent(win, false);
            }
            RectTransform rt = t as RectTransform;
            SetThemeRect(rt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(-540f, -40f), new Vector2(200f, 50f));
            if (rt != null) { rt.localScale = Vector3.one; rt.localRotation = Quaternion.identity; }

            Text txt = null;
            Transform tt = t.Find("Text");
            if (tt != null) txt = tt.GetComponent<Text>();
            if (txt == null) txt = t.GetComponentInChildren<Text>(true);
            if (txt != null)
            {
                Font f = VamHookPlugin.GetUIFont();
                if (f != null) txt.font = f;
                txt.alignment = TextAnchor.MiddleCenter;
                txt.resizeTextForBestFit = true;
                txt.resizeTextMinSize = 12;
                txt.resizeTextMaxSize = 22;
                txt.fontSize = 22;
                txt.fontStyle = FontStyle.Normal;
                txt.color = UiTheme.Ink;
            }
            Button btn = t.GetComponent<Button>();
            if (btn != null)
            {
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(OnCardSizeButtonClicked);
                m_CardSizeButton = btn;
            }
            UpdateCardSizeButtonLabel();
        }

        void UpdateCardSizeButtonLabel()
        {
            if (m_CardSizeButton == null) return;
            Text txt = null;
            Transform tt = m_CardSizeButton.transform.Find("Text");
            if (tt != null) txt = tt.GetComponent<Text>();
            if (txt == null) txt = m_CardSizeButton.GetComponentInChildren<Text>(true);
            if (txt != null)
                txt.text = "卡片大小：" + Mathf.RoundToInt(cellSize.x / SkinCardBaseW * 100f) + "%";
        }

        void OnCardSizeButtonClicked()
        {
            float cur = cellSize.x;
            float[] sizes = { 280f, 320f, 370f, 420f };
            float w = sizes[0];
            for (int i = 0; i < sizes.Length; i++)
            {
                if (sizes[i] > cur + 0.5f) { w = sizes[i]; break; }
            }
            cellSize = new Vector2(w, w * SkinCardBaseH / SkinCardBaseW);
            UpdateCardSizeButtonLabel();
            SyncDisplayed();
        }

        void ApplyBaseTheme()
        {
            if (window == null) return;
            Transform win = window.transform;

            if (overlay != null)
            {
                Image oi = overlay.GetComponent<Image>();
                if (oi != null) oi.enabled = false;
            }
            Image mainBg = window.GetComponent<Image>();
            if (mainBg != null) UiTheme.StyleImage(mainBg, UiTheme.MainBg, Color.white);

            Transform fp = win.Find("FilePanel");
            if (fp != null)
            {
                Image im = fp.GetComponent<Image>();
                if (im != null) UiTheme.StyleImage(im, UiTheme.FilePanelBg, Color.white);
            }

            if (searchField != null)
            {
                Image im = searchField.GetComponent<Image>();
                if (im != null) UiTheme.StyleImage(im, UiTheme.SearchBg, Color.white);
                if (searchField.placeholder != null)
                {
                    Text pt = searchField.placeholder as Text;
                    if (pt != null) pt.color = new Color(0.50f, 0.48f, 0.45f, 0.95f);
                }
                if (searchField.textComponent != null) searchField.textComponent.color = UiTheme.Ink;
            }
            if (searchCancelButton != null)
            {
                Transform ic = searchCancelButton.transform.Find("Icon");
                if (ic != null)
                {
                    Image im = ic.GetComponent<Image>();
                    if (im != null) im.color = new Color(0.40f, 0.40f, 0.43f, 0.95f);
                }
            }

            if (sortByPopup != null)
            {
                Transform sb = sortByPopup.transform.Find("Button");
                if (sb != null)
                {
                    Image im = sb.GetComponent<Image>();
                    if (im != null) UiTheme.StyleImage(im, UiTheme.ControlBg, Color.white);
                    Text st = sb.GetComponentInChildren<Text>(true);
                    if (st != null) st.color = UiTheme.Ink;
                }
            }

            EnsureCardSizeButton();

            string[] btnNames = { "CancelButton", "MoreOptionsButton", "TopCloseButton", "CardSizeButton" };
            for (int i = 0; i < btnNames.Length; i++)
            {
                Transform bt = win.Find(btnNames[i]);
                if (bt == null) continue;
                Image im = bt.GetComponent<Image>();
                if (im != null) UiTheme.StyleImage(im, UiTheme.ControlBg, Color.white);
                Text tx = bt.GetComponentInChildren<Text>(true);
                if (tx != null) tx.color = UiTheme.Ink;
            }

            UiTheme.StyleToggleStatic(showAutoInstallToggle);
            UiTheme.StyleToggleStatic(showHiddenToggle);
            UiTheme.StyleToggleStatic(onlyFavoritesToggle);

            Transform sg = win.Find("ShowingGroup");
            if (sg != null)
            {
                Image im = sg.GetComponent<Image>();
                if (im != null) UiTheme.StyleImage(im, UiTheme.ShowingBg, Color.white);
                Text st = sg.GetComponentInChildren<Text>(true);
                if (st != null) st.color = UiTheme.Ink;
                string[] pbn = { "FirstPageButton", "LeftButton", "RightButton" };
                for (int i = 0; i < pbn.Length; i++)
                {
                    Transform pb = sg.Find(pbn[i]);
                    if (pb == null) continue;
                    Image pi = pb.GetComponent<Image>();
                    if (pi != null) UiTheme.StyleImage(pi, UiTheme.PageBtnBg, Color.white);
                }
            }

            Transform dep = win.Find("DependencyPreviewPanel");
            if (dep != null)
            {
                Image im = dep.GetComponent<Image>();
                if (im != null) UiTheme.StyleImage(im, UiTheme.DepPanelBg, Color.white);
            }
            ApplyTitleChrome();
        }

        // Start() 末尾（右导航 17 项与左侧栏都已创建）调用
        void ApplyReleaseStartChrome()
        {
            ApplyToggleChrome();
            ApplyLeftSidebarStaticChrome();
            ApplyRightSidebarChrome();
            ApplyTitleChrome();
        }

        void ApplyLeftSidebarStaticChrome()
        {
            if (_sideContainer == null) return;
            Image sbg = _sideContainer.GetComponent<Image>();
            if (sbg != null) sbg.enabled = false;
            VerticalLayoutGroup vlg = _sideContainer.GetComponent<VerticalLayoutGroup>();
            if (vlg != null) vlg.spacing = SkinSidebarSpacing;
        }

        void ApplyToggleChrome()
        {
            UiTheme.StyleToggleState(showAutoInstallToggle);
            UiTheme.StyleToggleState(showHiddenToggle);
            UiTheme.StyleToggleState(onlyFavoritesToggle);
        }

        void ApplyRightSidebarChrome()
        {
            if (window == null) return;
            Transform win = window.transform;
            List<Transform> items = new List<Transform>();
            for (int i = 0; i < win.childCount; i++)
            {
                Transform ch = win.GetChild(i);
                if (ch.name == "DependencyPreviewPanel" || ch.name == "RightSidebarPanel") continue;
                RectTransform rt = ch as RectTransform;
                if (rt == null) continue;
                if (rt.anchorMin.x < 0.99f || rt.anchorMax.x < 0.99f || rt.pivot.x > 0.01f || rt.pivot.y < 0.99f) continue;
                if (ch.GetComponent<UIDynamicButton>() == null && ch.GetComponent<Text>() == null) continue;
                items.Add(ch);
            }
            items.Sort(delegate (Transform a, Transform b)
            {
                return ((RectTransform)b).anchoredPosition.y.CompareTo(((RectTransform)a).anchoredPosition.y);
            });

            if (m_RightButtons == null) m_RightButtons = new List<UIDynamicButton>();
            if (m_RightHeaders == null) m_RightHeaders = new List<Text>();
            m_RightButtons.Clear();
            m_RightHeaders.Clear();

            float y = -SkinRightTop;
            for (int i = 0; i < items.Count; i++)
            {
                Transform ch = items[i];
                RectTransform rt = ch as RectTransform;
                bool isHeader = ch.GetComponent<UIDynamicButton>() == null;
                float h = isHeader ? SkinRightHeaderH : SkinRightH;
                SetThemeRect(rt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(SkinRightX, y), new Vector2(SkinRightW, h));
                if (isHeader)
                {
                    Text ht = ch.GetComponent<Text>();
                    if (ht != null)
                    {
                        ht.fontSize = 30;
                        ht.color = new Color(0.78f, 0.80f, 0.85f, 1f);
                        m_RightHeaders.Add(ht);
                    }
                }
                else
                {
                    UIDynamicButton ub = ch.GetComponent<UIDynamicButton>();
                    Image bi = ch.GetComponent<Image>();
                    if (bi != null) UiTheme.StyleImage(bi, UiTheme.RightButtonBg, Color.white);
                    Text bt = UiTheme.GetButtonText(ub);
                    if (bt != null) bt.color = UiTheme.Ink;
                    m_RightButtons.Add(ub);
                }
                y -= h;
                if (i + 1 < items.Count)
                {
                    bool nextHeader = items[i + 1].GetComponent<UIDynamicButton>() == null;
                    y -= nextHeader ? SkinRightSectionGap : SkinRightButtonGap;
                }
            }
            m_RightBottomY = y;

            RectTransform rp = win.Find("RightSidebarPanel") as RectTransform;
            if (rp == null)
            {
                GameObject go = new GameObject("RightSidebarPanel", typeof(RectTransform));
                rp = go.GetComponent<RectTransform>();
                rp.SetParent(win, false);
                Image ri = go.AddComponent<Image>();
                ri.raycastTarget = false;
                m_RightPanel = rp;
            }
            else m_RightPanel = rp;
            SetThemeRect(rp, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(SkinRightX - 8f, -2f), new Vector2(SkinRightW + 16f, 1608f));
            Image rpi = rp.GetComponent<Image>();
            if (rpi != null) UiTheme.StyleImage(rpi, UiTheme.RightPanelBg, Color.white);
            rp.SetAsFirstSibling();

            PlaceDependencyPanel();
            UpdateRightSelectedHighlight();
        }

        void UpdateRightSelectedHighlight()
        {
            if (titleText != null)
            {
                string key = RightKeyFromTitle(titleText.text);
                if (key.Length > 0) m_RightSelectedKey = key;
            }
            if (m_RightButtons == null) return;
            for (int i = 0; i < m_RightButtons.Count && i < RightKeys.Length; i++)
            {
                UIDynamicButton ub = m_RightButtons[i];
                if (ub == null) continue;
                bool selected = RightKeys[i] == m_RightSelectedKey;
                Image bi = ub.GetComponent<Image>();
                if (bi != null) bi.color = selected ? UiTheme.BlueBg : Color.white;
                Text bt = UiTheme.GetButtonText(ub);
                if (bt != null) bt.color = selected ? Color.white : UiTheme.Ink;
            }
        }

        static string RightKeyFromTitle(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string s = raw;
            int a = s.IndexOf('>');
            int b = s.LastIndexOf('<');
            if (a >= 0 && b > a) s = s.Substring(a + 1, b - a - 1);
            s = s.Trim();
            if (s == "自定义场景") return "custom_scene";
            if (s == "自定义已保存人物") return "custom_saved_person";
            if (s == "自定义人物预设") return "custom_person_preset";
            if (s == "分类场景") return "category_scene";
            if (s == "分类服装") return "category_clothing";
            if (s == "分类头发") return "category_hair";
            if (s == "分类姿势") return "category_pose";
            if (s == "人物预设") return "preset_person";
            if (s == "服装预设") return "preset_clothing";
            if (s == "头发预设") return "preset_hair";
            if (s == "其他预设") return "preset_other";
            if (s == "资源包") return "misc_cua";
            if (s == "全部") return "misc_all";
            return "";
        }

        void ApplyTitleChrome()
        {
            if (titleText == null) return;
            string s = titleText.text;
            if (!string.IsNullOrEmpty(s) && s.IndexOf("<color=green>", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                titleText.text = s.Replace("<color=green>", "<color=#1F2328>").Replace("<color=Green>", "<color=#1F2328>");
            }
            UpdateTitleCountPosition();
            UpdateRightSelectedHighlight();
        }

        public void UpdateTitleCountPosition()
        {
            if (m_HeaderCountBadge == null || titleText == null) return;
            RectTransform hc = m_HeaderCountBadge.rectTransform;
            if (hc == null) return;
            float want = 610f + titleText.preferredWidth + 16f;
            Vector2 pos = hc.anchoredPosition;
            if (Mathf.Abs(pos.x - want) > 0.5f) hc.anchoredPosition = new Vector2(want, pos.y);
        }

        void PlaceDependencyPanel()
        {
            if (_depPanel == null) return;
            RectTransform prt = _depPanel;
            SetThemeRect(prt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(SkinDepX, m_RightBottomY - SkinDepGap), new Vector2(SkinDepW, SkinDepH));
        }
    }
}
