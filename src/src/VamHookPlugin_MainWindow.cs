using System;
using System.Collections.Generic;
using UnityEngine;

namespace var_browser
{
    // 0.20.1: 主窗口布局改版（浏览｜工具 分段 + 分组按钮 + 危险操作区），
    // 样式按用户要求改回 0.20.0 的 Unity 默认灰皮肤（不自定义皮肤/圆角/透明度）。
    public partial class VamHookPlugin
    {
        // 主窗口页签：0 = 浏览，1 = 工具
        int m_MainTab;

        void DrawSectionHeader(string text)
        {
            GUILayout.Space(8);
            GUILayout.Label(text);
            GUILayout.Space(1);
        }

        // 浏览页：自定义 / 分类 / 预设 / 杂项 四组、两列默认按钮
        void DrawBrowsePage()
        {
            bool canOpen = m_FileBrowser != null;
            GUI.enabled = canOpen;

            DrawSectionHeader(UiText.T("Custom", "自定义"));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(UiText.T("Scene", "场景"))) OpenCustomScene();
            if (GUILayout.Button(UiText.T("Saved Person", "已存人物"))) OpenCustomSavedPerson();
            GUILayout.EndHorizontal();
            if (GUILayout.Button(UiText.T("Person Preset", "人物预设"))) OpenPersonPreset();

            DrawSectionHeader(UiText.T("Category", "分类"));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(UiText.T("Scene", "场景"))) OpenCategoryScene();
            if (GUILayout.Button(UiText.T("Clothing", "服装"))) OpenCategoryClothing();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(UiText.T("Hair", "头发"))) OpenCategoryHair();
            if (GUILayout.Button(UiText.T("Pose", "姿势"))) OpenCategoryPose();
            GUILayout.EndHorizontal();

            DrawSectionHeader(UiText.T("Preset", "预设"));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(UiText.T("Person", "人物"))) OpenPresetPerson();
            if (GUILayout.Button(UiText.T("Clothing", "服装"))) OpenPresetClothing();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(UiText.T("Hair", "头发"))) OpenPresetHair();
            if (GUILayout.Button(UiText.T("Other", "其他"))) OpenPresetOther();
            GUILayout.EndHorizontal();

            DrawSectionHeader(UiText.T("Misc", "杂项"));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(UiText.T("AssetBundle", "资源包"))) OpenMiscCUA();
            if (GUILayout.Button(UiText.T("All", "全部"))) OpenMiscAll();
            GUILayout.EndHorizontal();

            GUI.enabled = true;
            GUILayout.Space(4);
            GUILayout.Label(string.Format(UiText.T("Shortcuts:  custom scene {0}  ·  category scene {1}  ·  show/hide {2}", "快捷键：自定义场景 {0} · 分类场景 {1} · 显示/隐藏 {2}"),
                CustomSceneKey.keyPattern, CategorySceneKey.keyPattern, UIKey.keyPattern));
        }

        // 工具页：常规 / 检查与记录 / 危险操作 → 工具面板 → Hub 浏览
        void DrawToolsPage()
        {
            DrawSectionHeader(UiText.T("General", "常规"));
            if (GUILayout.Button(UiText.T("Refresh", "刷新"))) Refresh();
            if (GUILayout.Button(UiText.T("GC", "清理内存")))
            {
                DAZMorphMgr.singleton.cache.Clear();
                ImageLoadingMgr.singleton.ClearCache();
                GC.Collect();
                Resources.UnloadUnusedAssets();
            }
            Settings.Instance.ReduceTextureSize.Value = GUILayout.Toggle(Settings.Instance.ReduceTextureSize.Value, UiText.T("Reduce Texture Size", "缩小纹理尺寸"));

            DrawSectionHeader(UiText.T("Inspect & Log", "检查与记录"));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(UiText.T("Cache Audit", "缓存体检"))) OpenCacheAudit();
            if (GUILayout.Button(UiText.T("Audit Log", "操作记录"))) OpenAuditLogView();
            GUILayout.EndHorizontal();

            DrawSectionHeader(UiText.T("Danger Zone", "危险操作"));
            Color oldContent = GUI.contentColor;
            GUI.contentColor = new Color(1f, 0.36f, 0.32f, 1f);
            if (GUILayout.Button(UiText.T("Remove Invalid Vars", "清理无效包"))) BeginCleanInvalidVars();
            if (GUILayout.Button(UiText.T("Remove Old Version", "清理旧版本"))) BeginCleanOldVersion();
            if (GUILayout.Button(UiText.T("Uninstall All", "全部卸载"))) BeginUninstallAllVars();
            GUI.contentColor = oldContent;
            GUILayout.Label(UiText.T("Only moves files into InvalidPackages — never deletes. You always see a preview and confirm first.",
                "只移动到 InvalidPackages，不删除文件。每次都会先显示影响面，再确认。"));

            DrawToolsPanel();

            GUILayout.Space(6);
            if (GUILayout.Button(UiText.T("Hub Browse", "Hub 浏览"))) OpenHubBrowse();
        }

        private void DragWnd(int windowsid)
        {
            // 旧的缩放行为：显示比例与旧版一致（− 1.0× +，减到 <1 进迷你模式）
            string statusText = "● " + FileManager.s_InstalledCount + (string.IsNullOrEmpty(prograssText) ? "" : " " + prograssText);
            GUILayout.BeginHorizontal();
            GUILayout.Label("var browser", GUILayout.Width(78)); // 旧版没有标题文字；布局里保留这行标题
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("−", GUILayout.Width(22)))
            {
                m_UIScale = DisplayScale - 0.2f;
                if (m_UIScale < 1)
                {
                    MiniMode = true;
                    m_Rect.height = 50;
                }
                m_UIScale = Mathf.Max(m_UIScale, 1);
                Settings.Instance.UIScale.Value = m_UIScale;
                RestrcitUIRect();
            }
            GUILayout.Label(string.Format("{0:0.0}x", DisplayScale), GUILayout.Width(38));
            GUI.enabled = DisplayScale < MaxUserScale - 0.05f;
            if (GUILayout.Button("+", GUILayout.Width(22)))
            {
                if (MiniMode)
                {
                    m_UIScale = 1;
                    MiniMode = false;
                }
                else
                {
                    float cap = MaxUserScale;
                    if (m_UIScale < cap) m_UIScale = Mathf.Min(m_UIScale + 0.2f, cap);
                }
                Settings.Instance.UIScale.Value = m_UIScale;
                RestrcitUIRect();
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            // 0.20.1: 状态（● 19/19）单独一行放在 var browser 下面，避免和缩放按钮挤一行
            GUILayout.Label(statusText);

            if (!MiniMode && UnavailableFeatures != null && UnavailableFeatures.Count > 0)
            {
                GUILayout.Label(string.Format(UiText.T("Some features unavailable: {0} (see BepInEx log)", "部分功能不可用：{0}（详见 BepInEx 日志）"),
                    string.Join(", ", UnavailableFeatures.ToArray())));
            }

            // 迷你模式：旧版同样的两个场景按钮
            if (MiniMode)
            {
                GUILayout.BeginHorizontal();
                GUI.enabled = m_FileBrowser != null;
                if (GUILayout.Button(UiText.T("1.Scene", "1.场景")))
                {
                    m_FileBrowser.onlyInstalled = false;
                    ShowFileBrowser("自定义场景", "json", "Saves/scene", true);
                }
                if (GUILayout.Button(UiText.T("2.Scene", "2.场景")))
                {
                    ShowFileBrowser("分类场景", "json", "Saves/scene");
                }
                GUI.enabled = true;
                GUILayout.EndHorizontal();
                return;
            }

            // 页签（默认皮肤两个按钮；当前页签用背景色表示）
            Color oldBg = GUI.backgroundColor;
            GUILayout.Space(2);
            GUILayout.BeginHorizontal();
            GUI.backgroundColor = m_MainTab == 0 ? new Color(0.72f, 0.86f, 1f, 1f) : oldBg;
            if (GUILayout.Button(UiText.T("Browse", "浏览")))
            {
                if (m_MainTab != 0) { m_MainTab = 0; RequestToolWindowAutoFit(); }
            }
            GUI.backgroundColor = m_MainTab == 1 ? new Color(0.72f, 0.86f, 1f, 1f) : oldBg;
            if (GUILayout.Button(UiText.T("Tools", "工具")))
            {
                if (m_MainTab != 1) { m_MainTab = 1; RequestToolWindowAutoFit(); }
            }
            GUI.backgroundColor = oldBg;
            GUILayout.EndHorizontal();

            bool ready = m_FileManagerInited && m_UIInited;
            if (!ready)
            {
                GUILayout.Label(m_UIInited ? UiText.T("Scanning packages...", "正在扫描包…") : UiText.T("var browser is starting...", "var browser 正在启动…"));
            }
            else if (m_MainTab == 0)
            {
                DrawBrowsePage();
            }
            else
            {
                DrawToolsPage();
            }
        }
    }
}
