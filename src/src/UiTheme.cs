using UnityEngine;
using UnityEngine.UI;

namespace var_browser
{
    /// <summary>
    /// 0.20 发布版皮肤：暖白圆角窗口 + 白卡片 + 蓝色选中 + 深色右栏。
    /// 所有 Sprite 只生成一次（9-slice），颜色/圆角统一由这里管理。
    /// </summary>
    static class UiTheme
    {
        public const int Radius = 20;

        public static readonly Color Ink = new Color(0.12f, 0.13f, 0.16f, 1f);
        public static readonly Color Muted = new Color(0.36f, 0.35f, 0.38f, 1f);
        public static readonly Color BlueText = new Color(0.10f, 0.42f, 0.92f, 1f);
        public static readonly Color BlueBg = new Color(0.18f, 0.49f, 0.96f, 1f);
        public static readonly Color SelectedRowBg = new Color(0.82f, 0.91f, 1f, 0.98f);
        public static readonly Color DividerColor = new Color(0.76f, 0.74f, 0.70f, 1f);
        public static readonly Color White = Color.white;
        public static readonly Color Transparent = new Color(1f, 1f, 1f, 0f);

        static readonly Color Border = new Color(0.82f, 0.80f, 0.77f, 0.95f);

        static Sprite s_mainBg, s_filePanelBg, s_leftButtonBg, s_tabTrackBg, s_searchBg, s_controlBg,
            s_togglePanelBg, s_toggleBoxBg, s_showingBg, s_pageBtnBg, s_cardBg, s_rightPanelBg,
            s_rightButtonBg, s_depPanelBg, s_chipMissingBg, s_chipNeedBg, s_chipInstalledBg;

        public static Sprite MainBg { get { return s_mainBg != null ? s_mainBg : (s_mainBg = UiSprites.Rounded(Radius, new Color(0.972f, 0.960f, 0.942f, 0.995f), Border, 1f)); } }
        public static Sprite FilePanelBg { get { return s_filePanelBg != null ? s_filePanelBg : (s_filePanelBg = UiSprites.Rounded(Radius, new Color(0.930f, 0.917f, 0.898f, 0.96f), new Color(0.84f, 0.82f, 0.79f, 0.85f), 1f)); } }
        public static Sprite LeftButtonBg { get { return s_leftButtonBg != null ? s_leftButtonBg : (s_leftButtonBg = UiSprites.Rounded(Radius, new Color(1f, 1f, 1f, 0.88f), new Color(0.87f, 0.85f, 0.82f, 0.75f), 1f)); } }
        public static Sprite TabTrackBg { get { return s_tabTrackBg != null ? s_tabTrackBg : (s_tabTrackBg = UiSprites.Rounded(Radius, new Color(0.925f, 0.91f, 0.89f, 1f), new Color(0.87f, 0.85f, 0.82f, 0.8f), 1f)); } }
        public static Sprite SearchBg { get { return s_searchBg != null ? s_searchBg : (s_searchBg = UiSprites.Rounded(Radius, new Color(1f, 1f, 1f, 0.97f), Border, 1f)); } }
        public static Sprite ControlBg { get { return s_controlBg != null ? s_controlBg : (s_controlBg = UiSprites.Rounded(Radius, new Color(1f, 1f, 1f, 0.95f), Border, 1f)); } }
        public static Sprite TogglePanelBg { get { return s_togglePanelBg != null ? s_togglePanelBg : (s_togglePanelBg = UiSprites.Rounded(Radius, new Color(1f, 1f, 1f, 0.72f), Border, 1f)); } }
        public static Sprite ToggleBoxBg { get { return s_toggleBoxBg != null ? s_toggleBoxBg : (s_toggleBoxBg = UiSprites.Rounded(Radius, new Color(1f, 1f, 1f, 0.95f), new Color(0.78f, 0.76f, 0.73f, 0.9f), 1f)); } }
        public static Sprite ShowingBg { get { return s_showingBg != null ? s_showingBg : (s_showingBg = UiSprites.Rounded(Radius, new Color(0.985f, 0.978f, 0.965f, 0.92f), Border, 1f)); } }
        public static Sprite PageBtnBg { get { return s_pageBtnBg != null ? s_pageBtnBg : (s_pageBtnBg = UiSprites.Rounded(Radius, new Color(0.93f, 0.92f, 0.90f, 0.95f), Border, 1f)); } }
        public static Sprite CardBg { get { return s_cardBg != null ? s_cardBg : (s_cardBg = UiSprites.Rounded(Radius, new Color(1f, 1f, 1f, 0.995f), new Color(0.86f, 0.84f, 0.81f, 0.9f), 1f)); } }
        public static Sprite RightPanelBg { get { return s_rightPanelBg != null ? s_rightPanelBg : (s_rightPanelBg = UiSprites.Rounded(Radius, new Color(0.165f, 0.17f, 0.19f, 0.93f), new Color(0.32f, 0.33f, 0.36f, 0.9f), 1f)); } }
        public static Sprite RightButtonBg { get { return s_rightButtonBg != null ? s_rightButtonBg : (s_rightButtonBg = UiSprites.Rounded(Radius, new Color(0.975f, 0.98f, 0.985f, 0.96f), Color.clear, 0f)); } }
        public static Sprite DepPanelBg { get { return s_depPanelBg != null ? s_depPanelBg : (s_depPanelBg = UiSprites.Rounded(Radius, new Color(0.985f, 0.98f, 0.97f, 0.99f), new Color(0.86f, 0.84f, 0.81f, 0.9f), 1f)); } }
        public static Sprite ChipMissingBg { get { return s_chipMissingBg != null ? s_chipMissingBg : (s_chipMissingBg = UiSprites.Rounded(Radius, new Color(1f, 0.88f, 0.87f, 1f), Color.clear, 0f)); } }
        public static Sprite ChipNeedBg { get { return s_chipNeedBg != null ? s_chipNeedBg : (s_chipNeedBg = UiSprites.Rounded(Radius, new Color(1f, 0.93f, 0.80f, 1f), Color.clear, 0f)); } }
        public static Sprite ChipInstalledBg { get { return s_chipInstalledBg != null ? s_chipInstalledBg : (s_chipInstalledBg = UiSprites.Rounded(Radius, new Color(0.90f, 0.92f, 0.95f, 1f), Color.clear, 0f)); } }

        public static void StyleImage(Image im, Sprite sp, Color color)
        {
            if (im == null) return;
            if (sp != null) im.sprite = sp;
            im.type = Image.Type.Sliced;
            im.color = color;
        }

        public static void StyleCard(Image im)
        {
            if (im == null) return;
            im.sprite = CardBg;
            im.type = Image.Type.Sliced;
            // 不改 color：保留 FileButton 原生的已安装/自动安装/收藏状态色
        }

        public static Text GetButtonText(UIDynamicButton ub)
        {
            if (ub == null) return null;
            Text bt = null;
            try { bt = ub.buttonText; } catch { bt = null; }
            if (bt == null) { Transform tt = ub.transform.Find("Text"); if (tt != null) bt = tt.GetComponent<Text>(); }
            return bt;
        }

        // 左栏一行按钮/页签的选中态：页签=白底深色粗体 vs 透明灰字（轨道由 SidePairRow0 承担）；普通行=浅蓝底蓝字
        public static void StyleLeftButton(UIDynamicButton ub, bool isTab, bool selected)
        {
            if (ub == null) return;
            Image bi = ub.GetComponent<Image>();
            if (bi != null)
            {
                bi.sprite = LeftButtonBg;
                bi.type = Image.Type.Sliced;
                bi.color = isTab ? (selected ? White : Transparent) : (selected ? SelectedRowBg : White);
            }
            Text bt = GetButtonText(ub);
            if (bt == null) return;
            bt.color = isTab ? (selected ? Ink : Muted) : (selected ? BlueText : Ink);
            if (isTab)
            {
                bt.fontStyle = selected ? FontStyle.Bold : FontStyle.Normal;
                LayoutElement le = ub.GetComponent<LayoutElement>();
                if (le != null)
                {
                    le.preferredHeight = 38f;
                    le.minHeight = 38f;
                }
            }
            else if (bt.fontStyle != FontStyle.Normal)
            {
                bt.fontStyle = FontStyle.Normal;
            }
        }

        public static void StyleToggleStatic(Toggle tg)
        {
            if (tg == null) return;
            Transform t = tg.transform;
            Transform panel = t.Find("Panel");
            if (panel != null)
            {
                Image pi = panel.GetComponent<Image>();
                if (pi != null) StyleImage(pi, TogglePanelBg, White);
            }
            Transform bgT = t.Find("Background");
            if (bgT != null)
            {
                Image bi = bgT.GetComponent<Image>();
                if (bi != null) StyleImage(bi, ToggleBoxBg, White);
                Transform ck = bgT.Find("Checkmark");
                if (ck != null)
                {
                    Image ci = ck.GetComponent<Image>();
                    if (ci != null) ci.color = BlueBg;
                }
            }
            Transform lbl = t.Find("Label");
            if (lbl != null)
            {
                Text lt = lbl.GetComponent<Text>();
                if (lt != null) lt.color = Ink;
            }
            StyleToggleState(tg);
        }

        public static void StyleToggleState(Toggle tg)
        {
            if (tg == null) return;
            bool on = tg.isOn;
            Transform t = tg.transform;
            Transform panel = t.Find("Panel");
            if (panel != null)
            {
                Image pi = panel.GetComponent<Image>();
                if (pi != null) pi.color = on ? new Color(0.82f, 0.91f, 1f, 0.98f) : new Color(0.94f, 0.925f, 0.905f, 0.96f);
            }
            Transform lbl = t.Find("Label");
            if (lbl != null)
            {
                Text lt = lbl.GetComponent<Text>();
                if (lt != null) lt.color = on ? BlueText : Ink;
            }
        }
    }
}
