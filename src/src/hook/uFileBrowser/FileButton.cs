using Prime31.MessageKit;
using System.Runtime.InteropServices;
//using MVR.FileManagement;
using System;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using SimpleJSON;
using System.Text.RegularExpressions;
using System.Collections.Generic;

namespace var_browser
{
    public class FileButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler, IEventSystemHandler
    {
        // 0.20: 右键卡片 = 点卡片右上角的齿轮，打开同一个 OptionsPanel（后台安装/卸载/收藏/自动安装/隐藏）
        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData != null && eventData.button == PointerEventData.InputButton.Right && browser != null)
            {
                if (m_OptionsButton != null) m_OptionsButton.onClick.Invoke();
            }
        }

        public void InitUI(uFileBrowser.FileButton ui)
        {
            this.button=ui.button;
            this.button.onClick.RemoveAllListeners();
            this.buttonImage=ui.buttonImage;
            UiTheme.StyleCard(this.buttonImage);
            this.fileIcon=ui.fileIcon;
            this.altIcon=ui.altIcon;
            this.label=ui.label;
            this.selectedSprite = ui.selectedSprite;
            this.renameButton=ui.renameButton;
            this.deleteButton= ui.deleteButton;
            this.favoriteToggle=ui.favoriteToggle;
            this.hiddenToggle=ui.hiddenToggle;
            this.useFileAsTemplateToggle = ui.useFileAsTemplateToggle;
            this.fullPathLabel=ui.fullPathLabel;
            this.rectTransform=ui.rectTransform;
            // 0.20.1: 卡片「齿轮」是 prefab 里的 OptionsButton（点击经 UIHoverPopup.TogglePopup 打开 OptionsPanel）。
            // 它不在原生 uFileBrowser.FileButton 的字段里，按节点名取；默认隐藏，悬停卡片才显示。
            m_OptionsButtonTransform = transform.Find("OptionsButton");
            if (m_OptionsButtonTransform != null)
            {
                m_OptionsButton = m_OptionsButtonTransform.GetComponent<Button>();
                // 齿轮从原生的右下角挪到卡片右上角（mockup 位置），命中区 50×50 不变
                RectTransform ort = m_OptionsButtonTransform as RectTransform;
                if (ort != null)
                {
                    ort.anchorMin = new Vector2(1f, 1f);
                    ort.anchorMax = new Vector2(1f, 1f);
                    ort.pivot = new Vector2(0.5f, 0.5f);
                    ort.anchoredPosition = new Vector2(-35f, -35f);
                }
                m_AllowOptions = true;
            }
            EnsureTagEditButton();
            ApplyOptionsPanelChrome();
            // 新挂上的组件先按「未悬停」处理，等真正的 OnPointerEnter / OnEnable 再判断
            m_PointerInside = false;
            RefreshBadgeVisibility();
        }

        // 0.20: 齿轮选项面板统一成皮肤面板；收藏/隐藏等长标签缩小并自适应，避免被面板/按钮裁切
        void ApplyOptionsPanelChrome()
        {
            Transform panel = transform.Find("OptionsPanel");
            if (panel == null) return;
            Image img = panel.GetComponent<Image>();
            if (img != null) UiTheme.StyleImage(img, UiTheme.DepPanelBg, Color.white);
            FitOptionToggleLabel(favoriteToggle);
            FitOptionToggleLabel(hiddenToggle);
        }

        static void FitOptionToggleLabel(Toggle tg)
        {
            if (tg == null) return;
            Transform lbl = tg.transform.Find("Label");
            if (lbl == null) return;
            Text t = lbl.GetComponent<Text>();
            if (t == null) return;
            t.fontSize = 20;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 13;
            t.resizeTextMaxSize = 20;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.color = UiTheme.Ink;
        }

        // 0.20: 「编辑标签」放进齿轮选项面板（左侧一列，自动安装开关上方）
        void EnsureTagEditButton()
        {
            Transform panel = transform.Find("OptionsPanel");
            if (panel == null || panel.Find("TagEditButton") != null) return;
            Transform template = panel.Find("RenameButton");
            if (template == null) return;
            GameObject go = UnityEngine.Object.Instantiate(template.gameObject, panel);
            if (go == null) return;
            go.name = "TagEditButton";
            go.SetActive(true);
            RectTransform rt = go.transform as RectTransform;
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 0f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(85f, 130f);
                rt.sizeDelta = new Vector2(160f, 40f);
                rt.localScale = Vector3.one;
                rt.localRotation = Quaternion.identity;
            }
            Transform tt = go.transform.Find("Text");
            if (tt != null)
            {
                Text tx = tt.GetComponent<Text>();
                if (tx != null)
                {
                    tx.text = "编辑标签";
                    tx.alignment = TextAnchor.MiddleCenter;
                    tx.color = new Color(0.20f, 0.20f, 0.20f, 1f);
                }
            }
            Button b = go.GetComponent<Button>();
            if (b != null)
            {
                b.onClick.RemoveAllListeners();
                b.onClick.AddListener(OnEditTagsClick);
            }
        }

        void OnEditTagsClick()
        {
            if (browser != null) browser.OpenTagEditorForPath(fullPath);
        }

        public Button button;
        public Image buttonImage;
        public Image fileIcon;
        public RawImage altIcon;
        public Text label;
        public Sprite selectedSprite;
        public Button renameButton;
        public Button deleteButton;
        public Toggle favoriteToggle;
        public Toggle hiddenToggle;
        public Toggle useFileAsTemplateToggle;
        public Text fullPathLabel;
        public RectTransform rectTransform;

        //[HideInInspector]
        public string text;

        //[HideInInspector]
        public string textLowerInvariant;

        //[HideInInspector]
        public string fullPath;

        // 0.18.25: 最近加载的场景路径（由 SuperControllerHook 写入），用于“正在使用”判断
        public static string s_LastLoadedScenePath;
        bool uninstallConfirming;
        // 0.18.26: 第一次点卸载时临时改掉浏览器标题，3 秒后恢复
        string m_SavedBrowserTitle;
        bool m_SavedTitleBestFit;
        int m_SavedTitleMinSize;
        int m_SavedTitleMaxSize;

        //[HideInInspector]
        public string removedPrefix;

        //[HideInInspector]
        public bool isDir;

        //[HideInInspector]
        public string imgPath;

        private FileBrowser browser;
        // ---- 0.20.1 P3: 卡片角标默认隐藏，鼠标悬停在卡片上时才显示 ----
        // 角标 = 后台安装(renameButton) / 卸载(deleteButton) / 收藏(favoriteToggle) /
        //       自动安装(useFileAsTemplateToggle) / 隐藏(hiddenToggle)。
        // “允许显示”由 Set()/RefreshInstallStatus()/RefreshUninstallButton() 维护（原来是直接 SetActive），
        // 真正显隐还要 && m_PointerInside，所以没有 hover 的卡片不会常驻一排按钮。
        bool m_PointerInside;
        bool m_AllowRename, m_AllowDelete, m_AllowFavorite, m_AllowAutoInstall, m_AllowHidden;
        Transform m_OptionsButtonTransform;
        Button m_OptionsButton;
        bool m_AllowOptions;

        void ApplyBadge(GameObject go, bool allowed)
        {
            if (go == null) return;
            bool active = allowed && m_PointerInside;
            if (go.activeSelf != active) go.SetActive(active);
        }

        void RefreshBadgeVisibility()
        {
            if (renameButton != null) ApplyBadge(renameButton.gameObject, m_AllowRename);
            if (deleteButton != null) ApplyBadge(deleteButton.gameObject, m_AllowDelete);
            if (favoriteToggle != null) ApplyBadge(favoriteToggle.gameObject, m_AllowFavorite);
            if (useFileAsTemplateToggle != null) ApplyBadge(useFileAsTemplateToggle.gameObject, m_AllowAutoInstall);
            if (hiddenToggle != null) ApplyBadge(hiddenToggle.gameObject, m_AllowHidden);
            if (m_OptionsButtonTransform != null) ApplyBadge(m_OptionsButtonTransform.gameObject, m_AllowOptions);
        }

        // 卡片（及其池化复用）被重新 SetActive(true)/显示时，若鼠标已经在卡片范围内，
        // EventSystem 可能不会补发 OnPointerEnter（它认为目标没变），这里按屏幕坐标补一次判断。
        bool IsPointerOverCard()
        {
            try
            {
                RectTransform rt = transform as RectTransform;
                if (rt == null) return false;
                Canvas canvas = GetComponentInParent<Canvas>();
                Camera cam = null;
                if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
                {
                    cam = canvas.worldCamera;
                }
                return RectTransformUtility.RectangleContainsScreenPoint(rt, Input.mousePosition, cam);
            }
            catch
            {
                return false;
            }
        }

        void SetRenameBadge(bool allowed) { m_AllowRename = allowed; ApplyBadge(renameButton != null ? renameButton.gameObject : null, allowed); }
        void SetDeleteBadge(bool allowed) { m_AllowDelete = allowed; ApplyBadge(deleteButton != null ? deleteButton.gameObject : null, allowed); }
        void SetFavoriteBadge(bool allowed) { m_AllowFavorite = allowed; ApplyBadge(favoriteToggle != null ? favoriteToggle.gameObject : null, allowed); }
        void SetAutoInstallBadge(bool allowed) { m_AllowAutoInstall = allowed; ApplyBadge(useFileAsTemplateToggle != null ? useFileAsTemplateToggle.gameObject : null, allowed); }
        void SetHiddenBadge(bool allowed) { m_AllowHidden = allowed; ApplyBadge(hiddenToggle != null ? hiddenToggle.gameObject : null, allowed); }

        public void OnPointerEnter(PointerEventData eventData)
        {
            m_PointerInside = true;
            RefreshBadgeVisibility();
            if ((bool)browser)
            {
                browser.OnFilePointerEnter(this);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            m_PointerInside = false;
            RefreshBadgeVisibility();
            if ((bool)browser)
            {
                browser.OnFilePointerExit(this);
            }
        }

        public void Select()
        {
            button.transition = Selectable.Transition.None;
            buttonImage.overrideSprite = selectedSprite;
        }

        public void Unselect()
        {
            button.transition = Selectable.Transition.SpriteSwap;
            buttonImage.overrideSprite = null;
        }

        void InstallInBackground()
        {
            LogUtil.Log("InstallInBackground "+fullPath);
            if (browser != null)
            {
                if (browser.inGame)
                {
                    EnsureInstalled();
                }
                else
                {
                    try
                    {
                        //有些var包里的dep不是全的，所有需要确保安装
                        if (fullPath.EndsWith(".json"))
                        {
                            using (FileEntryStream fileEntryStream = FileManager.OpenStream(fullPath))
                            {
                                using (StreamReader streamReader = new StreamReader(fileEntryStream.Stream))
                                {
                                    string aJSON = streamReader.ReadToEnd();
                                    bool dirty = EnsureInstalledByText(aJSON);
                                    if (dirty)
                                    {
                                        MVR.FileManagement.FileManager.Refresh();
                                        var_browser.FileManager.Refresh();
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception e)
                    {
                        LogUtil.Log(e.ToString());
                    }
                    OnInstalled(true);
                }
            }
        }
        public void OnClick()
        {
            LogUtil.LogVerbose("OnClick "+this.fullPath);
            if (browser!=null)
            {
                // 0.19: 场景条目像「确认卸载」一样点两次：第一次只把按钮文字改成「确认加载?」并在标题栏提示，
                // 不安装依赖也不加载；3 秒内再点同一个条目才继续下面的安装 + 加载流程。
                if (browser.IsSceneClickToLoadContext())
                {
                    if (!browser.BeginOrConfirmSceneLoad(this))
                    {
                        return;
                    }
                }
                if (browser.inGame)
                {
                    EnsureInstalled();
                    browser.OnFileClick(this);
                }
                else
                {
                    try
                    {
                        if (fullPath.EndsWith(".json"))
                        {
                            using (FileEntryStream fileEntryStream = FileManager.OpenStream(fullPath))
                            {
                                using (StreamReader streamReader = new StreamReader(fileEntryStream.Stream))
                                {
                                    string aJSON = streamReader.ReadToEnd();
                                    bool dirty = EnsureInstalledByText(aJSON);
                                    if (dirty)
                                    {
                                        MVR.FileManagement.FileManager.Refresh();
                                        var_browser.FileManager.Refresh();
                                    }
                                }
                            }
                        }
                    }
                    catch(Exception e)
                    {
                        LogUtil.Log(e.ToString());
                    }
                    

                    OnInstalled(true);
                    browser.OnFileClick(this);
                }
            }
        }

        // 场景「确认加载」状态：第一次点击时把条目文字临时换成「确认加载?」，恢复时换回原名。
        string m_SceneLoadOriginalLabel;
        public void SetSceneLoadConfirmLabel(bool confirming)
        {
            if (label == null) return;
            if (confirming)
            {
                if (m_SceneLoadOriginalLabel == null) m_SceneLoadOriginalLabel = label.text;
                label.text = "确认加载?";
            }
            else
            {
                if (m_SceneLoadOriginalLabel != null) label.text = m_SceneLoadOriginalLabel;
                m_SceneLoadOriginalLabel = null;
            }
        }

        public void OnDeleteClick()
        {
            if ((bool)browser)
            {
                browser.OnDeleteClick(this);
            }
        }

        public void OnHiddenChange(bool b)
        {
            if ((bool)browser)
            {
                browser.OnHiddenChange(this, b);
            }
        }

        public void OnFavoriteChange(bool b)
        {
            if ((bool)browser)
            {
                browser.OnFavoriteChange(this, b);
                RefreshInstallStatus();
            }
        }
        public void OnSetAutoInstall(bool b)
        {
            bool flag = false;
            FileEntry fileEntry = var_browser.FileManager.GetFileEntry(fullPath, true);
            if (fileEntry != null && (fileEntry is VarFileEntry))
            {
                bool dirty=fileEntry.SetAutoInstall(b);
                if (dirty) flag = true;
            }
            else if (fileEntry != null && (fileEntry is SystemFileEntry))
            {
                bool dirty = fileEntry.SetAutoInstall(b);
                if (dirty) flag = true;
            }
            if (flag)
            {
                MVR.FileManagement.FileManager.Refresh();
                //刷新自己，这里会发事件出来
                var_browser.FileManager.Refresh();
            }
            // 0.18.27: 安装/卸载后立即刷新按钮状态，不等扫描完成的消息（点一次就变蓝）
            RefreshInstallStatus();
        }
        public void EnsureInstalled()
        {
            LogUtil.Log("EnsureInstalled " + fullPath);
            string text = File.ReadAllText(fullPath);
            EnsureInstalledInternal(text);
        }
        public static bool EnsureInstalledByText(string text)
        {
            //Regex varInVapRegex = new Regex(@"""([^\\\/\:\*\?\""\<\>\.]+)\.([^\\\/\:\*\?\""\<\>\.]+)\.(\w+):");
            //var ms = varInVapRegex.Matches(text);
            //HashSet<string> set = new HashSet<string>();

            //foreach (Match item in ms)
            //{
            //    set.Add(string.Format("{0}.{1}.{2}", item.Groups[1], item.Groups[2], item.Groups[3]));
            //}
            var set= VarNameParser.Parse(text);
            if (set == null)
                return false;

            bool flag = false;
            foreach (var key in set)
            {
                LogUtil.Log("Try Install " + key);
                VarPackage package = FileManager.GetPackage(key);
                if (package != null)
                {
                    bool dirty=package.InstallRecursive();
                    if (dirty) flag = true;
                }
                else
                {
                    //如果是因为查某个具体version的var包失败的话，尝试安装最新包
                    if (!key.EndsWith(".latest"))
                    {
                        string newKey = key.Substring(0, key.LastIndexOf('.'))+ ".latest";
                        LogUtil.LogWarning("install try latest version:" + newKey);
                        VarPackage packageNewest = FileManager.GetPackage(newKey);
                        if (packageNewest != null)
                        {
                            bool dirty = packageNewest.InstallRecursive();
                            if (dirty) flag = true;
                        }
                    }
                }
            }
            if (flag)
                return true;
            return false;
        }

        public static void EnsureInstalledInternal(string text)
        {
            LogUtil.Log("FileButton.EnsureInstalledInternal");

            bool dirty=EnsureInstalledByText(text);
            if (dirty)
            {
                MVR.FileManagement.FileManager.Refresh();
                var_browser.FileManager.Refresh();
            }
        }

        public void OnInstalled(bool b)
        {
            LogUtil.LogVerbose("OnInstalled " + b+" "+ fullPath);
            bool flag = false;
            FileEntry fileEntry = FileManager.GetFileEntry(ResolveLookupPath(), true);//自动在 AllPackages/AddonPackages 间切换
            if (fileEntry != null && (fileEntry is VarFileEntry))
            {
                var entry = fileEntry as VarFileEntry;
                //卸载
                if (!b)
                {
                    bool dirty=entry.Package.UninstallSelf();
                    if (dirty) flag = true;
                }
                else
                {
                    bool dirty = entry.Package.InstallRecursive();
                    if (dirty) flag = true;
                }
            }
            else if (fileEntry != null && (fileEntry is SystemFileEntry))
            {
                SystemFileEntry entry = fileEntry as SystemFileEntry;
                LogUtil.Log("OnInstalled " + entry.Path+" isVar:"+ entry.isVar);
                if (entry.isVar)
                {
                    if (!b)
                    {
                        bool dirty = entry.Uninstall();
                    if (dirty) flag = true;
                    }

                    else
                    {
                        bool dirty = entry.Install();
                        if (dirty) flag = true;

                    }
                }
                else
                {
                    LogUtil.Log("impossible filebutton OnInstalled");
                }
            }
            if (flag)
            {
                // 0.20: 写入审计日志（安装 / 卸载）
                try
                {
                    VarPackage auditPkg = null;
                    VarFileEntry auditVfe = fileEntry as VarFileEntry;
                    if (auditVfe != null) auditPkg = auditVfe.Package;
                    if (auditPkg == null)
                    {
                        SystemFileEntry auditSfe = fileEntry as SystemFileEntry;
                        if (auditSfe != null) auditPkg = auditSfe.package;
                    }
                    if (auditPkg != null) AuditLog.Log(b ? "安装" : "卸载", 1, FileManager.PackageFileBytes(auditPkg), auditPkg.Uid);
                }
                catch
                {
                }
                MVR.FileManagement.FileManager.Refresh();
                //刷新自己，这里会发事件出来
                var_browser.FileManager.Refresh();
            }
            // 0.18.27: 安装/卸载后立即刷新按钮状态，不等扫描完成的消息（点一次就变蓝）
            RefreshInstallStatus();
        }


        void OnEnable()
        {
            MessageKit.addObserver(MessageDef.FileManagerRefresh, OnFileManagerRefresh);
            // 列表重建/池化复用时会先 SetActive(false) 再立刻 SetActive(true)，EventSystem 不一定会补发
            // OnPointerEnter；这里按鼠标坐标自检一下，避免鼠标还停在卡片上但角标不出现。
            m_PointerInside = IsPointerOverCard();
            RefreshBadgeVisibility();
        }
        void OnDisable()
        {
            // 池化/重绑后不保留 hover 状态：下次真正悬停时再由 OnPointerEnter 打开角标
            m_PointerInside = false;
            MessageKit.removeObserver(MessageDef.FileManagerRefresh, OnFileManagerRefresh);
        }
        void OnFileManagerRefresh()
        {
            RefreshInstallStatus();
        }
        public void Set(FileBrowser b, string txt, string path, bool dir, bool hidden, bool hiddenModifiable, bool favorite,bool isAutoInstall, bool allowUseFileAsTemplateSelect, bool isTemplate, bool isTemplateModifiable)
        {
            CancelInvoke("ResetUninstallConfirm");
            RestoreBrowserTitle();
            uninstallConfirming = false;
            // 0.18.27: 按钮是池化复用的，先清掉上一条的选中态，避免“点 A 后 B 显示成选中”
            Unselect();
            altIcon.texture = null;
            rectTransform = GetComponent<RectTransform>();
            browser = b;
            // 按钮被复用/重新绑定到别的条目：若它正处于场景「确认加载?」状态，让浏览器先收掉
            if (browser != null) browser.CancelSceneLoadConfirmIf(this);
            text = txt;
            textLowerInvariant = txt.ToLowerInvariant();
            fullPath = path;//这个路径是uid:子路径，这种格式
            isDir = dir;
            label.text = text;

            this.button.onClick.RemoveAllListeners();
            this.button.onClick.AddListener(OnClick);

            if (fullPathLabel != null)
            {
                fullPathLabel.text = fullPath;
            }
            if (isDir)
            {
                fileIcon.sprite = b.folderIcon;
            }
            else
            {
                fileIcon.sprite = b.GetFileIcon(txt);
            }

            if (hiddenToggle != null)
            {
                hiddenToggle.isOn = hidden;
                if (hiddenModifiable)
                {
                    hiddenToggle.interactable = true;
                    hiddenToggle.onValueChanged.RemoveAllListeners();
                    hiddenToggle.onValueChanged.AddListener(OnHiddenChange);
                }
                else
                {
                    hiddenToggle.interactable = false;
                }
            }
            //deleteButton.transform.Find("Text").GetComponent<Text>().text = "Install In Background";
            renameButton.transform.Find("Text").GetComponent<Text>().text = "后台安装";
            var rt = renameButton.GetComponent<RectTransform>();
            // 0.20: 右列标准按钮宽 160（与卸载/编辑标签对齐），避免和左侧「编辑标签」重叠
            rt.sizeDelta = new Vector2(160,40);
            rt.anchoredPosition = new Vector2(-90, 130);

            useFileAsTemplateToggle.transform.Find("Label").GetComponent<Text>().text = "自动安装";

            this.buttonImage.color = Color.white;
            if (browser.inGame)
            {
                SetDeleteBadge(false);
                deleteButton.onClick.RemoveAllListeners();
                deleteButton.onClick.AddListener(OnUninstallClick);

                SetRenameBadge(true);
                renameButton.onClick.RemoveAllListeners();
                renameButton.onClick.AddListener(InstallInBackground);

                SetHiddenBadge(false);

                SetFavoriteBadge(false);

                SetAutoInstallBadge(false);

                // 0.18.27: 场景/服装列表也要按当前条目重算颜色，避免池化复用残留上一条的“已安装”蓝
                RefreshInstallStatus();
            }
            else
            {
                SetDeleteBadge(false);//ensureInstallButton
                deleteButton.onClick.RemoveAllListeners();
                deleteButton.onClick.AddListener(OnUninstallClick);

                SetRenameBadge(true);
                renameButton.onClick.RemoveAllListeners();
                renameButton.onClick.AddListener(InstallInBackground);

                SetHiddenBadge(false);
                //是否喜爱
                SetFavoriteBadge(true);
                favoriteToggle.onValueChanged.RemoveAllListeners();
                favoriteToggle.isOn = favorite;
                favoriteToggle.onValueChanged.AddListener(OnFavoriteChange);
                //安装
                SetAutoInstallBadge(true);
                useFileAsTemplateToggle.onValueChanged.RemoveAllListeners();
                useFileAsTemplateToggle.isOn = isAutoInstall;
                useFileAsTemplateToggle.onValueChanged.AddListener(OnSetAutoInstall);

                RefreshInstallStatus();

            }
        }
        void RefreshInstallStatus()
        {
            useFileAsTemplateToggle.onValueChanged.RemoveAllListeners();
                favoriteToggle.onValueChanged.RemoveAllListeners();
            bool isInstalled = false;
            bool isAutoInstall = false;
            bool isFavorite = false;
            FileEntry fileEntry = var_browser.FileManager.GetFileEntry(fullPath, true);
            if (fileEntry != null && fileEntry is VarFileEntry)
            {
                isInstalled = fileEntry.IsInstalled();
                isAutoInstall = fileEntry.IsAutoInstall();
                isFavorite = fileEntry.IsFavorite();
            }
            else if (fileEntry != null && fileEntry is SystemFileEntry)
            {
                isInstalled = fileEntry.IsInstalled();
                isAutoInstall = fileEntry.IsAutoInstall();
                isFavorite = fileEntry.IsFavorite();
            }
            else
            {
                //插件安装之后，路径可能变了：用局部变量换一次路径再查，
                //绝不能再改写成员 fullPath —— 否则按钮池复用时会串到别的条目上
                string lookupPath = fullPath;
                if (lookupPath.StartsWith("AllPackages"))
                {
                    lookupPath = "AddonPackages" + lookupPath.Substring("AllPackages".Length);
                }
                else if (lookupPath.StartsWith("AddonPackages"))
                {
                    lookupPath = "AllPackages" + lookupPath.Substring("AddonPackages".Length);
                }
                fileEntry = var_browser.FileManager.GetFileEntry(lookupPath, true);
                if (fileEntry != null)
                {
                    isInstalled = fileEntry.IsInstalled();
                    isAutoInstall = fileEntry.IsAutoInstall();
                    isFavorite = fileEntry.IsFavorite();
                }
                else
                {
                    // 0.18.27: 安装触发的刷新会先清空全局索引，这期间其他按钮查不到条目。
                    // 查不到就保留当前状态，不能武断刷成“未安装”的白色。
                    favoriteToggle.onValueChanged.AddListener(OnFavoriteChange);
                    useFileAsTemplateToggle.onValueChanged.AddListener(OnSetAutoInstall);
                    return;
                }
            }

            favoriteToggle.isOn = isFavorite;
            useFileAsTemplateToggle.isOn = isAutoInstall;
            favoriteToggle.onValueChanged.AddListener(OnFavoriteChange);
            useFileAsTemplateToggle.onValueChanged.AddListener(OnSetAutoInstall);

            UpdateButtonImageColor(isInstalled, isAutoInstall, isFavorite);
            RefreshUninstallButton(fileEntry);
        }
        void UpdateButtonImageColor(bool isInstalled, bool isAutoInstall,bool isFavorite)
        {
            if (isAutoInstall)
            {
                this.buttonImage.color = new Color32(255, 150, 0, 255);
                return;
            }
            if (isInstalled)
            {
                this.buttonImage.color = new Color32(120, 220, 255, 255);
                return;
            }
            if (isFavorite)
            {
                this.buttonImage.color = new Color32(255, 125, 175, 255);
                return;
            }
            this.buttonImage.color = Color.white;
        }

        // 0.18.27: 安装/卸载后 fullPath 可能还指向旧根目录（AllPackages <-> AddonPackages），
        // 查询时自动换一次路径，但绝不写回成员 fullPath（避免按钮池复用串状态）。
        string ResolveLookupPath()
        {
            if (var_browser.FileManager.GetFileEntry(fullPath, true) != null)
            {
                return fullPath;
            }
            string other = null;
            if (fullPath.StartsWith("AllPackages"))
            {
                other = "AddonPackages" + fullPath.Substring("AllPackages".Length);
            }
            else if (fullPath.StartsWith("AddonPackages"))
            {
                other = "AllPackages" + fullPath.Substring("AddonPackages".Length);
            }
            if (other != null && var_browser.FileManager.GetFileEntry(other, true) != null)
            {
                return other;
            }
            return fullPath;
        }

        static VarPackage GetPackageOfEntry(FileEntry fileEntry)
        {
            VarFileEntry varEntry = fileEntry as VarFileEntry;
            if (varEntry != null)
            {
                return varEntry.Package;
            }
            SystemFileEntry sysEntry = fileEntry as SystemFileEntry;
            if (sysEntry != null && sysEntry.isVar)
            {
                return sysEntry.package;
            }
            return null;
        }

        // 0.18.26: 列表里的“卸载”按钮。包内条目（VarFileEntry）和包列表（SystemFileEntry, isVar）
        // 都支持；只对已安装的包显示，正在被当前场景使用时禁用并提示。
        void RefreshUninstallButton(FileEntry fileEntry)
        {
            if (deleteButton == null)
            {
                return;
            }

            VarPackage pkg = GetPackageOfEntry(fileEntry);
            if (pkg == null || !pkg.Path.StartsWith("AddonPackages/"))
            {
                SetDeleteBadge(false);
                return;
            }

            bool inUse = IsPackageInUse(pkg);
            SetDeleteBadge(true);
            deleteButton.interactable = !inUse;
            Transform textTransform = deleteButton.transform.Find("Text");
            Text txt = textTransform != null ? textTransform.GetComponent<Text>() : null;
            if (txt != null)
            {
                if (inUse)
                {
                    txt.text = "正在使用";
                }
                else if (uninstallConfirming)
                {
                    txt.text = "确认卸载?";
                }
                else
                {
                    txt.text = "卸载";
                }
            }
        }

        public static bool IsPackageInUse(VarPackage pkg)
        {
            string scenePath = s_LastLoadedScenePath;
            if (string.IsNullOrEmpty(scenePath) || pkg == null)
            {
                return false;
            }
            string prefix = pkg.Uid + ":/";
            return scenePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                || string.Equals(scenePath, pkg.Path, StringComparison.OrdinalIgnoreCase);
        }

        public void OnUninstallClick()
        {
            FileEntry fileEntry = var_browser.FileManager.GetFileEntry(ResolveLookupPath(), true);
            VarPackage pkg = GetPackageOfEntry(fileEntry);
            if (pkg == null)
            {
                return;
            }
            if (IsPackageInUse(pkg))
            {
                SuperController.LogError("[var browser] 该包正在被当前场景使用，先加载其他场景再卸载");
                return;
            }
            if (!uninstallConfirming)
            {
                uninstallConfirming = true;
                int sceneCount = CountScenes(pkg);
                string msg = "将卸载 " + pkg.Uid + "（包含 " + sceneCount + " 个场景）";
                LogUtil.Log("[var browser] " + msg);
                if (browser != null)
                {
                    m_SavedBrowserTitle = browser.titleText != null ? browser.titleText.text : null;
                    if (browser.titleText != null)
                    {
                        // 标题栏宽度有限，长句会被截成“将卸载”三个字；临时让字号自适应整句
                        m_SavedTitleBestFit = browser.titleText.resizeTextForBestFit;
                        m_SavedTitleMinSize = browser.titleText.resizeTextMinSize;
                        m_SavedTitleMaxSize = browser.titleText.resizeTextMaxSize;
                        browser.titleText.resizeTextForBestFit = true;
                        browser.titleText.resizeTextMinSize = 8;
                        browser.titleText.resizeTextMaxSize = 20;
                    }
                    browser.SetTitle(msg);
                }
                RefreshInstallStatus();
                Invoke("ResetUninstallConfirm", 3f);
                return;
            }
            CancelInvoke("ResetUninstallConfirm");
            RestoreBrowserTitle();
            uninstallConfirming = false;
            ExecuteUninstall(pkg);
        }

        void RestoreBrowserTitle()
        {
            if (m_SavedBrowserTitle != null && browser != null)
            {
                browser.SetTitle(m_SavedBrowserTitle);
                if (browser.titleText != null)
                {
                    browser.titleText.resizeTextForBestFit = m_SavedTitleBestFit;
                    browser.titleText.resizeTextMinSize = m_SavedTitleMinSize;
                    browser.titleText.resizeTextMaxSize = m_SavedTitleMaxSize;
                }
                m_SavedBrowserTitle = null;
            }
        }

        void ResetUninstallConfirm()
        {
            uninstallConfirming = false;
            RestoreBrowserTitle();
            RefreshInstallStatus();
        }

	void ExecuteUninstall(VarPackage pkg)
	{
		bool dirty = pkg.UninstallSelf();
		if (dirty)
		{
			LogUtil.Log("[var browser] uninstalled package " + pkg.Uid);
			try { AuditLog.Log("卸载", 1, FileManager.PackageFileBytes(pkg), pkg.Uid); } catch { }
			MVR.FileManagement.FileManager.Refresh();
			var_browser.FileManager.Refresh();
		}
        }

        static int CountScenes(VarPackage pkg)
        {
            int count = 0;
            try
            {
                if (pkg != null && pkg.FileEntries != null)
                {
                    for (int i = 0; i < pkg.FileEntries.Count; i++)
                    {
                        string internalPath = pkg.FileEntries[i].InternalPath;
                        if (internalPath.StartsWith("Saves/scene/") && internalPath.EndsWith(".json"))
                        {
                            count++;
                        }
                    }
                }
            }
            catch
            {
            }
            return count;
        }
    }
}
