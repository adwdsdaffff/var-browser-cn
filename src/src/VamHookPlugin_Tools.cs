using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace var_browser
{
    // 0.20: 主窗口的「缓存体检 + 清理预演 + 操作记录」以及清理类操作的二次确认。
    // 只加 IMGUI 按钮/面板，不改原清理逻辑（确认后仍调用原来的 RemoveInvalidVars / RemoveOldVersion / UninstallAll）。
    public partial class VamHookPlugin
    {
        enum PendingToolOp
        {
            None,
            CleanInvalid,
            CleanOldVersion,
            UninstallAll,
            CleanCache
        }

        bool m_ShowCacheAudit;
        PackageCacheCleaner.AuditReport m_CacheAudit;
        readonly List<bool> m_CachePicks = new List<bool>();
        bool m_ShowAuditLog;
        List<string> m_AuditLines;
        Vector2 m_AuditScroll;
        string m_ToolMessage = "";

        PendingToolOp m_PendingOp = PendingToolOp.None;
        string m_PendingText = "";
        int m_PendingCount;
        long m_PendingBytes;
        // 0.20: 工具面板收起/切换后让主窗口按当前内容重新量尺寸（GUILayout.Window 只会自动变大、不会自动缩回）
        bool m_WindowResizePending;

        void RequestToolWindowAutoFit()
        {
            m_WindowResizePending = true;
        }

        FileManager.CleanInvalidPreview m_PreviewInvalid;
        int m_PreviewOldKept;
        List<VarPackage> m_PreviewOld;
        int m_PreviewUninstallKept;
        List<string> m_PreviewUninstall;
        string m_PreviewCacheDetail;

        void ClearPendingToolOp()
        {
            m_PendingOp = PendingToolOp.None;
            m_PendingText = "";
            m_PendingCount = 0;
            m_PendingBytes = 0;
            m_PreviewInvalid = null;
            m_PreviewOld = null;
            m_PreviewUninstall = null;
            m_PreviewCacheDetail = null;
            RequestToolWindowAutoFit();
        }

        // ---------------- 清理前预演 / 确认 ----------------

        void BeginCleanInvalidVars()
        {
            m_ShowCacheAudit = false;
            m_ShowAuditLog = false;
            m_ToolMessage = "";
            FileManager.CleanInvalidPreview p = FileManager.GetCleanInvalidPreview();
            m_PreviewInvalid = p;
            int count = p.InvalidNameCount + p.DuplicateExcessCount;
            long bytes = p.InvalidNameBytes + p.DuplicateExcessBytes;
            if (count == 0)
            {
                ClearPendingToolOp();
                m_ToolMessage = "清理无效包：没有发现命名不合规或重复 uid 的包。";
                RequestToolWindowAutoFit();
                return;
            }
            m_PendingOp = PendingToolOp.CleanInvalid;
            m_PendingCount = count;
            m_PendingBytes = bytes;
            m_PendingText = "清理无效包：将把 " + count + " 个包（" + AuditLog.FormatBytes(bytes) + "）移动到 InvalidPackages（不删除文件）"
                + (p.InvalidNameCount > 0 ? "；命名不合规 " + p.InvalidNameCount + " 个" : "")
                + (p.DuplicateExcessCount > 0 ? "；重复 uid " + p.DuplicateGroups + " 组，多余 " + p.DuplicateExcessCount + " 个" : "")
                + "。\n损坏（打不开）的包扫描时才会发现，也会一并移走。";
            RequestToolWindowAutoFit();
        }

        void BeginCleanOldVersion()
        {
            m_ShowCacheAudit = false;
            m_ShowAuditLog = false;
            m_ToolMessage = "";
            int kept;
            List<VarPackage> list = FileManager.GetOldVersionCleanupPreview(out kept);
            m_PreviewOld = list;
            m_PreviewOldKept = kept;
            long bytes = 0;
            for (int i = 0; i < list.Count; i++) bytes += FileManager.PackageFileBytes(list[i]);
            if (list.Count == 0)
            {
                ClearPendingToolOp();
                m_ToolMessage = "清理旧版本：没有可清理的旧版本包" + (kept > 0 ? "（另有 " + kept + " 个旧版本被其它包引用，已保留）。" : "。");
                RequestToolWindowAutoFit();
                return;
            }
            m_PendingOp = PendingToolOp.CleanOldVersion;
            m_PendingCount = list.Count;
            m_PendingBytes = bytes;
            m_PendingText = "清理旧版本：将把 " + list.Count + " 个旧版本包（" + AuditLog.FormatBytes(bytes) + "）移动到 InvalidPackages/OldVersion（不删除文件）"
                + (kept > 0 ? "；另有 " + kept + " 个旧版本被其它包引用，会保留" : "") + "。";
            RequestToolWindowAutoFit();
        }

        void BeginUninstallAllVars()
        {
            m_ShowCacheAudit = false;
            m_ShowAuditLog = false;
            m_ToolMessage = "";
            int kept;
            List<string> list = FileManager.GetUninstallAllPreview(out kept);
            m_PreviewUninstall = list;
            m_PreviewUninstallKept = kept;
            long bytes = 0;
            for (int i = 0; i < list.Count; i++)
            {
                try { bytes += new FileInfo(list[i]).Length; } catch { }
            }
            if (list.Count == 0)
            {
                ClearPendingToolOp();
                m_ToolMessage = "全部卸载：AddonPackages 里没有可卸载的包" + (kept > 0 ? "（" + kept + " 个 AutoInstall 包保留）。" : "。");
                RequestToolWindowAutoFit();
                return;
            }
            m_PendingOp = PendingToolOp.UninstallAll;
            m_PendingCount = list.Count;
            m_PendingBytes = bytes;
            m_PendingText = "全部卸载：将把 AddonPackages 里的 " + list.Count + " 个包（" + AuditLog.FormatBytes(bytes) + "）移回 AllPackages"
                + (kept > 0 ? "；" + kept + " 个 AutoInstall 包保留" : "")
                + "。";
            RequestToolWindowAutoFit();
        }

        void ConfirmPendingToolOp()
        {
            PendingToolOp op = m_PendingOp;
            string action = "";
            string detail = m_PendingText;
            int count = m_PendingCount;
            long bytes = m_PendingBytes;
            string cacheDetail = m_PreviewCacheDetail;
            ClearPendingToolOp();
            try
            {
                switch (op)
                {
                    case PendingToolOp.CleanInvalid:
                        action = "清理无效包";
                        RemoveInvalidVars();
                        break;
                    case PendingToolOp.CleanOldVersion:
                        action = "清理旧版本";
                        RemoveOldVersion();
                        break;
                    case PendingToolOp.UninstallAll:
                        action = "全部卸载";
                        UninstallAll();
                        break;
                    case PendingToolOp.CleanCache:
                        action = "清理缓存";
                        DoCacheCleanupConfirmed(out count, out bytes, out detail);
                        if (!string.IsNullOrEmpty(cacheDetail)) detail = cacheDetail;
                        break;
                    default:
                        return;
                }
            }
            catch (Exception ex)
            {
                m_ToolMessage = action + " 失败：" + ex.Message;
                LogUtil.LogWarning("[var browser] " + action + " failed: " + ex.Message);
                return;
            }
            AuditLog.Log(action, count, bytes, detail);
            m_ToolMessage = action + "：已处理 " + count + " 项" + (bytes > 0 ? "，约 " + AuditLog.FormatBytes(bytes) : "") + "（记录已写入审计日志）";
            RequestToolWindowAutoFit();
            if (op == PendingToolOp.CleanCache)
            {
                m_CacheAudit = PackageCacheCleaner.BuildAudit();
                ResetCachePicks();
            }
        }

        // ---------------- 缓存体检 ----------------

        void ResetCachePicks()
        {
            m_CachePicks.Clear();
            if (m_CacheAudit == null) return;
            for (int i = 0; i < m_CacheAudit.Items.Count; i++)
            {
                PackageCacheCleaner.AuditItem it = m_CacheAudit.Items[i];
                m_CachePicks.Add(it.CanCleanOrphans && it.DefaultClean);
            }
        }

        void OpenCacheAudit()
        {
            m_ShowAuditLog = false;
            m_ToolMessage = "";
            ClearPendingToolOp();
            m_CacheAudit = PackageCacheCleaner.BuildAudit();
            ResetCachePicks();
            m_ShowCacheAudit = true;
            RequestToolWindowAutoFit();
        }

        void BeginCacheCleanup()
        {
            if (m_CacheAudit == null) return;
            int count = 0;
            long bytes = 0;
            string detail = "";
            for (int i = 0; i < m_CacheAudit.Items.Count && i < m_CachePicks.Count; i++)
            {
                PackageCacheCleaner.AuditItem it = m_CacheAudit.Items[i];
                if (!m_CachePicks[i] || it.OrphanFiles == null || it.OrphanFiles.Count == 0) continue;
                count += it.OrphanFiles.Count;
                bytes += it.OrphanBytes;
                if (detail.Length > 0) detail += "、";
                detail += it.Name + " " + it.OrphanFiles.Count + " 个 (" + AuditLog.FormatBytes(it.OrphanBytes) + ")";
            }
            if (count == 0)
            {
                ClearPendingToolOp();
                m_ToolMessage = "没有勾选可清理的孤儿缓存（或它们已经是 0）。";
                return;
            }
            m_PendingOp = PendingToolOp.CleanCache;
            m_PendingCount = count;
            m_PendingBytes = bytes;
            m_PreviewCacheDetail = detail;
            m_PendingText = "清理所选孤儿缓存：将删除 " + count + " 个文件，约 " + AuditLog.FormatBytes(bytes) + "（" + detail + "）。删除后需要时会自动重建。";
            RequestToolWindowAutoFit();
        }

        void DoCacheCleanupConfirmed(out int count, out long bytes, out string detail)
        {
            count = 0;
            bytes = 0;
            detail = m_PreviewCacheDetail ?? "";
            if (m_CacheAudit == null) return;
            for (int i = 0; i < m_CacheAudit.Items.Count && i < m_CachePicks.Count; i++)
            {
                PackageCacheCleaner.AuditItem it = m_CacheAudit.Items[i];
                if (!m_CachePicks[i] || it.OrphanFiles == null || it.OrphanFiles.Count == 0) continue;
                long freed;
                int removed = PackageCacheCleaner.DeleteAuditItem(it, out freed);
                count += removed;
                bytes += freed;
            }
        }

        void OpenAuditLogView()
        {
            m_ShowCacheAudit = false;
            m_ToolMessage = "";
            ClearPendingToolOp();
            m_AuditLines = AuditLog.RecentDisplay(20);
            m_AuditScroll = Vector2.zero;
            m_ShowAuditLog = true;
            RequestToolWindowAutoFit();
        }

        // ---------------- 主窗口工具面板（0.20.1 新布局 + Unity 默认灰皮肤） ----------------

        static GUIStyle s_WrapLabel;
        static GUIStyle WrapLabel()
        {
            if (s_WrapLabel == null)
            {
                s_WrapLabel = new GUIStyle(GUI.skin.label);
                s_WrapLabel.wordWrap = true;
            }
            return s_WrapLabel;
        }

        void DrawToolsPanel()
        {
            if (!string.IsNullOrEmpty(m_ToolMessage))
            {
                GUILayout.Space(4);
                GUILayout.Label(m_ToolMessage, WrapLabel());
            }

            if (m_ShowCacheAudit)
            {
                GUILayout.Space(6);
                DrawCacheAuditPanel();
            }
            if (m_ShowAuditLog)
            {
                GUILayout.Space(6);
                DrawAuditLogPanel();
            }
            if (m_PendingOp != PendingToolOp.None)
            {
                GUILayout.Space(6);
                GUILayout.BeginVertical("box");
                GUILayout.Label(UiText.T("Confirm", "确认操作"));
                GUILayout.Label(m_PendingText, WrapLabel());
                GUILayout.Space(2);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(UiText.T("Confirm", "确认执行")))
                {
                    ConfirmPendingToolOp();
                }
                if (GUILayout.Button(UiText.T("Cancel", "取消")))
                {
                    ClearPendingToolOp();
                }
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
            }
        }

        void DrawCacheAuditPanel()
        {
            GUILayout.BeginVertical("box");
            GUILayout.Label(UiText.T("Cache Audit", "缓存体检"));
            if (m_CacheAudit == null)
            {
                GUILayout.Label("缓存体检：尚未统计");
                GUILayout.EndVertical();
                return;
            }
            GUILayout.Label("共 " + m_CacheAudit.TotalFiles + " 个文件 · " + AuditLog.FormatBytes(m_CacheAudit.TotalBytes) + "  ·  " + m_CacheAudit.BuiltAt);
            int n = m_CacheAudit.Items.Count;
            for (int i = 0; i < n; i++)
            {
                PackageCacheCleaner.AuditItem it = m_CacheAudit.Items[i];
                GUILayout.Label(it.Name + "：" + it.TotalFiles + " 个文件 · " + AuditLog.FormatBytes(it.TotalBytes)
                    + (it.CanCleanOrphans ? "   可清理孤儿 " + it.OrphanFiles.Count + " 个 · " + AuditLog.FormatBytes(it.OrphanBytes) : ""));
                if (it.CanCleanOrphans && it.OrphanFiles.Count > 0)
                {
                    bool pick = i < m_CachePicks.Count && m_CachePicks[i];
                    bool np = GUILayout.Toggle(pick, " 清理「" + it.Name + "」孤儿 " + it.OrphanFiles.Count + " 个 · " + AuditLog.FormatBytes(it.OrphanBytes));
                    if (np != pick && i < m_CachePicks.Count) m_CachePicks[i] = np;
                    if (!string.IsNullOrEmpty(it.Note)) GUILayout.Label(it.Note, WrapLabel());
                }
            }
            GUILayout.Space(2);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(UiText.T("Rescan", "重新体检")))
            {
                m_CacheAudit = PackageCacheCleaner.BuildAudit();
                ResetCachePicks();
                ClearPendingToolOp();
                RequestToolWindowAutoFit();
            }
            if (GUILayout.Button(UiText.T("Clean Selected (Preview)", "清理所选（预演）")))
            {
                BeginCacheCleanup();
            }
            if (GUILayout.Button(UiText.T("Close", "关闭")))
            {
                m_ShowCacheAudit = false;
                m_ToolMessage = "";
                ClearPendingToolOp();
                RequestToolWindowAutoFit();
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }

        void DrawAuditLogPanel()
        {
            GUILayout.BeginVertical("box");
            GUILayout.Label(UiText.T("Audit Log", "操作记录"));
            GUILayout.Label("最近 20 条 · 完整文件 Custom/PluginData/sfishere/var_browser_audit.log（保留最近 7 天 / 200 条）", WrapLabel());
            if (m_AuditLines == null) m_AuditLines = AuditLog.RecentDisplay(20);
            if (m_AuditLines.Count == 0)
            {
                GUILayout.Label(UiText.T("(no records yet)", "（还没有记录）"));
            }
            else
            {
                m_AuditScroll = GUILayout.BeginScrollView(m_AuditScroll, GUILayout.Height(190));
                for (int i = 0; i < m_AuditLines.Count; i++)
                {
                    GUILayout.Label(m_AuditLines[i], WrapLabel());
                }
                GUILayout.EndScrollView();
            }
            GUILayout.Space(2);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(UiText.T("Refresh", "刷新")))
            {
                m_AuditLines = AuditLog.RecentDisplay(20);
                m_AuditScroll = Vector2.zero;
            }
            if (GUILayout.Button(UiText.T("Close", "关闭")))
            {
                m_ShowAuditLog = false;
                m_ToolMessage = "";
                RequestToolWindowAutoFit();
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }
    }
}
