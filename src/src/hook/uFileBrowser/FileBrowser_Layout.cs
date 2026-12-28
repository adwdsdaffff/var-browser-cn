using System;
using UnityEngine;
using UnityEngine.UI;

namespace var_browser
{
    // 0.20.1 P2/P3 剩余布局（样式保持 0.20.0 原生 Unity 灰，不动任何贴图/颜色）：
    //  1) 顶栏排序：隐藏原生 "Sort By" 标签，按钮铺满整个 UIPopup 宽度 → 一个整宽的原生下拉按钮；
    //     下拉列表的显示文字中文化（底层 popupValues 仍是枚举名，SetSortBy 的解析逻辑不变）。
    //  2) 底栏：新增「…」按钮；「限制」滑块整块默认收起，点「…」后在 ShowingGroup 左侧展开；
    //     隐藏「跳到第一页」按钮（只保留计数 + 上一页/下一页）。
    public partial class FileBrowser
    {
        Button m_MoreOptionsButton;
        Button m_TopCloseButton;
        Text m_HeaderSortText;
        Text m_HeaderCountBadge;
        string m_HeaderCountText = "";
        int m_HeaderTotal = -1;
        float m_GridOffsetX = 0f;
        Transform m_LimitRoot;
        RectTransform m_ShowingGroupRect;
        bool m_LimitControlsOpen;
        bool m_LayoutChromeApplied;

        const float ShowingGroupShiftForMoreButton = 70f;

        static string SortByDisplayLabel(string raw)
        {
            switch (raw)
            {
                case "AtoZ": return "名称 A→Z";
                case "ZtoA": return "名称 Z→A";
                case "NewToOld": return "从新到旧";
                case "OldToNew": return "从旧到新";
                case "NewToOldPackage": return "按包：从新到旧";
                case "OldToNewPackage": return "按包：从旧到新";
                default: return null;
            }
        }

        void ApplyLayoutChrome()
        {
            if (m_LayoutChromeApplied) return;
            try
            {
                ApplySortDropdownChrome();
                ApplyBottomBarChrome();
                ApplyTopBarLayout();
                ApplyContentHeaderLayout();
                ApplyDividers();
                ApplyBaseTheme();
                m_LayoutChromeApplied = true;
            }
            catch (Exception ex)
            {
                LogUtil.LogWarning("[var browser] apply filebrowser layout failed: " + ex.Message);
            }
        }

        void ApplySortDropdownChrome()
        {
            if (sortByPopup == null) return;
            try
            {
                UIPopup popup = sortByPopup;
                string[] raw = popup.popupValues;
                if (raw != null)
                {
                    for (int i = 0; i < raw.Length; i++)
                    {
                        string label = SortByDisplayLabel(raw[i]);
                        if (label != null) popup.setDisplayPopupValue(i, label);
                    }
                }
                // 原生是「Sort By + 按钮」两段；把标签隐掉、按钮撑满，变成一个完整的下拉框。
                if (popup.labelText != null)
                {
                    popup.labelText.gameObject.SetActive(false);
                }
                if (popup.topButton != null)
                {
                    RectTransform rt = popup.topButton.transform as RectTransform;
                    if (rt != null)
                    {
                        // 原生：anchor 拉伸、anchoredPosition.x=52.5、sizeDelta=(-115,-10)（左侧给 "Sort By" 留位）。
                        // 只把 x 归零/宽度拉满，高度 50 与垂直位置保持原样（与搜索框同高）。
                        rt.anchoredPosition = new Vector2(0f, rt.anchoredPosition.y);
                        rt.sizeDelta = new Vector2(0f, rt.sizeDelta.y);
                    }
                }
                // 让顶部按钮文字马上改用刚设置的显示值（SetCurrentValue 内部读 _displayPopupValues）。
                // InitUI 时 onValueChangeHandlers 还没挂（Start 里才挂），不会触发 SetSortBy。
                popup.currentValue = _sortBy.ToString();
            }
            catch (Exception ex)
            {
                LogUtil.LogWarning("[var browser] sort dropdown layout failed: " + ex.Message);
            }
        }

        void ApplyBottomBarChrome()
        {
            // 1) ShowingGroup：去掉「第一页」按钮（简化底栏分页），并左移给「…」让位。
            Transform showingGroup = transform.Find("MainPanel/ShowingGroup");
            if (showingGroup != null)
            {
                m_ShowingGroupRect = showingGroup as RectTransform;
                Transform first = showingGroup.Find("FirstPageButton");
                if (first != null) first.gameObject.SetActive(false);
                if (m_ShowingGroupRect != null)
                {
                    Vector2 pos = m_ShowingGroupRect.anchoredPosition;
                    m_ShowingGroupRect.anchoredPosition = new Vector2(pos.x - ShowingGroupShiftForMoreButton, pos.y);
                }
            }

            // 2) 「限制」整块（Limit 标签 + Slider + 数值）：默认收起，展开时放在 ShowingGroup 左侧。
            if (limitSlider != null)
            {
                Transform root = limitSlider.transform;
                if (root.parent != null && root.parent != window.transform) root = root.parent;
                m_LimitRoot = root;
                RectTransform lrt = root as RectTransform;
                if (lrt != null) lrt.anchoredPosition = new Vector2(-755f, lrt.anchoredPosition.y);
                Transform label = root.Find("Text");
                if (label != null)
                {
                    Text lt = label.GetComponent<Text>();
                    if (lt != null) lt.text = "限制";
                }
                root.gameObject.SetActive(false);
            }
            m_LimitControlsOpen = false;

            // 3) 「…」按钮：克隆原生「取消」按钮（原生灰底图 + 原生字体风格），点一下展开/收起「限制」。
            if (cancelButton != null && m_MoreOptionsButton == null)
            {
                GameObject go = UnityEngine.Object.Instantiate(cancelButton.gameObject, cancelButton.transform.parent);
                if (go != null)
                {
                    go.name = "MoreOptionsButton";
                    go.SetActive(true);
                    RectTransform rt = go.transform as RectTransform;
                    if (rt != null)
                    {
                        rt.anchorMin = new Vector2(1f, 0f);
                        rt.anchorMax = new Vector2(1f, 0f);
                        rt.pivot = new Vector2(1f, 0f);
                        rt.anchoredPosition = new Vector2(-15f, 15f);
                        rt.sizeDelta = new Vector2(64f, 50f);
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
                            t.text = "…";
                            t.alignment = TextAnchor.MiddleCenter;
                        }
                    }
                    Button b = go.GetComponent<Button>();
                    if (b != null)
                    {
                        b.onClick.RemoveAllListeners();
                        b.onClick.AddListener(ToggleLimitControls);
                    }
                    m_MoreOptionsButton = b;
                }
            }
        }

        void ToggleLimitControls()
        {
            m_LimitControlsOpen = !m_LimitControlsOpen;
            if (m_LimitRoot != null) m_LimitRoot.gameObject.SetActive(m_LimitControlsOpen);
        }

        // ================= mockup 骨架布局（原生灰，2026-12-27 用热重载 + 实机截图调出来的数值） =================
        // 顶栏顺序：搜索（左）→ 过滤（紧跟）→ 状态 → 排序下拉 → × 关闭（右）。
        void ApplyTopBarLayout()
        {
            if (searchField != null)
            {
                RectTransform rt = searchField.transform as RectTransform;
                if (rt != null)
                {
                    rt.anchorMin = new Vector2(0f, 1f);
                    rt.anchorMax = new Vector2(0f, 1f);
                    rt.pivot = new Vector2(0f, 1f);
                    rt.anchoredPosition = new Vector2(15f, -15f);
                    rt.sizeDelta = new Vector2(520f, 50f);
                }
            }
            if (searchCancelButton != null)
            {
                RectTransform rt = searchCancelButton.transform as RectTransform;
                if (rt != null)
                {
                    rt.anchorMin = new Vector2(0f, 1f);
                    rt.anchorMax = new Vector2(0f, 1f);
                    rt.pivot = new Vector2(1f, 1f);
                    rt.anchoredPosition = new Vector2(530f, -22f);
                    rt.sizeDelta = new Vector2(35f, 35f);
                }
            }
            PlaceTopToggle(showAutoInstallToggle, 720f);
            PlaceTopToggle(showHiddenToggle, 990f);
            PlaceTopToggle(onlyFavoritesToggle, 1260f);
            // 注意：这个 fork 里 FileBrowser.statusField 字段没被 InitUI 赋值（一直为 null），
            // 真正的状态文字节点是 MainPanel/StatusText，这里按节点名找。
            Transform statusTf = transform.Find("MainPanel/StatusText");
            if (statusTf != null)
            {
                RectTransform st = statusTf as RectTransform;
                st.anchorMin = new Vector2(0f, 1f);
                st.anchorMax = new Vector2(1f, 1f);
                st.pivot = new Vector2(0.5f, 0.5f);
                st.offsetMin = new Vector2(1400f, -65f);
                st.offsetMax = new Vector2(-430f, -15f);
            }
            if (sortByPopup != null)
            {
                RectTransform rt = sortByPopup.transform as RectTransform;
                if (rt != null)
                {
                    rt.anchorMin = new Vector2(1f, 1f);
                    rt.anchorMax = new Vector2(1f, 1f);
                    rt.pivot = new Vector2(0.5f, 1f);
                    rt.anchoredPosition = new Vector2(-254f, -10f);
                    rt.sizeDelta = new Vector2(340f, 60f);
                }
            }
            if (cancelButton != null && m_TopCloseButton == null)
            {
                GameObject go = UnityEngine.Object.Instantiate(cancelButton.gameObject, cancelButton.transform.parent);
                if (go != null)
                {
                    go.name = "TopCloseButton";
                    go.SetActive(true);
                    RectTransform rt = go.transform as RectTransform;
                    if (rt != null)
                    {
                        rt.anchorMin = new Vector2(1f, 1f);
                        rt.anchorMax = new Vector2(1f, 1f);
                        rt.pivot = new Vector2(1f, 1f);
                        rt.anchoredPosition = new Vector2(-10f, -15f);
                        rt.sizeDelta = new Vector2(64f, 50f);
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
                            t.text = "×";
                            t.alignment = TextAnchor.MiddleCenter;
                        }
                    }
                    Button b = go.GetComponent<Button>();
                    if (b != null)
                    {
                        b.onClick.RemoveAllListeners();
                        b.onClick.AddListener(OnTopCloseClicked);
                    }
                    m_TopCloseButton = b;
                }
            }
        }

        void PlaceTopToggle(Toggle t, float centerX)
        {
            if (t == null) return;
            RectTransform rt = t.transform as RectTransform;
            if (rt == null) return;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(centerX, -40f);
            rt.sizeDelta = new Vector2(260f, 50f);
        }

        void OnTopCloseClicked()
        {
            if (cancelButton != null) cancelButton.onClick.Invoke();
        }

        // 内容区：整块左移 110 居中（左栏挪进面板后，主面板 2450 + 右侧栏 200 会偏右；实测左移 110 后左右留白对称）；
        // 卡片区容器左边让给左栏、上边让给标题行；标题挪到网格上方；右上角加「排序：…」灰字；标题右边加「N 项」。
        void ApplyContentHeaderLayout()
        {
            RectTransform rootRt = transform as RectTransform;
            if (rootRt != null)
            {
                Vector2 omin = rootRt.offsetMin;
                Vector2 omax = rootRt.offsetMax;
                rootRt.offsetMin = new Vector2(SkinRootShiftX - SkinRootWiden * 0.5f, omin.y);
                rootRt.offsetMax = new Vector2(SkinRootShiftX + SkinRootWiden * 0.5f, omax.y);
            }

            Transform filePanel = transform.Find("MainPanel/FilePanel");
            RectTransform frt = filePanel as RectTransform;
            if (frt != null)
            {
                frt.offsetMin = new Vector2(550f, 80f);
                frt.offsetMax = new Vector2(-15f, -168f);
            }

            if (titleText != null)
            {
                RectTransform trt = titleText.transform as RectTransform;
                if (trt != null)
                {
                    trt.anchorMin = new Vector2(0f, 1f);
                    trt.anchorMax = new Vector2(0f, 1f);
                    trt.pivot = new Vector2(0f, 1f);
                    trt.anchoredPosition = new Vector2(610f, -102f);
                }
            }

            if (m_HeaderSortText == null && window != null)
            {
                m_HeaderSortText = CreateLayoutText("HeaderSortInfo", "", 24, new Color(0.38f, 0.38f, 0.38f, 1f), 700f, 44f);
                if (m_HeaderSortText != null)
                {
                    RectTransform ht = m_HeaderSortText.transform as RectTransform;
                    ht.anchorMin = new Vector2(1f, 1f);
                    ht.anchorMax = new Vector2(1f, 1f);
                    ht.pivot = new Vector2(1f, 1f);
                    ht.anchoredPosition = new Vector2(-15f, -108f);
                    m_HeaderSortText.alignment = TextAnchor.MiddleRight;
                }
            }
            if (m_HeaderCountBadge == null && window != null)
            {
                m_HeaderCountBadge = CreateLayoutText("HeaderCountBadge", "", 24, new Color(0.42f, 0.42f, 0.44f, 1f), 300f, 40f);
                if (m_HeaderCountBadge != null)
                {
                    RectTransform ct = m_HeaderCountBadge.transform as RectTransform;
                    ct.anchorMin = new Vector2(0f, 1f);
                    ct.anchorMax = new Vector2(0f, 1f);
                    ct.pivot = new Vector2(0f, 1f);
                    ct.anchoredPosition = new Vector2(785f, -110f);
                    m_HeaderCountBadge.alignment = TextAnchor.MiddleLeft;
                }
            }
            UpdateHeaderInfoText();
            UpdateTitleCountPosition();
        }

        // 卡片保持原生 370×420 / 间距 5；列数按卡片区实际可用宽度算，再把剩余横向余量平分到左右（整块网格居中）。
        void UpdateAdaptiveColumnCount()
        {
            try
            {
                float width = 0f;
                if (fileContent != null) width = fileContent.rect.width;
                if (width < 50f && filesScrollRect != null && filesScrollRect.viewport != null) width = filesScrollRect.viewport.rect.width;
                if (width < 50f && window != null)
                {
                    RectTransform wrt = window.transform as RectTransform;
                    if (wrt != null) width = wrt.rect.width - 710f; // 左让 595、右让 15、Viewport 内边距 50+50
                }
                if (width < 50f) return;
                float stride = cellSize.x + cellSpacing.x;
                if (stride < 1f) return;
                int cols = Mathf.FloorToInt((width + cellSpacing.x) / stride);
                if (cols < 1) cols = 1;
                columnCount = cols;
                float used = cols * cellSize.x + (cols - 1) * cellSpacing.x;
                m_GridOffsetX = width > used + 1f ? (width - used) * 0.5f : 0f;
            }
            catch (Exception ex)
            {
                LogUtil.LogVerbose("[var browser] adaptive columns failed: " + ex.Message);
            }
        }

        Text CreateLayoutText(string name, string text, int fontSize, Color color, float w, float h)
        {
            if (window == null) return null;
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(window.transform, false);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(0f, 0f);
            rt.sizeDelta = new Vector2(w, h);
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            Text t = go.AddComponent<Text>();
            Font f = VamHookPlugin.GetUIFont();
            if (f == null) f = Resources.GetBuiltinResource<Font>("Arial.ttf");
            t.font = f;
            t.fontSize = fontSize;
            t.color = color;
            t.alignment = TextAnchor.MiddleLeft;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = false;
            t.text = text;
            return t;
        }

        void UpdateHeaderInfoText()
        {
            string label = SortByDisplayLabel(_sortBy.ToString());
            if (label == null) label = _sortBy.ToString();
            if (m_HeaderSortText != null)
            {
                m_HeaderSortText.text = "排序：" + label + (string.IsNullOrEmpty(m_HeaderCountText) ? "" : " · " + m_HeaderCountText);
            }
            if (m_HeaderCountBadge != null)
            {
                m_HeaderCountBadge.text = m_HeaderTotal >= 0 ? (m_HeaderTotal + " 项") : "";
            }
        }
    }
}
