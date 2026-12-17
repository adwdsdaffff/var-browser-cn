using System.IO;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace var_browser
{
    public partial class VamHookPlugin
    {
        //liu修改 显示和隐藏
		public void LgShow()
		{
			VamHookPlugin.m_Show = !VamHookPlugin.m_Show;
		}
        void OpenFileBrowser(string msg)
        {
            LogUtil.Log("receive OpenFileBrowser "+ msg);
        }

        public void Refresh()
        {
            FileManager.Refresh(true);
            MVR.FileManagement.FileManager.Refresh();
            RemoveEmptyFolder("AllPackages");
        }
        public void RemoveInvalidVars()
        {
            FileManager.Refresh(true, true);
            MVR.FileManagement.FileManager.Refresh();
        }
        public void RemoveOldVersion()
        {
            FileManager.Refresh(true, true, true);
            MVR.FileManagement.FileManager.Refresh();
        }
        //https://stackoverflow.com/questions/2811509/c-sharp-remove-all-empty-subdirectories
        private static void RemoveEmptyFolder(string startLocation)
        {
            foreach (var directory in Directory.GetDirectories(startLocation))
            {
                RemoveEmptyFolder(directory);
                if (Directory.GetFiles(directory).Length == 0 &&
                    Directory.GetDirectories(directory).Length == 0)
                {
                    Directory.Delete(directory, false);
                }
            }
        }
        bool m_UninstallAllRunning;
        public void UninstallAll()
        {
            // 0.18.28: 遍历/移动放到后台线程，避免「全部卸载」时 UI 卡住；刷新回到主线程做
            if (m_UninstallAllRunning) return;
            m_UninstallAllRunning = true;
            StartCoroutine(UninstallAllRoutine());
        }

        System.Collections.IEnumerator UninstallAllRoutine()
        {
            int removed = 0;
            int kept = 0;
            string moveError = null;
            HashSet<string> autoInstallSnapshot = FileEntry.AutoInstallLookup != null
                ? new HashSet<string>(FileEntry.AutoInstallLookup)
                : new HashSet<string>();
            System.Threading.Thread worker = new System.Threading.Thread(delegate ()
            {
                try
                {
                    string[] addonVarPaths = Directory.GetFiles("AddonPackages", "*.var", SearchOption.AllDirectories);
                    for (int i = 0; i < addonVarPaths.Length; i++)
                    {
                        string item = addonVarPaths[i];
                        string name = Path.GetFileNameWithoutExtension(item);
                        if (autoInstallSnapshot.Contains(name)) { kept++; continue; }
                        if (!item.StartsWith("AddonPackages")) continue;
                        string targetPath = "AllPackages" + item.Substring("AddonPackages".Length);
                        string dir = Path.GetDirectoryName(targetPath);
                        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                        if (File.Exists(targetPath)) continue;
                        try
                        {
                            File.Move(item, targetPath);
                            removed++;
                        }
                        catch (Exception ex)
                        {
                            if (moveError == null) moveError = item + " -> " + targetPath + " : " + ex.Message;
                        }
                    }
                }
                catch (Exception ex)
                {
                    if (moveError == null) moveError = ex.Message;
                }
            });
            worker.IsBackground = true;
            worker.Start();
            while (worker.IsAlive) yield return null;
            worker.Join(1);

            try
            {
                MVR.FileManagement.FileManager.Refresh();
                var_browser.FileManager.Refresh();
                RemoveEmptyFolder("AddonPackages");
                // 0.18.27: 移动完立即按文件系统重算；AutoInstall 的包保持原样，标记也不动
                var_browser.FileManager.RecalculateInstalledCount();
                if (moveError != null)
                {
                    LogUtil.LogWarning("[var browser] uninstall move failed: " + moveError);
                }
                string logLine = "[var browser] uninstall all: removed " + removed + ", kept auto-install " + kept;
                LogUtil.Log(logLine);
                try
                {
                    string logDir = "Custom/PluginData/sfishere";
                    if (!Directory.Exists(logDir)) Directory.CreateDirectory(logDir);
                    File.AppendAllText(logDir + "/uninstall.log", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + logLine + "\n");
                }
                catch
                {
                }
            }
            finally
            {
                m_UninstallAllRunning = false;
            }
        }
        public void OpenHubBrowse()
        {
            SuperController.singleton.ActivateWorldUI();
            m_HubBrowse.Show();
        }
        public void OpenCustomScene()
        {
            //自定义的不需要安装
            m_FileBrowser.onlyInstalled = false;
            ShowFileBrowser("自定义场景", "json", "Saves/scene", true);
        }
        public void OpenCustomSavedPerson()
        {
            //自定义的不需要安装
            m_FileBrowser.onlyInstalled = false;
            ShowFileBrowser("自定义已保存人物", "json", "Saves/Person", true);
        }
        public void OpenPersonPreset()
        {
            //自定义的不需要安装
            m_FileBrowser.onlyInstalled = false;
            ShowFileBrowser("自定义人物预设", "vap", "Custom/Atom/Person", true, false);
        }
        public void OpenCategoryScene()
        {
            ShowFileBrowser("分类场景", "json", "Saves/scene");
        }
        public void OpenCategoryClothing()
        {
            ShowFileBrowser("分类服装", "vam", "Custom/Clothing", false, false);
        }
        public void OpenCategoryHair()
        {
            ShowFileBrowser("分类头发", "vam", "Custom/Hair", false, false);
        }
        public void OpenCategoryPose()
        {
            ShowFileBrowser("分类姿势", "json|vap", "Custom/Atom/Person/Pose", false, false);
        }
        public void OpenPresetPerson()
        {
            ShowFileBrowser("人物预设", "vap", "Custom/Atom/Person", false, false);
        }
        public void OpenPresetClothing()
        {
            ShowFileBrowser("服装预设", "vap", "Custom/Clothing", false, false);
        }
        public void OpenPresetHair()
        {
            ShowFileBrowser("头发预设", "vap", "Custom/Hair", false, false);
        }
        public void OpenPresetOther()
        {
            ShowFileBrowser("其他预设", "vap", "Custom", false, false);
        }
        public void OpenMiscCUA()
        {
            ShowFileBrowser("资源包", "assetbundle", "Custom", false, false);
        }
        public void OpenMiscAll()
        {
            ShowFileBrowser("全部", "var", "", false, false);
        }
    }
}
