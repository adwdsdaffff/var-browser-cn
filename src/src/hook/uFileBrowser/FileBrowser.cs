using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
//using MVR.FileManagement;
//using MVR.FileManagementSecure;
using UnityEngine;
using UnityEngine.UI;

namespace var_browser
{
	public partial class FileBrowser : MonoBehaviour
	{
		protected bool _onlyAutoInstall;
		public Toggle showAutoInstallToggle;
		public void InitUI(uFileBrowser.FileBrowser ui)
        {
			this.sortByPopup = ui.sortByPopup;
			this.overlay = ui.overlay;
			this.window = ui.window;
			var rt= this.GetComponent<RectTransform>();
			rt.anchoredPosition = new Vector2(100,0);

			this.fileButtonPrefab = ui.fileButtonPrefab;
			this.titleText = ui.titleText;
			this.fileContent = ui.fileContent;
			this.filesScrollRect = ui.filesScrollRect;
			this.showHiddenToggle = ui.showHiddenToggle;


            var newgo = GameObject.Instantiate(ui.showHiddenToggle.gameObject, ui.showHiddenToggle.transform.parent);
            Vector3 oldPos = ui.showHiddenToggle.transform.localPosition;
            newgo.transform.localPosition = new Vector3(oldPos.x - 280, oldPos.y, oldPos.z);
            this.showAutoInstallToggle = newgo.GetComponent<Toggle>();


            this.onlyFavoritesToggle = ui.onlyFavoritesToggle;
			this.limitSlider = ui.limitSlider;
			this.limitValueText = ui.limitValueText;

			this.showingCountText = ui.showingCountText;
			this.searchField = ui.searchField;
			if (this.searchField.placeholder != null)
			{
				Text placeholderText = this.searchField.placeholder as Text;
				if (placeholderText != null) placeholderText.text = "搜索名称 / 路径 / 作者 / 标签（-排除）";
			}
			this.searchField.onValueChanged.RemoveAllListeners();
			this.searchField.onValueChanged.AddListener(v =>
			{
				this.SearchChanged();
			});


			this.searchCancelButton = ui.searchCancelButton;
			this.searchCancelButton.onClick.RemoveAllListeners();
			this.searchCancelButton.onClick.AddListener(() =>
			{
				this.SearchCancelClick();
			});

			this.cancelButton = ui.cancelButton;
			this.cancelButton.onClick.RemoveAllListeners();
			this.cancelButton.onClick.AddListener(() =>
			{
				//this.CancelButtonClicked();
				Hide();
				//把top界面关掉
				SuperController.singleton.DeactivateWorldUI();
			});
			//this.renameContainer = ui.renameContainer;

			var firstPageButton = this.transform.Find("MainPanel/ShowingGroup/FirstPageButton").GetComponent<Button>();
			firstPageButton.onClick.RemoveAllListeners();
			firstPageButton.onClick.AddListener(() =>
			{
				FirstPage();
			});
			var leftButton = this.transform.Find("MainPanel/ShowingGroup/LeftButton").GetComponent<Button>();
			leftButton.onClick.RemoveAllListeners();
			leftButton.onClick.AddListener(() =>
			{
				PrevPage();
			});

			var rightButton = this.transform.Find("MainPanel/ShowingGroup/RightButton").GetComponent<Button>();
			rightButton.onClick.RemoveAllListeners();
			rightButton.onClick.AddListener(() =>
			{
				NextPage();
			});

			this.fileHighlightField = ui.fileHighlightField;
			this.folderIcon = ui.folderIcon;
			this.defaultIcon = ui.defaultIcon;

			// 0.20.1 P2/P3 剩余布局：排序下拉 / 底栏「限制」收进「…」/ ShowingGroup 简化
			ApplyLayoutChrome();
        }

		public class FileAndDirInfo
		{
			protected bool _isWriteable;
			protected bool _isDirectory;
			public FileButton button;
			public bool isWriteable
			{
				get
				{
					return _isWriteable;
				}
			}

			public bool isTemplate
			{
				get
				{
					if (FileEntry != null)
					{
						return FileEntry.HasFlagFile("template");
					}
					return false;
				}
			}
			public bool isTemplateModifiable
			{
				get
				{
					if (FileEntry != null)
					{
						VarFileEntry varFileEntry = FileEntry as VarFileEntry;
						if (varFileEntry != null)
						{
							return varFileEntry.IsFlagFileModifiable("template");
						}
						return true;
					}
					return true;
				}
			}
			public bool isFavorite
			{
				get
				{
					if (FileEntry != null)
					{
						return FileEntry.IsFavorite();
					}
					return false;
				}
			}
			public bool isInstalled
			{
				get
				{
					if (FileEntry != null)
					{
						return FileEntry.IsInstalled();
					}
					return false;
				}
			}
			public bool isAutoInstall
            {
                get
                {
					if (FileEntry != null)
					{
						return FileEntry.IsAutoInstall();
					}
					return false;
				}
            }
			public bool isHidden
			{
				get
				{
					if (FileEntry != null)
					{
						return FileEntry.IsHidden();
					}
					if (DirectoryEntry != null)
					{
						return DirectoryEntry.IsHidden();
					}
					return false;
				}
			}
			public bool isHiddenModifiable
			{
				get
				{
					if (FileEntry != null)
					{
						VarFileEntry varFileEntry = FileEntry as VarFileEntry;
						if (varFileEntry != null)
						{
							return varFileEntry.IsHiddenModifiable();
						}
						return true;
					}
					return true;
				}
			}
			public bool isDirectory
			{
				get
				{
					return _isDirectory;
				}
			}
			public FileEntry FileEntry { get; protected set; }
			public DirectoryEntry DirectoryEntry { get; protected set; }
			public string Name { get; protected set; }
			public string FullName { get; protected set; }
			// 0.19: 侧栏（Path / 标签 / 搜索）用的按条目缓存
			public string pathKey;
			public string packageGroupKey;
			public string searchBlob;
			public DateTime LastWriteTime { get; protected set; }
			public DateTime LastWriteTimePackage { get; protected set; }

			public FileAndDirInfo(FileEntry fEntry)
			{
				FileEntry = fEntry;
				_isDirectory = false;
				_isWriteable = !(fEntry is VarFileEntry);// && FileManager.IsSecureWritePath(fEntry.FullPath);
				Name = fEntry.Name;
				FullName = fEntry.Uid;
				LastWriteTime = fEntry.LastWriteTime;
				VarFileEntry varFileEntry = fEntry as VarFileEntry;
				if (varFileEntry != null)
				{
					LastWriteTimePackage = varFileEntry.Package.LastWriteTime;
					LastWriteTime = varFileEntry.Package.CreationTime;
				}
				else
				{
					LastWriteTimePackage = LastWriteTime;
				}
			}

			//public void SetTemplate(bool b)
			//{
			//	if (_isWriteable && FileEntry != null)
			//	{
			//		FileEntry.SetFlagFile("template", b);
			//	}
			//}

			public void SetFavorite(bool b)
			{
				if (_isWriteable && FileEntry != null)
				{
					FileEntry.SetFavorite(b);
				}
			}

			public void SetHidden(bool b)
			{
				if (_isWriteable && FileEntry != null)
				{
					FileEntry.SetHidden(b);
				}
			}
		}


		public string defaultPath = string.Empty;

		public bool selectDirectory;

		public bool canCancel = true;

		public bool selectOnClick = true;

		public bool browseVarFilesAsDirectories = true;

		public bool showInstallFolderInDirectoryList;

		//只显示模板
		public bool forceOnlyShowTemplates;

		public bool allowUseFileAsTemplateSelect;

		//场景的肯定都是json文件
		public string fileFormat = string.Empty;

		public bool hideExtension;

		public string fileRemovePrefix;

		[SerializeField]
		[HideInInspector]
		private string currentPath;

		[SerializeField]
		[HideInInspector]
		private string search;

		[HideInInspector]
		private string searchLower;

		[SerializeField]
		[HideInInspector]
		private string slash;

		[SerializeField]
		//[HideInInspector]
		private List<string> drives;

		private List<DirectoryButton> dirButtons;

		private List<ShortCutButton> shortCutButtons;

		private List<GameObject> dirSpacers;

		private FileButton selected;

		private FileBrowserCallback callback;

		private FileBrowserFullCallback fullCallback;

		//public List<ShortCut> shortCuts;

		public bool manageContentTransform = true;

		public Vector2 cellSize=new Vector2(370,420);

		public Vector2 cellSpacing=new Vector2(5,5);

		public int columnCount=6;

		public UIPopup directoryOptionPopup;

		protected UserPreferences.DirectoryOption _directoryOption;

		public UIPopup sortByPopup;

		protected UserPreferences.SortBy _sortBy = UserPreferences.SortBy.NewToOld;

		public GameObject overlay;

		public GameObject window;

		public GameObject fileButtonPrefab;

		public GameObject directoryButtonPrefab;

		public GameObject directorySpacerPrefab;

		public Text titleText;

		public RectTransform fileContent;

		public ScrollRect filesScrollRect;

		public RectTransform dirContent;

		public RectTransform dirOption;

		public GameObject shortCutButtonPrefab;

		public RectTransform shortCutContent;

		public Button openPackageButton;

		public Button openOnHubButton;

		public Button promotionalButton;

		public Text promotionalButtonText;

		public Toggle keepOpenToggle;

		[SerializeField]
		protected bool _keepOpen;

		public Toggle onlyShowLatestToggle;

		protected bool _onlyShowLatest = true;

		public Toggle showHiddenToggle;

		protected bool _showHidden;

		public Toggle onlyFavoritesToggle;

		protected bool _onlyFavorites;

		public Toggle onlyInstalledToggle;

		protected bool _onlyInstalled;

		public Toggle onlyTemplatesToggle;

		protected bool _onlyTemplates;

		protected int _totalPages;

		protected int _page = 1;

		public Slider limitSlider;

		public Text limitValueText;

		[SerializeField]
		protected int _limit = 25;

		public int limitMultiple = 18;

		protected int _limitXMultiple = 500;

		public Text showingCountText;

		public InputField currentPathField;

		public InputField searchField;

		public Button searchCancelButton;

		public Button cancelButton;

		public Button selectButton;

		public Text selectButtonText;

		public Transform renameContainer;

		public InputField renameField;

		public InputFieldAction renameFieldAction;

		protected FileButton renameFileButton;

		public Transform deleteContainer;

		public InputField deleteField;

		protected FileButton deleteFileButton;

		public Text statusField;

		public Text fileHighlightField;

		public InputField fileEntryField;

		public Sprite folderIcon;

		public Sprite defaultIcon;

		public List<FileIcon> fileIcons = new List<FileIcon>();

		private HashSet<var_browser.CustomImageLoaderThreaded.QueuedImage> queuedThumbnails;

		public bool clearCurrentPathOnHide = true;

		protected Dictionary<string, float> directoryScrollPositions;
		protected Dictionary<string, int> browserPage;

		protected string currentPackageUid;

		protected string currentPackageFilter;

		protected bool useFlatten;

		protected bool includeRegularDirsInFlatten;

		protected bool ignoreSearchChange;

		protected List<FileAndDirInfo> sortedFilesAndDirs;

		protected HashSet<FileButton> displayedFileButtons;

		protected bool cacheDirty = true;

		protected string lastCacheDir;

		public bool lastCacheInGame = false;

		protected bool lastCacheUseFlatten;

		protected bool lastCacheIncludeRegularDirsInFlatten;

		//protected bool lastCacheShowDirs;

		protected bool lastCacheForceOnlyShowTemplates;

		protected DateTime lastCacheTime;

		protected string lastCacheFileFormat;

		protected string lastCacheFileRemovePrefix;

		protected string lastCachePackageFilter;

		protected List<FileAndDirInfo> cachedFiles;

		//protected List<FileAndDirInfo> cachedDirs;

		protected bool threadHadException;

		protected string threadException;

		public bool inGame;

		public string SelectedPath
		{
			get
			{
				if (selected != null)
				{
					return selected.fullPath;
				}
				return null;
			}
		}

		public UserPreferences.DirectoryOption directoryOption
		{
			get
			{
				return _directoryOption;
			}
			set
			{
				if (_directoryOption != value)
				{
					_directoryOption = value;
					if (directoryOptionPopup != null)
					{
						directoryOptionPopup.currentValueNoCallback = _directoryOption.ToString();
					}
					SyncSort();
				}
			}
		}

		protected UserPreferences.DirectoryOption directoryOptionNoSync
		{
			get
			{
				return _directoryOption;
			}
			set
			{
				if (_directoryOption != value)
				{
					_directoryOption = value;
					if (directoryOptionPopup != null)
					{
						directoryOptionPopup.currentValueNoCallback = _directoryOption.ToString();
					}
				}
			}
		}

		public UserPreferences.SortBy sortBy
		{
			get
			{
				return _sortBy;
			}
			set
			{
				if (_sortBy != value)
				{
					_sortBy = value;
					if (sortByPopup != null)
					{
						sortByPopup.currentValueNoCallback = _sortBy.ToString();
					}
					SyncSort();
				}
			}
		}

		protected UserPreferences.SortBy sortByNoSync
		{
			get
			{
				return _sortBy;
			}
			set
			{
				if (_sortBy != value)
				{
					_sortBy = value;
					if (sortByPopup != null)
					{
						sortByPopup.currentValueNoCallback = _sortBy.ToString();
					}
				}
			}
		}

		public bool keepOpen
		{
			get
			{
				return _keepOpen;
			}
			set
			{
				if (_keepOpen != value)
				{
					_keepOpen = value;
					if (keepOpenToggle != null)
					{
						keepOpenToggle.isOn = _keepOpen;
					}
				}
			}
		}

		public bool onlyShowLatest
		{
			get
			{
				return _onlyShowLatest;
			}
			set
			{
				if (_onlyShowLatest != value)
				{
					_onlyShowLatest = value;
					if (onlyShowLatestToggle != null)
					{
						onlyShowLatestToggle.isOn = _onlyShowLatest;
					}
					UpdateDirectoryList();
				}
			}
		}

		public bool showHidden
		{
			get
			{
				return _showHidden;
			}
			set
			{
				if (_showHidden != value)
				{
					_showHidden = value;
					if (showHiddenToggle != null)
					{
						showHiddenToggle.isOn = _showHidden;
					}
					//UpdateDirectoryList();
					ResetDisplayedPage();
				}
			}
		}

		public bool onlyFavorites
		{
			get
			{
				return _onlyFavorites;
			}
			set
			{
				if (_onlyFavorites != value)
				{
					_onlyFavorites = value;
					if (onlyFavoritesToggle != null)
					{
						onlyFavoritesToggle.isOn = _onlyFavorites;
					}
					ResetDisplayedPage();
				}
			}
		}

		public bool onlyInstalled
		{
			get
			{
				return _onlyInstalled;
			}
			set
			{
				if (_onlyInstalled != value)
				{
					_onlyInstalled = value;
					if (onlyInstalledToggle != null)
					{
						onlyInstalledToggle.isOn = _onlyInstalled;
					}
					ResetDisplayedPage();
				}
			}
		}
		public bool onlyAutoInstall
		{
			get
			{
				return _onlyAutoInstall;
			}
			set
			{
				if (_onlyAutoInstall != value)
				{
					_onlyAutoInstall = value;
					if (showAutoInstallToggle != null)
					{
						showAutoInstallToggle.isOn = _onlyAutoInstall;
					}
					ResetDisplayedPage();
				}
			}
		}

		public bool onlyTemplates
		{
			get
			{
				return _onlyTemplates;
			}
			set
			{
				if (_onlyTemplates != value)
				{
					_onlyTemplates = value;
					if (onlyTemplatesToggle != null)
					{
						onlyTemplatesToggle.isOn = _onlyTemplates;
					}
					ResetDisplayedPage();
				}
			}
		}

		public int page
		{
			get
			{
				return _page;
			}
			set
			{
				if (_page != value && value <= _totalPages && value > 0)
				{
					_page = value;
					StartCoroutine(DelaySetScroll(1f));
					SyncDisplayed();
				}
			}
		}

		public int limit
		{
			get
			{
				return _limit;
			}
			set
			{
				if (_limit != value)
				{
					_limit = value;
					_limitXMultiple = _limit * limitMultiple;
					if (limitValueText != null)
					{
						limitValueText.text = _limitXMultiple.ToString("F0");
					}
					if (limitSlider != null)
					{
						limitSlider.value = _limit;
					}
					ResetDisplayedPage();
				}
			}
		}

		public void ClearCacheImage(string imgPath)
		{
			if (var_browser.CustomImageLoaderThreaded.singleton != null)
			{
				var_browser.CustomImageLoaderThreaded.singleton.ClearCacheThumbnail(imgPath);
			}
		}

		public void ClearImageQueue()
		{
			foreach (var_browser.CustomImageLoaderThreaded.QueuedImage queuedThumbnail in queuedThumbnails)
			{
				queuedThumbnail.cancel = true;
			}
			queuedThumbnails.Clear();
		}


		public void SetDirectoryOption(string dirOptionString)
		{
		}

		public void SetSortBy(string sortByString)
		{
			try
			{
				UserPreferences.SortBy fileBrowserSortBy = this.sortBy = (UserPreferences.SortBy)Enum.Parse(typeof(UserPreferences.SortBy), sortByString);
				if (UserPreferences.singleton != null)
				{
					//UserPreferences.singleton.fileBrowserSortBy = fileBrowserSortBy;
				}
				// 0.20.1: 内容区右上角的「排序：…」跟着更新
				UpdateHeaderInfoText();
			}
			catch (ArgumentException)
			{
				LogUtil.LogError("Attempted to set sort by to " + sortByString + " which is not a valid type");
			}
		}

		// P0: 把目录与文件分组后分别排序再拼接，避免改动 cachedFiles 本身的顺序
		private List<FileAndDirInfo> BuildSortedDirsAndFiles(List<FileAndDirInfo> source, bool directoriesFirst)
		{
			List<FileAndDirInfo> dirs = new List<FileAndDirInfo>();
			List<FileAndDirInfo> files = new List<FileAndDirInfo>();
			foreach (FileAndDirInfo item in source)
			{
				if (item.isDirectory)
					dirs.Add(item);
				else
					files.Add(item);
			}
			SortFilesAndDirs(dirs);
			SortFilesAndDirs(files);
			List<FileAndDirInfo> result = new List<FileAndDirInfo>(source.Count);
			if (directoriesFirst)
			{
				result.AddRange(dirs);
				result.AddRange(files);
			}
			else
			{
				result.AddRange(files);
				result.AddRange(dirs);
			}
			return result;
		}

		private void SortFilesAndDirs(List<FileAndDirInfo> fdlist)
		{
			switch (sortBy)
			{
				case UserPreferences.SortBy.AtoZ:
					fdlist.Sort((FileAndDirInfo a, FileAndDirInfo b) => a.Name.CompareTo(b.Name));
					break;
				case UserPreferences.SortBy.ZtoA:
					fdlist.Sort((FileAndDirInfo a, FileAndDirInfo b) => b.Name.CompareTo(a.Name));
					break;
				case UserPreferences.SortBy.NewToOld:
					fdlist.Sort((FileAndDirInfo a, FileAndDirInfo b) => b.LastWriteTime.CompareTo(a.LastWriteTime));
					break;
				case UserPreferences.SortBy.OldToNew:
					fdlist.Sort((FileAndDirInfo a, FileAndDirInfo b) => a.LastWriteTime.CompareTo(b.LastWriteTime));
					break;
				case UserPreferences.SortBy.NewToOldPackage:
					fdlist.Sort((FileAndDirInfo a, FileAndDirInfo b) => b.LastWriteTimePackage.CompareTo(a.LastWriteTimePackage));
					break;
				case UserPreferences.SortBy.OldToNewPackage:
					fdlist.Sort((FileAndDirInfo a, FileAndDirInfo b) => a.LastWriteTimePackage.CompareTo(b.LastWriteTimePackage));
					break;
			}
		}

		protected void SetShowHidden(bool b)
		{
			showHidden = b;
		}

        protected void SetOnlyFavorites(bool b)
        {
            onlyFavorites = b;
            ApplyToggleChrome();
        }
        protected void SetOnlyInstalled(bool b)
        {
            onlyInstalled = b;
            ApplyToggleChrome();
        }
        protected void SetOnlyAutoInstall(bool b)
        {
            onlyAutoInstall = b;
            ApplyToggleChrome();
        }

		protected void SetOnlyTemplates(bool b)
		{
			onlyTemplates = b;
		}

		protected void ResetDisplayedPage()
		{
			_page = 1;
			_totalPages = 1;
			StartCoroutine(DelaySetScroll(1f));
			SyncDisplayed();
		}

		public void FirstPage()
		{
			page = 1;
		}

		public void NextPage()
		{
			page++;
		}

		public void PrevPage()
		{
			page--;
		}

		protected void SetLimit(float f)
		{
			limit = Mathf.FloorToInt(f);
		}

		protected FileButton CreateFileButton(string text, string path, bool dir, bool writeable, bool hidden, bool hiddenModifiable, bool favorite,bool isAutoInstall, bool isTemplate, bool isTemplateModifiable)
		{
			FileButton component = null;
			GameObject gameObject = null;

			// P1: 优先复用池里的按钮（它上面已经挂好我们的 FileButton，省掉 AddComponent/DestroyImmediate）
			while (m_SpareFileButtons.Count > 0)
			{
				FileButton reused = m_SpareFileButtons.Pop();
				m_SpareSet.Remove(reused);
				if (reused != null)
				{
					component = reused;
					gameObject = reused.gameObject;
					// 复用前把 transform 状态清干净：池化对象会带着上一次布局的坐标回来，
					// 而 manageContentTransform 为 false 的调用方不会再排一次位置。
					RectTransform reusedRect = gameObject.GetComponent<RectTransform>();
					if (reusedRect != null)
					{
						reusedRect.anchoredPosition = Vector2.zero;
						reusedRect.localRotation = Quaternion.identity;
						reusedRect.localScale = Vector3.one;
					}
					gameObject.SetActive(false);
					break;
				}
			}

			if (gameObject == null)
			{
				gameObject = PoolManager.SpawnObject(fileButtonPrefab);
				//GameObject gameObject = UnityEngine.Object.Instantiate(fileButtonPrefab, Vector3.zero, Quaternion.identity);
				var component2 = gameObject.GetComponent<uFileBrowser.FileButton>();
				if (component2 != null)
				{
					component = gameObject.AddComponent<FileButton>();
					component.InitUI(component2);
					Component.DestroyImmediate(component2);
				}
				component = gameObject.GetComponent<FileButton>();
			}

			string text2 = text;
			if (hideExtension)
			{
				text2 = Regex.Replace(text2, "\\.[^\\.]*$", string.Empty);
			}
			component.Set(this, text2, path, dir, hidden, hiddenModifiable, favorite, isAutoInstall, allowUseFileAsTemplateSelect, allowUseFileAsTemplateSelect && isTemplate, isTemplateModifiable);
			if (CustomImageLoaderThreaded.singleton != null)
			{
				Transform transform = null;
				if (component.fileIcon != null)
				{
					transform = component.fileIcon.transform;
				}
				Transform transform2 = null;
				if (component.altIcon != null)
				{
					transform2 = component.altIcon.transform;
				}
				if (transform != null)
				{
					transform.gameObject.SetActive(true);
					if (transform2 != null)
					{
						transform2.gameObject.SetActive(false);
						RawImage altIcon = component.altIcon;
						if (altIcon != null)
						{
							FileEntry fileEntry = FileManager.GetFileEntry(path);
							if (fileEntry != null)
							{
								string text4 = Path.GetExtension(fileEntry.Path);
                                string imgPath;
                                switch (text4)
                                {
                                    case ".duf":
                                        imgPath = fileEntry.Path + ".png";
                                        text4 = ".png";
                                        break;
									//case ".vmi"://角色变形
									case ".json":
                                    case ".vac":
                                    case ".vap":
                                    case ".vam":
                                    case ".scene":
                                    case ".assetbundle":
                                        imgPath = Regex.Replace(fileEntry.Path, "\\.(json|vac|vap|vam|scene|assetbundle)$", ".jpg");
                                        text4 = ".jpg";
                                        break;
                                    default:
                                        imgPath = fileEntry.Path;
                                        break;
                                }
                                string text6 = text4.ToLower();
								if (FileManager.FileExists(imgPath))
								{
                                    switch (text6)
                                    {
                                        case ".jpg":
                                        case ".jpeg":
                                        case ".png":
                                        case ".tif":
                                            {
                                                if (string.IsNullOrEmpty(imgPath))
                                                {
													LogUtil.Log(fileEntry.Path);
                                                }
                                                component.imgPath = imgPath;
                                                transform.gameObject.SetActive(false);
                                                transform2.gameObject.SetActive(true);
                                                Texture2D cachedThumbnail = CustomImageLoaderThreaded.singleton.GetCachedThumbnail(imgPath);
                                                if (cachedThumbnail != null)
                                                {
                                                    altIcon.texture = cachedThumbnail;
                                                }
                                                break;
                                            }
                                    }
                                }
							}
						}
					}
				}
			}
			return component;
		}

        //private void SyncFileButtonImages()
        //{
        //    foreach (FileButton displayedFileButton in displayedFileButtons)
        //    {
        //        SyncFileButtonImage(displayedFileButton);
        //    }
        //}

        public void SyncFileButtonImage(FileButton fb)
		{
			if (fb.imgPath != null && fb.altIcon != null)
			{
				Texture2D cachedThumbnail = CustomImageLoaderThreaded.singleton.GetCachedThumbnail(fb.imgPath);
				if (cachedThumbnail != null)
				{
					fb.altIcon.texture = cachedThumbnail;
					return;
				}

				fb.altIcon.texture = null;

				CustomImageLoaderThreaded.QueuedImage queuedImage = new CustomImageLoaderThreaded.QueuedImage();
				queuedImage.imgPath = fb.imgPath;
				// P0: 缩略图尺寸改为读取 Settings.ThumbnailSize（该配置项之前完全没有被使用）
				int thumbnailSize = Settings.Instance.ThumbnailSize.Value;
				if (thumbnailSize <= 0)
				{
					thumbnailSize = 256;
				}
				queuedImage.width = thumbnailSize;
				queuedImage.height = thumbnailSize;
				queuedImage.setSize = true;
				queuedImage.fillBackground = true;
				queuedImage.rawImageToLoad = fb.altIcon;
				CustomImageLoaderThreaded.singleton.QueueThumbnail(queuedImage);
				queuedThumbnails.Add(queuedImage);
			}
		}


		public void SetTitle(string title)
		{
			if (titleText != null)
			{
				titleText.text = title;
			}
			ApplyTitleChrome();
		}

		protected void ShowInternal(bool changeDirectory = true)
		{
			if (statusField != null)
			{
				statusField.text = string.Empty;
			}
			if (fileEntryField != null)
			{
				fileEntryField.text = string.Empty;
			}
			if ((bool)overlay)
			{
				overlay.SetActive(true);
			}
			window.SetActive(true);

			if (changeDirectory)
			{
				GotoDirectory(defaultPath);
			}
			UpdateUI();

		}

		public void Show(string _fileFormat,string _defaultPath,FileBrowserCallback callback, bool changeDirectory = true,bool inGame=false)
		{
			//是否显示cloth tag过滤
			if(_fileFormat== "vam" && _defaultPath == "Custom/Clothing")
            {
				SetClothTagsActive(true);
            }
            else
            {
				SetClothTagsActive(false);
            }
			if (_fileFormat == "vam" && _defaultPath == "Custom/Hair")
			{
				SetHairTagsActive(true);
			}
			else
			{
				SetHairTagsActive(false);
			}

			RefreshUnknownTagChoices();
			SaveDirectoryScrollPos();

			fileFormat = _fileFormat;
			defaultPath = _defaultPath;
			window.SetActive(true);
			this.callback = callback;
			fullCallback = null;
			this.inGame = inGame;

			PrepareSidebarForShow();
			//0.18.19 diag: state at the moment the window opens
			LogUtil.LogVerbose("[var browser] Show: cacheDirty=" + cacheDirty + ", changeDirectory=" + changeDirectory
				+ ", dir=" + currentPath + ", defaultPath=" + defaultPath + ", format=" + fileFormat + ", inGame=" + this.inGame
				+ ", stamp=" + FileManager.lastPackageRefreshTime.ToString("HH:mm:ss.fff")
				+ ", cacheTime=" + lastCacheTime.ToString("HH:mm:ss.fff"));
			ShowInternal(changeDirectory);
        }
		public void ClearCurrentPath()
		{
			ClearDirectoryScrollPos();
			currentPath = string.Empty;
		}
		public void Hide()
		{
			//LogUtil.LogWarning("FileBrowser Hide");
			if (window.activeSelf)
			{
				if (selected != null)
				{
					selected.Unselect();
				}
				ClearImageQueue();
				SaveDirectoryScrollPos();
				if (clearCurrentPathOnHide)
				{
					currentPath = string.Empty;
				}
				selected = null;
				// 0.19: 关闭浏览器时收起底部内嵌标签编辑条
				CloseTagEditor();
				// 0.19: 关闭浏览器时取消场景「确认加载?」状态（恢复按钮文字和标题）
				CancelInvoke("ResetSceneLoadConfirm");
				EndSceneLoadConfirm();
				// 0.20: 收起右下角依赖预览并清缓存（下次打开重新计算）
				ClearDependencyPreviewCache();
				// 0.20.1: 关闭浏览器时把「…」里展开的「限制」收起，下次打开从默认状态开始
				m_LimitControlsOpen = false;
				if (m_LimitRoot != null) m_LimitRoot.gameObject.SetActive(false);
				if ((bool)overlay)
				{
					overlay.SetActive(false);
				}
				window.SetActive(false);
				//v0.17(#10-2): 面板关了就把背后那层开始界面放回去
				VamHookPlugin.RestoreStartScreenUI();
			}
		}

		public bool IsHidden()
		{
			return !window.activeSelf;
		}

		public void UpdateUI()
		{
			if ((bool)cancelButton)
			{
				cancelButton.gameObject.SetActive(canCancel);
			}
			if (currentPathField != null)
			{
				currentPathField.text = currentPath;
			}
			if (searchField != null)
			{
				searchField.text = search;
			}
		}

		public Sprite GetFileIcon(string path)
		{
			string empty = string.Empty;
			if (path.Contains("."))
			{
				empty = path.Substring(path.LastIndexOf('.') + 1);
				for (int i = 0; i < fileIcons.Count; i++)
				{
					if (fileIcons[i].extension == empty)
					{
						return fileIcons[i].icon;
					}
				}
				return defaultIcon;
			}
			return defaultIcon;
		}

		public void OnHiddenChange(FileButton fb, bool b)
		{
			string fullPath = fb.fullPath;
			FileEntry fileEntry = FileManager.GetFileEntry(fullPath, true);
			if (fileEntry != null)
			{
				fileEntry.SetHidden(b);
			}
		}

		public void OnFavoriteChange(FileButton fb, bool b)
		{
			string fullPath = fb.fullPath;
			FileEntry fileEntry = FileManager.GetFileEntry(fullPath, true);
			if (fileEntry != null)
			{
				fileEntry.SetFavorite(b);
			}
		}

		private IEnumerator RenameProcess()
		{
			yield return null;
			//LookInputModule.SelectGameObject(renameField.gameObject);
			renameField.ActivateInputField();
		}

		public void OnRenameClick(FileButton fb)
		{
			if (statusField != null)
			{
				statusField.text = string.Empty;
			}
			renameFileButton = fb;
			OpenRenameDialog();
			if (renameField != null)
			{
				string text = fb.text;
				if (text.EndsWith(".json"))
				{
					text = text.Replace(".json", string.Empty);
				}
				else if (text.EndsWith(".vac"))
				{
					text = text.Replace(".vac", string.Empty);
				}
				else if (text.EndsWith(".vap"))
				{
					text = text.Replace(".vap", string.Empty);
				}
				renameField.text = text;
				StartCoroutine(RenameProcess());
			}
		}

		protected void OpenRenameDialog()
		{
			if (renameContainer != null)
			{
				renameContainer.gameObject.SetActive(true);
			}
		}

		public void OnRenameConfirm()
		{
			if (renameField != null && renameField.text != string.Empty && renameFileButton != null)
			{
				string text = ((renameFileButton.removedPrefix == null) ? (currentPath + slash + renameField.text) : (currentPath + slash + renameFileButton.removedPrefix + renameField.text));
				if (renameFileButton.isDir)
				{
					string fullPath = renameFileButton.fullPath;
					try
					{
						FileManager.AssertNotCalledFromPlugin();
						FileManager.MoveDirectory(fullPath, text);
					}
					catch (Exception ex)
					{
						LogUtil.LogError("Could not move directory " + fullPath + " to " + text + " Exception: " + ex.Message);
						if (statusField != null)
						{
							statusField.text = ex.Message;
						}
						OnRenameCancel();
						return;
					}
				}
				else
				{
					string fullPath2 = renameFileButton.fullPath;
					bool flag = false;
					string oldValue = string.Empty;
					if (fullPath2.EndsWith(".json"))
					{
						flag = true;
						oldValue = ".json";
						if (!text.EndsWith(".json"))
						{
							text += ".json";
						}
					}
					else if (fullPath2.EndsWith(".vac"))
					{
						flag = true;
						oldValue = ".vac";
						if (!text.EndsWith(".vac"))
						{
							text += ".vac";
						}
					}
					else if (fullPath2.EndsWith(".vap"))
					{
						flag = true;
						oldValue = ".vap";
						if (!text.EndsWith(".vap"))
						{
							text += ".vap";
						}
					}
					LogUtil.Log("Rename file " + fullPath2 + " to " + text);
					try
					{
						FileManager.AssertNotCalledFromPlugin();
						FileManager.MoveFile(fullPath2, text, false);
					}
					catch (Exception ex2)
					{
						LogUtil.LogError("Could not move file " + fullPath2 + " to " + text + " Exception: " + ex2.Message);
						if (statusField != null)
						{
							statusField.text = ex2.Message;
						}
						OnRenameCancel();
						return;
					}
					if (flag)
					{
						string text2 = fullPath2.Replace(oldValue, ".jpg");
						string text3 = text.Replace(oldValue, ".jpg");
						if (FileManager.FileExists(text2))
						{
							try
							{
								FileManager.MoveFile(text2, text3);
							}
							catch (Exception ex3)
							{
								LogUtil.LogError("Could not move file " + text2 + " to " + text3 + " Exception: " + ex3.Message);
								if (statusField != null)
								{
									statusField.text = ex3.Message;
								}
							}
						}
						string text4 = fullPath2 + ".fav";
						string text5 = text + ".fav";
						if (FileManager.FileExists(text4))
						{
							try
							{
								FileManager.MoveFile(text4, text5);
							}
							catch (Exception ex4)
							{
								LogUtil.LogError("Could not move file " + text4 + " to " + text5 + " Exception: " + ex4.Message);
								if (statusField != null)
								{
									statusField.text = ex4.Message;
								}
							}
						}
					}
				}
				UpdateFileList();
			}
			OnRenameCancel();
		}

		public void OnRenameCancel()
		{
			if (renameContainer != null)
			{
				renameContainer.gameObject.SetActive(false);
			}
			renameFileButton = null;
		}

		public void OnDeleteClick(FileButton fb)
		{
			if (statusField != null)
			{
				statusField.text = string.Empty;
			}
			deleteFileButton = fb;
			OpenDeleteDialog();
			if (deleteField != null)
			{
				string text = fb.text;
				if (text.EndsWith(".json"))
				{
					text = text.Replace(".json", string.Empty);
				}
				else if (text.EndsWith(".vac"))
				{
					text = text.Replace(".vac", string.Empty);
				}
				else if (text.EndsWith(".vap"))
				{
					text = text.Replace(".vap", string.Empty);
				}
				deleteField.text = text;
			}
		}

		protected void OpenDeleteDialog()
		{
			if (deleteContainer != null)
			{
				deleteContainer.gameObject.SetActive(true);
			}
		}

		public void OnDeleteConfirm()
		{
			if (deleteFileButton != null)
			{
				string fullPath = deleteFileButton.fullPath;
				if (deleteFileButton.isDir)
				{
					if (FileManager.DirectoryExists(fullPath))
					{
						try
						{
							FileManager.AssertNotCalledFromPlugin();
							FileManager.DeleteDirectory(fullPath, true);
						}
						catch (Exception ex)
						{
							LogUtil.LogError("Could not delete directory " + fullPath + " Exception: " + ex.Message);
							if (statusField != null)
							{
								statusField.text = ex.Message;
							}
							OnDeleteCancel();
							return;
						}
					}
				}
				else
				{
					if (FileManager.FileExists(fullPath))
					{
						try
						{
							FileManager.AssertNotCalledFromPlugin();
							FileManager.DeleteFile(fullPath);
						}
						catch (Exception ex2)
						{
							LogUtil.LogError("Could not delete file " + fullPath + " Exception: " + ex2.Message);
							if (statusField != null)
							{
								statusField.text = ex2.Message;
							}
							OnDeleteCancel();
							return;
						}
					}
					string text = string.Empty;
					if (fullPath.EndsWith(".json"))
					{
						text = ".json";
					}
					else if (fullPath.EndsWith(".vac"))
					{
						text = ".vac";
					}
					else if (fullPath.EndsWith(".vap"))
					{
						text = ".vap";
					}
					if (text != string.Empty)
					{
						string text2 = fullPath.Replace(text, ".jpg");
						if (FileManager.FileExists(text2))
						{
							try
							{
								FileManager.DeleteFile(text2);
							}
							catch (Exception ex3)
							{
								LogUtil.LogError("Could not delete file " + text2 + " Exception: " + ex3.Message);
								if (statusField != null)
								{
									statusField.text = ex3.Message;
								}
							}
						}
					}
					string text3 = fullPath + ".fav";
					if (FileManager.FileExists(text3))
					{
						try
						{
							FileManager.DeleteFile(text3);
						}
						catch (Exception ex4)
						{
							LogUtil.LogError("Could not delete file " + text3 + " Exception: " + ex4.Message);
							if (statusField != null)
							{
								statusField.text = ex4.Message;
							}
						}
					}
				}
				UpdateFileList();
				UpdateDirectoryList();
			}
			OnDeleteCancel();
		}

		public void OnDeleteCancel()
		{
			if (deleteContainer != null)
			{
				deleteContainer.gameObject.SetActive(false);
			}
			deleteFileButton = null;
		}

		//protected string DeterminePathToGoTo(string pathToGoTo)
		//{
		//	DirectoryEntry directoryEntry = FileManager.GetDirectoryEntry(pathToGoTo);
		//	if (!selectDirectory && directoryEntry != null && directoryEntry is VarDirectoryEntry)
		//	{
		//		DirectoryEntry directoryEntry2 = directoryEntry.FindFirstDirectoryWithFiles();
		//		string uid = directoryEntry.Uid;
		//		string uid2 = directoryEntry2.Uid;
		//		if (uid2 != uid)
		//		{
		//			string text = uid2.Replace(uid, string.Empty);
		//			//text = text.Replace('/', '\\');
		//			text = text.Replace('\\', '/');
		//			pathToGoTo += text;
		//		}
		//	}
		//	return pathToGoTo;
		//}

		public void OnFileClick(FileButton fb)
		{
			SelectFile(fb);
		}

		public void OnFilePointerEnter(FileButton fb)
		{
			if (fileHighlightField != null)
			{
				fileHighlightField.text = fb.fullPath;
			}
		}

		public void OnFilePointerExit(FileButton fb)
		{
			if (fileHighlightField != null)
			{
				fileHighlightField.text = string.Empty;
			}
		}

		//public void OnDirectoryClick(DirectoryButton db)
		//{
		//	GotoDirectory(db.fullPath, db.packageFilter);
		//}

		//public void OnShortCutClick(int i)
		//{
		//	if (i >= shortCutButtons.Count)
		//	{
		//		Debug.LogError("uFileBrowser: Button index is bigger than array, something went wrong.");
		//	}
		//	else
		//	{
		//		GotoDirectory(DeterminePathToGoTo(shortCutButtons[i].fullPath), shortCutButtons[i].packageFilter, shortCutButtons[i].flatten, shortCutButtons[i].includeRegularDirsInFlatten);
		//	}
		//}

		private IEnumerator DelaySetScroll(float scrollPos)
		{
			yield return null;
			filesScrollRect.verticalNormalizedPosition = scrollPos;
		}

		private void SaveDirectoryScrollPos()
		{
			if (filesScrollRect != null)
			{
				if (directoryScrollPositions == null)
				{
					directoryScrollPositions = new Dictionary<string, float>();
				}
				if (browserPage == null)
					browserPage = new Dictionary<string, int>();


				string key = SavedKey;
                float value;
                if (directoryScrollPositions.TryGetValue(key, out value))
                {
                    directoryScrollPositions.Remove(key);
                }
                float verticalNormalizedPosition = filesScrollRect.verticalNormalizedPosition;
                directoryScrollPositions.Add(key, verticalNormalizedPosition);

				if (browserPage.ContainsKey(key))
					browserPage.Remove(key);
				browserPage.Add(key, page);
            }
		}

		private void ClearDirectoryScrollPos()
		{
			if (currentPath != null && fileFormat != null && directoryScrollPositions != null)
			{
				string text = currentPath;
				if (!text.EndsWith("\\"))
				{
					text += "\\";
				}
				string key = fileFormat + ":" + text;
				float value;
				if (directoryScrollPositions.TryGetValue(key, out value))
				{
					directoryScrollPositions.Remove(key);
				}
			}
		}

		private void GoToPromotionalLink()
		{
			if (promotionalButtonText != null)
			{
				//SuperController.singleton.OpenLinkInBrowser(promotionalButtonText.text);
			}
		}

		private void OpenPackageInManager()
		{
			if (currentPackageUid != null && currentPackageUid != string.Empty)
			{
				//SuperController.singleton.OpenPackageInManager(currentPackageUid);
			}
		}

		private void OpenOnHub()
		{
			if (currentPackageUid != null && currentPackageUid != string.Empty)
			{
				VarPackage package = FileManager.GetPackage(currentPackageUid);
				if (package != null)
				{
					package.OpenOnHub();
				}
			}
		}

		public void GotoDirectory(string path, string pkgFilter = null, bool flatten = true, bool includeRegularDirs = false)
		{
    //        if (path == currentPath
				////&&lastCacheFileFormat==fileFormat
				////&&lastCacheInGame== inGame
				//&& path != string.Empty
    //            && pkgFilter == currentPackageFilter
    //            && useFlatten == flatten
    //            && includeRegularDirsInFlatten == includeRegularDirs)
    //        {
    //            SyncDisplayed();
    //            return;
    //        }
            currentPackageFilter = pkgFilter;
			useFlatten = flatten;
			includeRegularDirsInFlatten = includeRegularDirs;
			//SaveDirectoryScrollPos(currentPath);
			if (string.IsNullOrEmpty(path))
			{
				currentPath = string.Empty;
			}
			else if (!FileManager.DirectoryExists(path) && !flatten)
			{
				LogUtil.LogError("uFileBrowser: Directory doesn't exist:\n" + path);
				currentPath = string.Empty;
			}
			else
			{
				currentPath = path;
			}
			if ((bool)currentPathField)
			{
				currentPathField.text = currentPath;
			}
			if (selectDirectory && fileEntryField != null)
			{
				fileEntryField.text = string.Empty;
			}
			selected = null;
			UpdateFileList();
			if (!(filesScrollRect != null))
			{
				return;
			}
			float value = 1f;
			if (directoryScrollPositions != null)
			{
				if (!directoryScrollPositions.TryGetValue(SavedKey, out value))
				{
					value = 1f;
				}
				//LogUtil.Log("directoryScrollPositions " + SavedKey + " " + value);
			}
            if (browserPage != null)
            {
				int p = 0;
				if (!browserPage.TryGetValue(SavedKey, out p))
				{
					p = 1;
				}
				page = p;
			}

			StartCoroutine(DelaySetScroll(value));
		}
		string SavedKey
        {
            get
            {
				string key = fileFormat + ":" + defaultPath+ ":" + inGame.ToString();
                return key;
			}
        }

		// 0.19: 场景列表（分类场景 / 自定义场景）原来单击就直接安装依赖并加载，容易误触。
		// 改为像「确认卸载」一样的两次点击：第一次点击只显示「确认加载?」并把标题改成提示，
		// 不安装也不加载；3 秒内再点同一个条目才继续原来的安装 + 加载流程。
		public bool IsSceneClickToLoadContext()
		{
			return fileFormat == "json" && defaultPath == "Saves/scene";
		}

		FileButton _sceneLoadConfirmButton;
		string _sceneLoadConfirmTitle = null;
		bool _sceneLoadConfirmTitleSaved;
		bool _sceneLoadConfirmBestFitOld;
		int _sceneLoadConfirmMinOld;
		int _sceneLoadConfirmMaxOld;

		// 场景条目点击入口：返回 false = 本次只进入确认态（调用方不要安装/加载）；
		// 返回 true = 已确认的第二次点击，调用方继续原来的安装 + 加载流程。
		public bool BeginOrConfirmSceneLoad(FileButton fb)
		{
			if (fb == null) return false;
			if (_sceneLoadConfirmButton == fb)
			{
				CancelInvoke("ResetSceneLoadConfirm");
				EndSceneLoadConfirm();
				return true;
			}
			// 另一个条目正在等确认 → 先取消它（恢复它的按钮文字和标题栏）
			ResetSceneLoadConfirm();
			_sceneLoadConfirmButton = fb;
			fb.SetSceneLoadConfirmLabel(true);
			string name = string.IsNullOrEmpty(fb.text) ? fb.fullPath : fb.text;
			if (titleText != null)
			{
				_sceneLoadConfirmTitle = titleText.text;
				_sceneLoadConfirmTitleSaved = true;
				_sceneLoadConfirmBestFitOld = titleText.resizeTextForBestFit;
				_sceneLoadConfirmMinOld = titleText.resizeTextMinSize;
				_sceneLoadConfirmMaxOld = titleText.resizeTextMaxSize;
				titleText.resizeTextForBestFit = true;
				titleText.resizeTextMinSize = 8;
				titleText.resizeTextMaxSize = 20;
			}
		SetTitle("再次点击确认加载：" + name);
		LogUtil.LogVerbose("[var browser] scene load confirm: " + fb.fullPath);
		// 0.20: 第一次点击场景 → 右侧栏「全部」按钮下方显示依赖面板（点击后常驻 5 秒；鼠标在面板上则保持，移开后 5 秒消失）
		ShowDependencyPanelForScene(fb);
		Invoke("ResetSceneLoadConfirm", 3f);
		return false;
		}

		// 恢复确认前的按钮文字与标题栏
		void EndSceneLoadConfirm()
		{
			if (_sceneLoadConfirmButton != null)
			{
				_sceneLoadConfirmButton.SetSceneLoadConfirmLabel(false);
				_sceneLoadConfirmButton = null;
			}
			if (_sceneLoadConfirmTitleSaved)
			{
				_sceneLoadConfirmTitleSaved = false;
				SetTitle(_sceneLoadConfirmTitle);
				if (titleText != null)
				{
					titleText.resizeTextForBestFit = _sceneLoadConfirmBestFitOld;
					titleText.resizeTextMinSize = _sceneLoadConfirmMinOld;
					titleText.resizeTextMaxSize = _sceneLoadConfirmMaxOld;
			}
			_sceneLoadConfirmTitle = null;
		}
	}

	void ResetSceneLoadConfirm()
	{
		// 0.20: 依赖面板有自己的 5 秒常驻计时（DepPanelAutoHide），这里只负责退出「确认加载?」
		EndSceneLoadConfirm();
	}

		// 按钮被重新绑定/复用到别的条目时，如果正等着确认就取消
		public void CancelSceneLoadConfirmIf(FileButton fb)
		{
			if (fb != null && _sceneLoadConfirmButton == fb)
			{
				CancelInvoke("ResetSceneLoadConfirm");
				EndSceneLoadConfirm();
			}
		}

		// 新打开浏览器时清掉确认态（标题已由 ShowFileBrowser 设好，这里不回写旧标题）
		void ClearSceneLoadConfirmState()
		{
			if (_sceneLoadConfirmButton != null)
			{
				CancelInvoke("ResetSceneLoadConfirm");
				if (_sceneLoadConfirmButton != null) _sceneLoadConfirmButton.SetSceneLoadConfirmLabel(false);
				_sceneLoadConfirmButton = null;
		}
		_sceneLoadConfirmTitleSaved = false;
		_sceneLoadConfirmTitle = null;
	}

		private void SelectFile(FileButton fb)
		{
			//if (fb == selected && selectDirectory && fb.isDir)
			//{
			//	GotoDirectory(fb.fullPath, currentPackageFilter);
			//}
			//else
			{
				//if (!fb.isDir && selectDirectory)
				//{
				//	return;
				//}
				if (selected != null)
				{
					selected.Unselect();
				}
				selected = fb;
				fb.Select();
				if (fileEntryField != null)
				{
					fileEntryField.text = selected.text;
					if (fileEntryField.text.EndsWith(".json"))
					{
						fileEntryField.text = fileEntryField.text.Replace(".json", string.Empty);
					}
					else if (fileEntryField.text.EndsWith(".vac"))
					{
						fileEntryField.text = fileEntryField.text.Replace(".vac", string.Empty);
					}
				}
				if (selectOnClick)
				{
					SelectButtonClicked();
				}
			}
		}

		public void PathFieldEndEdit()
		{
			if (currentPathField != null)
			{
				if (FileManager.DirectoryExists(currentPathField.text))
				{
					GotoDirectory(currentPathField.text);
				}
				else
				{
					currentPathField.text = currentPath;
				}
			}
		}

		public void SearchChanged()
		{
			if ((bool)searchField && !ignoreSearchChange)
			{
				search = searchField.text.Trim();
				searchLower = search.ToLowerInvariant();
				ParseSearchQuery();
				// 0.19 优化：不再在每次按键时给全部条目预先建搜索串；MatchesSearch 按需惰性构建并缓存，
				// 只有通过了路径/用户标签/原生标签/收藏等前置过滤的条目才会去建搜索串。
				ResetDisplayedPage();
			}
		}

		public void SearchCancelClick()
		{
			searchField.text = string.Empty;
		}

		protected void ClearSearch()
		{
			search = string.Empty;
			searchLower = string.Empty;
			ignoreSearchChange = true;
			searchField.text = string.Empty;
			ignoreSearchChange = false;
			ParseSearchQuery();
		}

		public void SetTextEntry(bool b)
		{
			if (b)
			{
				selectOnClick = false;
				if (selectButton != null)
				{
					selectButton.gameObject.SetActive(true);
				}
				if (fileEntryField != null)
				{
					fileEntryField.gameObject.SetActive(true);
				}
				if (keepOpenToggle != null)
				{
					keepOpenToggle.gameObject.SetActive(false);
				}
			}
			else
			{
				selectOnClick = true;
				if (selectButton != null)
				{
					selectButton.gameObject.SetActive(false);
				}
				if (fileEntryField != null)
				{
					fileEntryField.gameObject.SetActive(false);
				}
				if (keepOpenToggle != null)
				{
					keepOpenToggle.gameObject.SetActive(true);
				}
			}
		}

		private IEnumerator ActivateFileNameFieldProcess()
		{
			yield return null;
			//LookInputModule.SelectGameObject(fileEntryField.gameObject);
			fileEntryField.ActivateInputField();
		}

		public void ActivateFileNameField()
		{
			if (fileEntryField != null)
			{
				StartCoroutine(ActivateFileNameFieldProcess());
			}
		}

		public void SelectButtonClicked()
		{
			//LogUtil.Log("SelectButtonClicked");
			if (!selectOnClick && fileEntryField != null)
			{
				if (fileEntryField.text != string.Empty)
				{
					string path = currentPath + slash + fileEntryField.text;
					if (!_keepOpen)
					{
						Hide();
					}
					if (callback != null)
					{
						callback(path);
					}
					if (fullCallback != null)
					{
						fullCallback(path, !_keepOpen);
					}
				}
			}
			else if (selected != null && ((selected.isDir && selectDirectory) || (!selected.isDir && !selectDirectory)))
			{
				string fullPath = selected.fullPath;
				if (!_keepOpen)
				{
					Hide();
				}
				if (callback != null)
				{
					callback(fullPath);
				}
				if (fullCallback != null)
				{
					fullCallback(fullPath, !_keepOpen);
				}
			}
		}

		public void CancelButtonClicked()
		{
			if (canCancel)
			{
				Hide();
				if (callback != null)
				{
					callback(string.Empty);
				}
				if (fullCallback != null)
				{
					fullCallback(string.Empty, true);
				}
			}
		}

		private void SyncSort()
		{
			if (cachedFiles != null)
			{
				if (lastCacheUseFlatten)
				{
					sortedFilesAndDirs = cachedFiles;
					SortFilesAndDirs(sortedFilesAndDirs);
				}
				else
				{
					switch (directoryOption)
					{
					case UserPreferences.DirectoryOption.Hide:
						sortedFilesAndDirs = cachedFiles;
						SortFilesAndDirs(sortedFilesAndDirs);
						break;
					case UserPreferences.DirectoryOption.Intermix:
						sortedFilesAndDirs = new List<FileAndDirInfo>();
						sortedFilesAndDirs.AddRange(cachedFiles);
						SortFilesAndDirs(sortedFilesAndDirs);
						break;
					case UserPreferences.DirectoryOption.ShowFirst:
						// P0: ShowLast 原来与 ShowFirst 代码完全相同，等于没实现；这里按目录位置真正分开
						sortedFilesAndDirs = BuildSortedDirsAndFiles(cachedFiles, true);
						break;
					case UserPreferences.DirectoryOption.ShowLast:
						sortedFilesAndDirs = BuildSortedDirsAndFiles(cachedFiles, false);
						break;
					}
				}
			}
			ResetDisplayedPage();
		}

		protected void HideButton(FileButton fb)
		{
			//manageContentTransform这里是true
			if (manageContentTransform && displayedFileButtons.Contains(fb))
			{
				fb.gameObject.SetActive(false);
				displayedFileButtons.Remove(fb);
			}
		}
		void HideButton(FileAndDirInfo info)
        {
            if (info.button != null)
            {
				if (displayedFileButtons.Contains(info.button))
				{
					displayedFileButtons.Remove(info.button);
				}
				// P1: 不再销毁，改为回收进池等待复用
				RecycleButton(info.button);
				info.button = null;
            }
        }
		int lastSyncFrame = 0;

		// P1: 按钮复用池。
		// 原来 HideButton 直接把按钮 PoolManager.ReleaseObject 并把引用置 null，
		// 于是每次翻页/刷新都要重新 SpawnObject + AddComponent + InitUI + DestroyImmediate 一遍。
		// 一页几十到几百个按钮，这一串就是"切页卡一下"的主要来源。
		// 现在把不用的按钮留在池里：下次要按钮时直接拿回来，重新 Set 一遍数据即可
		// （FileButton.Set 里所有 onClick/onValueChanged 都已经 RemoveAllListeners，复用是安全的）。
		const int MaxSpareFileButtons = 512;
		readonly Stack<FileButton> m_SpareFileButtons = new Stack<FileButton>();
		// 同一个按钮有可能被「隐藏」和「刷新」两条路径各回收一次，靠这个集合保证只入栈一次
		readonly HashSet<FileButton> m_SpareSet = new HashSet<FileButton>();

		void RecycleButton(FileButton fb)
		{
			if (fb == null)
			{
				return;
			}
			if (m_SpareSet.Contains(fb))
			{
				return;
			}
			fb.gameObject.SetActive(false);
			if (m_SpareFileButtons.Count < MaxSpareFileButtons)
			{
				m_SpareFileButtons.Push(fb);
				m_SpareSet.Add(fb);
			}
			else
			{
				PoolManager.ReleaseObject(fb.gameObject);
			}
		}
		private void SyncDisplayed()
		{
#if DEBUG
			string stackTrace = new System.Diagnostics.StackTrace().ToString();
			LogUtil.LogWarning("SyncDisplayed "+ stackTrace);
#endif
			//LogUtil.LogWarning("SyncDisplayed");

			if (sortedFilesAndDirs == null)
			{
				return;
			}
			ClearImageQueue();
			int num = 0;
			int num2 = 0;
			int num3 = 0;
			int num4 = 0;
			// 0.20.1: 卡片尺寸保持原生，列数按卡片区实际可用宽度自适应；余量平分让网格居中
			UpdateAdaptiveColumnCount();
			Vector2 vector = cellSize + cellSpacing;
			if (!manageContentTransform)
			{
				foreach (FileButton displayedFileButton in displayedFileButtons)
				{
					displayedFileButton.gameObject.SetActive(false);
					displayedFileButton.transform.SetParent(null, false);
				}
				displayedFileButtons.Clear();
			}
			int num5 = (_page - 1) * _limitXMultiple + 1;
			int num6 = _page * _limitXMultiple;

			HashSet<string> clothTag = null;
			if (this.needFilterClothing)
            {
				clothTag = GetClothingFilter();
			}
			HashSet<string> hairTag = null;
			if (this.needFilterHair)
			{
				hairTag = GetHairFilter();
			}
			// 0.19: 把逐条重复计算的筛选参数提到循环外（作者名解析、未知标签开关、no tag/unknown 判断）
			string creatorFilterName = null;
			if (!inGame && _creatorFilter != "All" && !string.IsNullOrEmpty(_creatorFilter))
			{
				creatorFilterName = CreatorNameFromFilter(_creatorFilter);
			}
			string unknownClothingVal = unknownClothingTagFilterChooser != null ? unknownClothingTagFilterChooser.val : null;
			string unknownHairVal = unknownHairTagFilterChooser != null ? unknownHairTagFilterChooser.val : null;
			// 未知标签选择器选了具体标签时，本身就算一个「未知标签」过滤条件（不再要求额外勾上 unknown 开关）
			bool clothingFilterActive = clothTag != null && (clothTag.Count > 0 || !string.IsNullOrEmpty(unknownClothingVal));
			bool hairFilterActive = hairTag != null && (hairTag.Count > 0 || !string.IsNullOrEmpty(unknownHairVal));
			bool includeNoTagClothing = clothTag != null && clothTag.Contains("no tag");
			bool includeUnknownClothing = (clothTag != null && clothTag.Contains("unknown")) || !string.IsNullOrEmpty(unknownClothingVal);
			bool includeNoTagHair = hairTag != null && hairTag.Contains("no tag");
			bool includeUnknownHair = (hairTag != null && hairTag.Contains("unknown")) || !string.IsNullOrEmpty(unknownHairVal);

			foreach (FileAndDirInfo sortedFilesAndDir in sortedFilesAndDirs)
			{
				FileEntry fileEntry = sortedFilesAndDir.FileEntry;
				//FileButton button = sortedFilesAndDir.button;
				//if (button != null)
				{
					if (fileEntry != null)
					{
						if (!MatchesPathFilter(sortedFilesAndDir) || !MatchesUserTagFilter(sortedFilesAndDir))
						{
							HideButton(sortedFilesAndDir);
							continue;
						}
                        if (clothingFilterActive)
                        {
							VarFileEntry varFileEntry = fileEntry as VarFileEntry;
                            if (varFileEntry != null)
                            {
								bool pass = false;
                                if (varFileEntry.ClothingTags != null)
                                {
                                    foreach (var item in varFileEntry.ClothingTags)
                                    {
                                        if (clothTag.Contains(item))
                                        {
                                            pass = true;
                                            break;
                                        }
                                    }
                                }
                                if (!pass)
                                {
									//如果包含了no tag，则特殊处理
                                    if (includeNoTagClothing)
                                    {
										if (varFileEntry.ClothingTags == null||varFileEntry.ClothingTags.Count==0)
                                        {
											pass = true;
										}
									}
								}

                                if (!pass && includeUnknownClothing)
                                {
                                    if (varFileEntry.ClothingTags != null)
                                    {
                                        foreach (var item in varFileEntry.ClothingTags)
                                        {
											if (string.IsNullOrEmpty(unknownClothingVal) ? !TagFilter.AllClothingTags.Contains(item) : unknownClothingVal == item)
                                            {
                                                pass = true;
                                                break;
                                            }
                                        }
                                    }
                                }
                                if (!pass)
                                {
                                    HideButton(sortedFilesAndDir);
                                    continue;
                                }
                            }
                        }
						if (hairFilterActive)
						{
							VarFileEntry varFileEntry = fileEntry as VarFileEntry;
							if (varFileEntry != null)
							{
								bool pass = false;
								if (varFileEntry.HairTags != null)
								{
									foreach (var item in varFileEntry.HairTags)
									{
										if (hairTag.Contains(item))
										{
											pass = true;
											break;
										}
									}
								}
								if (!pass)
								{
									//如果包含了no tag，则特殊处理
									if (includeNoTagHair)
									{
										if (varFileEntry.HairTags == null || varFileEntry.HairTags.Count == 0)
										{
											pass = true;
										}
									}
								}
								if (!pass && includeUnknownHair)
								{
									if (varFileEntry.HairTags != null)
									{
										foreach (var item in varFileEntry.HairTags)
										{
											if (string.IsNullOrEmpty(unknownHairVal) ? !TagFilter.AllHairTags.Contains(item) : unknownHairVal == item)
											{
												pass = true;
												break;
											}
										}
									}
								}
								if (!pass)
								{
									HideButton(sortedFilesAndDir);
									continue;
								}
							}
						}

						if (_onlyFavorites && !sortedFilesAndDir.isFavorite)
						{
							//HideButton(button);
							HideButton(sortedFilesAndDir);
							continue;
						}
						if (_onlyInstalled && !sortedFilesAndDir.isInstalled)
						{
                            //HideButton(button);
							HideButton(sortedFilesAndDir);
							continue;
						}
						if (_onlyAutoInstall && !sortedFilesAndDir.isAutoInstall)
						{
							//HideButton(button);
							HideButton(sortedFilesAndDir);
							continue;
						}
						//if (_onlyTemplates && !sortedFilesAndDir.isTemplate)
						//{
						//	HideButton(button);
						//	continue;
						//}
						if (!MatchesSearch(sortedFilesAndDir))
						{
							HideButton(sortedFilesAndDir);
							continue;
						}
						//需要过滤
						if (creatorFilterName != null)
                        {
                            string creator = creatorFilterName;
                            if (fileEntry is VarFileEntry)
                            {
                                VarFileEntry varFileEntry = fileEntry as VarFileEntry;
                                if (!varFileEntry.Package.Uid.StartsWith(creator + "."))
                                {
                                    //HideButton(button);
							HideButton(sortedFilesAndDir);
                                    continue;
								}
                            }
                            else if (fileEntry is SystemFileEntry)
                            {
                                var systemFileEntry = fileEntry as SystemFileEntry;
                                if (systemFileEntry.package != null)
                                {
                                    if (systemFileEntry.package.Creator != creator)
                                    {
                                        //HideButton(button);
							HideButton(sortedFilesAndDir);
                                        continue;
									}
                                }
                            }
                        }
                    }
                    num++;
					if (num < num5 || num > num6)
					{
						//HideButton(button);
							HideButton(sortedFilesAndDir);
					}
					else
					{
						var cachedFile2 = sortedFilesAndDir;
                        if (cachedFile2.button == null)
                        {
							cachedFile2.button = CreateFileButton(cachedFile2.Name,
								cachedFile2.FullName, false,
								cachedFile2.isWriteable, cachedFile2.isHidden,
								cachedFile2.isHiddenModifiable, cachedFile2.isFavorite,
								cachedFile2.isAutoInstall, cachedFile2.isTemplate,
								cachedFile2.isTemplateModifiable);
						}
                        cachedFile2.button.gameObject.SetActive(false);
                        cachedFile2.button.transform.SetParent(fileContent, false);

                        FileButton button = sortedFilesAndDir.button;

						if (manageContentTransform)
						{
							button.gameObject.SetActive(true);
							RectTransform rectTransform = button.rectTransform;
							if (rectTransform != null)
							{
								rectTransform.anchorMin = new Vector2(0, 1);
								rectTransform.anchorMax = new Vector2(0, 1);
								rectTransform.pivot = new Vector2(0, 1);
								rectTransform.sizeDelta = new Vector2(370,420);
								float cardScale = cellSize.x / 370f;
								rectTransform.localScale = new Vector3(cardScale, cardScale, 1f);
								rectTransform.localRotation = Quaternion.identity;


								Vector2 anchoredPosition = default(Vector2);
								anchoredPosition.x = m_GridOffsetX + (float)num4 * vector.x;
								anchoredPosition.y = (float)(-num3) * vector.y;
								rectTransform.anchoredPosition = anchoredPosition;
								num4++;
								if (num4 == columnCount)
								{
									num4 = 0;
									num3++;
								}
								num2++;
							}
						}
						//else
						//{
						//	button.gameObject.SetActive(true);
						//	button.transform.SetParent(fileContent, false);
						//	num2++;
						//}
						displayedFileButtons.Add(button);
						SyncFileButtonImage(button);
					}
				}
			}
			if (manageContentTransform)
			{
				float y = (float)(num3 + 1) * vector.y;
				Vector2 sizeDelta = fileContent.sizeDelta;
				sizeDelta.y = y;
				fileContent.sizeDelta = sizeDelta;
			}
			if (showingCountText != null)
			{
				if (num6 > num)
				{
					num6 = num;
				}
				showingCountText.text = num5 + "-" + num6 + " / " + num;
				// 0.20.1: 内容区右上角「排序：…」与标题旁「N 项」
				m_HeaderCountText = showingCountText.text;
				m_HeaderTotal = num;
				UpdateHeaderInfoText();
			}
			_totalPages = (num - 1) / _limitXMultiple + 1;
		}

		protected List<FileAndDirInfo> FilterFormat(List<FileAndDirInfo> files, bool skipFileFormatCheck = false)
		{
			List<FileAndDirInfo> list = files;
			if (!string.IsNullOrEmpty(fileFormat) && !skipFileFormatCheck)
			{
				List<FileAndDirInfo> list3 = new List<FileAndDirInfo>();
				string[] array = fileFormat.Split('|');
				for (int j = 0; j < list.Count; j++)
				{
					string text = string.Empty;
					if (list[j].Name.Contains("."))
					{
						text = list[j].Name.Substring(list[j].Name.LastIndexOf('.') + 1).ToLowerInvariant();
					}
					for (int k = 0; k < array.Length; k++)
					{
						if (text == array[k].Trim().ToLowerInvariant())
						{
							list3.Add(list[j]);
						}
					}
				}
				list = list3;
			}
			return list;
		}
		
		protected void UpdateFileListCacheThreadSafe()
		{
			//LogUtil.LogVerbose("UpdateFileListCacheThreadSafe");
			List<FileAndDirInfo> list = new List<FileAndDirInfo>();
			if (useFlatten)
			{
				List<FileEntry> list3 = new List<FileEntry>();
				try
				{
					if (fileFormat == "var")
                    {
						var vars = FileManager.singleton.GetAllVars();
						foreach (var item in vars)
						{
							var entry = new SystemFileEntry(item);
							list3.Add(entry);
						}
					}
					else if (inGame)
                    {
						// P1: 原来对递归列出的每个文件都做一次 File.Exists 查同名 jpg，
						// Custom 目录动辄几千个文件，就是几千次 stat 系统调用。
						// 改成先把 jpg 建成哈希索引，再按扩展名比对。
						string[] files;
						//v0.18 修复: 全新安装里 Saves/Person 这类目录可能还不存在，
						//GetFiles 会抛 DirectoryNotFoundException，被外层 catch 记成一条错误日志，
						//列表则空白。这里先判存在，缺目录就当空列表处理。
						if (!Directory.Exists(defaultPath))
						{
							LogUtil.LogVerbose("[var browser] inGame directory not found: " + defaultPath);
							files = new string[0];
						}
						else
						{
							files = Directory.GetFiles(defaultPath, "*.*", SearchOption.AllDirectories);
						}
						string suffix = "." + fileFormat;
						// 与原逻辑保持一致：只有外观预设/场景这两类才要求同名 jpg 才算可显示条目
						bool needThumb = fileFormat == "vap" || fileFormat == "json";
						HashSet<string> jpgIndex = null;
						if (needThumb)
						{
							jpgIndex = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
							for (int fi = 0; fi < files.Length; fi++)
							{
								if (files[fi].EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))
								{
									jpgIndex.Add(files[fi]);
								}
							}
						}
						for (int fi = 0; fi < files.Length; fi++)
						{
							string item = files[fi];
							if (!item.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
							{
								continue;
							}
							if (needThumb)
							{
								int dot = item.LastIndexOf('.');
								if (dot <= 0) continue;
								if (!jpgIndex.Contains(item.Substring(0, dot) + ".jpg")) continue;
							}
							list3.Add(new SystemFileEntry(item));
						}
                    }
                    else
                    {
						if (fileFormat != null)
						{
							string regex = "\\.(" + fileFormat + ")$";
							FileManager.FindVarFilesRegex(currentPath, regex, list3);
						}
						else
						{
							FileManager.FindVarFiles(currentPath, "*", list3);
						}
					}

					//在这里进行筛选
					bool sceneFilterOther = defaultPath == "Saves" && fileFormat == "json";
					bool presetFilterOther = defaultPath == "Custom" && fileFormat == "vap";
					bool presetFilterPerson = defaultPath == "Custom/Atom/Person" && fileFormat == "vap";
					//0.18.19 diag: 候选条目数
					if (currentPath != null && currentPath.IndexOf("Saves/scene", StringComparison.OrdinalIgnoreCase) >= 0)
					{
						LogUtil.LogVerbose("[var browser] candidates for " + currentPath + ": " + list3.Count + ", inGame=" + inGame);
					}
					foreach (FileEntry item7 in list3)
					{
						if (item7 is VarFileEntry)
						{
							VarFileEntry varFileEntry = item7 as VarFileEntry;
							//Fix 2: 现算可见性，避免扫描时写下的 isNewestEnabledVersion 过期
							//导致刚安装/刚移动过的包连同它的场景一起被过滤掉
							if (!FileManager.IsPackageVisibleForListing(varFileEntry.Package))
							{
								if (varFileEntry.InternalPath.StartsWith("Saves/scene/")) LogUtil.LogVerbose("[var browser] scene filtered as not-newest: " + item7.Path);
								continue;
							}
                            if (sceneFilterOther)
                            {
								if (varFileEntry.InternalPath.StartsWith("Saves/scene/"))
								{
									continue;
								}
							}
							else if (presetFilterOther)
							{
								//所有的预设
								if (varFileEntry.InternalPath.StartsWith("Custom/Atom/Person/Pose/"))
									continue;//pose忽略
								else if (varFileEntry.InternalPath.StartsWith("Custom/Hair/"))
									continue;
								else if (varFileEntry.InternalPath.StartsWith("Custom/Clothing/"))
									continue;
								else if (varFileEntry.InternalPath.StartsWith("Custom/Atom/Person/"))
									continue;
							}
							else if (presetFilterPerson)
							{
								if (varFileEntry.InternalPath.StartsWith("Custom/Atom/Person/Pose/"))
									continue;//pose忽略
								if (varFileEntry.InternalPath.StartsWith("Custom/Atom/Person/Hair/"))
									continue;
								if (varFileEntry.InternalPath.StartsWith("Custom/Atom/Person/Clothing/"))
									continue;
							}
                        }
                        if (item7.Exists || FileManager.IsPackage(item7.Path))
                        {
                            FileAndDirInfo item2 = new FileAndDirInfo(item7);
                            list.Add(item2);
                        }
                        else
						{
							LogUtil.LogError("Unable to read file " + item7.Path);
							threadHadException = true;
							threadException = "Unable to read file " + item7.Path;
						}
					}
				}
				catch (Exception ex2)
				{
					LogUtil.LogError("uFileBrowser: " + ex2);
					threadHadException = true;
					threadException = ex2.Message;
				}
				list = FilterFormat(list, true);
			}

			//这里是初始化这个页面所有的作者信息
			//过滤创作者
			if (!inGame)
            {
				string lastCreator = null;
                if (_creatorFilter != "All")
                {
					lastCreator = CreatorNameFromFilter(_creatorFilter);
				}
                Dictionary<string, int> dic = new Dictionary<string, int>();
                List<string> ret = new List<string>();
				bool keepCreator = false;
                foreach (var item in list)
                {
					string creator = null;
					if (item.FileEntry is VarFileEntry)
                    {
						string uid = item.FileEntry.Uid;
						creator = uid.Substring(0, uid.IndexOf('.'));
					}
                    else if (item.FileEntry is SystemFileEntry)
                    {
                        var package = (item.FileEntry as SystemFileEntry).package;
                        if (package != null)
                        {
                            creator = package.Creator;
                        }
                    }
                    if (creator == null)
                    {
						LogUtil.LogError("no creator:" + item.FileEntry.Path);
                    }
                    else
                    {
						if (!dic.ContainsKey(creator))
							dic.Add(creator, 0);
						dic[creator]++;

						if (creator == lastCreator)
						{
							keepCreator = true;
						}
					}
                    
                }
                foreach (var item in dic)
                {
                    ret.Add(item.Key);
                }
                ret.Sort((a, b) =>
                {
                    // P0: 比较器必须满足 IComparer 契约，相等时返回 0（原来相等也返回 1，List.Sort 可能抛异常）
                    int cmp = dic[b].CompareTo(dic[a]);
                    if (cmp != 0)
                        return cmp;
                    return string.CompareOrdinal(a, b);
                });
				string choice = "All";
                for (int i = 0; i < ret.Count; i++)
                {
					string creator = ret[i];
                    ret[i] += "(" + dic[ret[i]] + ")";
					if (keepCreator)
					{
						if (creator == lastCreator)
						{
							choice = ret[i];
						}
					}
				}
                ret.Insert(0, "All");
                creatorFilterChooser.choices = ret;
				//这里会调用回调函数，会有问题。只设置显示
				creatorFilterChooser.valNoCallback=choice;
				_creatorFilter = choice;
			}

            cachedFiles = list;
			lastCacheFileFormat = fileFormat;
			lastCacheFileRemovePrefix = fileRemovePrefix;
			lastCacheUseFlatten = useFlatten;
			lastCacheIncludeRegularDirsInFlatten = includeRegularDirsInFlatten;
			lastCachePackageFilter = currentPackageFilter;
			lastCacheTime = DateTime.Now;
			lastCacheForceOnlyShowTemplates = forceOnlyShowTemplates;
			lastCacheDir = currentPath;
			lastCacheInGame = inGame;
			cacheDirty = false;
			RebuildSidebarData();
		}

		private void UpdateFileList()
		{
			//0.18.19 diag: 本次是否真的重建、时间戳谁大谁小
			bool dirtyBefore = cacheDirty;
			bool didRebuild = false;
			string previousSelectedPath = null;
			//Debug.Log("UpdateFileList");
            if (!cacheDirty)
            {
                if (currentPath != lastCacheDir)
                {
                    cacheDirty = true;
                }
                else if (useFlatten != lastCacheUseFlatten)
                {
                    cacheDirty = true;
                }
                else if (fileFormat != lastCacheFileFormat)
                {
                    cacheDirty = true;
                }
                else if (fileRemovePrefix != lastCacheFileRemovePrefix)
                {
                    cacheDirty = true;
                }
                else if (FileManager.lastPackageRefreshTime > lastCacheTime)
                {
                    cacheDirty = true;
                }
                else if (lastCachePackageFilter != currentPackageFilter)
                {
                    cacheDirty = true;
                }
                else if (useFlatten && FileManager.CheckIfDirectoryChanged(currentPath, lastCacheTime))
                {
                    cacheDirty = true;
                }
                else if (useFlatten && includeRegularDirsInFlatten != lastCacheIncludeRegularDirsInFlatten)
                {
                    cacheDirty = true;
                }
                else if (!useFlatten && FileManager.CheckIfDirectoryChanged(currentPath, lastCacheTime, false))
                {
                    cacheDirty = true;
                }
                else if (forceOnlyShowTemplates != lastCacheForceOnlyShowTemplates)
                {
                    cacheDirty = true;
                }
				else if (lastCacheInGame != inGame)
                {
					cacheDirty = true;
                }
			}
				//LogUtil.LogVerbose("cacheDirty:"+ cacheDirty);
			if (cacheDirty)
			{
				int num = 0;
				previousSelectedPath = selected != null ? selected.fullPath : null;
				// P0: 刷新/切目录时不再清空用户搜索词（原来会调用 ClearSearch，用户输入直接被抹掉）
				if (cachedFiles != null)
				{
					num += cachedFiles.Count;
					foreach (FileAndDirInfo cachedFile in cachedFiles)
					{
						if (cachedFile.button != null)
						{
							// P1: 统一走回收池（原来直接 ReleaseObject，缓存里的按钮和池里的按钮会各持一份）
							RecycleButton(cachedFile.button);
							cachedFile.button = null;
						}
					}
				}
				displayedFileButtons.Clear();
				threadHadException = false;

				didRebuild = true;
				UpdateFileListCacheThreadSafe();
				if (threadHadException && statusField != null)
				{
					statusField.text = threadException;
				}
				ClearImageQueue();
				int num2 = 0;
                foreach (FileAndDirInfo cachedFile2 in cachedFiles)
                {
					//所有的列表项都需要创建button，太卡了
					if (!s_OptimzeFileButton)
                    {
						cachedFile2.button = CreateFileButton(cachedFile2.Name,
							cachedFile2.FullName, false,
							cachedFile2.isWriteable, cachedFile2.isHidden,
							cachedFile2.isHiddenModifiable, cachedFile2.isFavorite,
							cachedFile2.isAutoInstall, cachedFile2.isTemplate,
							cachedFile2.isTemplateModifiable);

						cachedFile2.button.gameObject.SetActive(false);
						if (manageContentTransform)
						{
							cachedFile2.button.transform.SetParent(fileContent, false);
						}
					}
                    
					num2++;
                }
            }
			//0.18.19 diag: 重建结果
			int sceneEntryCount = 0;
			bool previousSelectionPresent = false;
			foreach (FileAndDirInfo rebuiltInfo in cachedFiles)
			{
				VarFileEntry rebuiltVar = rebuiltInfo.FileEntry as VarFileEntry;
				if (rebuiltVar != null && rebuiltVar.InternalPath.StartsWith("Saves/scene/")) sceneEntryCount++;
				if (previousSelectedPath != null && rebuiltInfo.FullName == previousSelectedPath) previousSelectionPresent = true;
			}
			LogUtil.LogVerbose("[var browser] UpdateFileList: dirtyBefore=" + dirtyBefore + ", didRebuild=" + didRebuild
				+ ", items=" + (cachedFiles != null ? cachedFiles.Count : -1) + ", sceneEntries=" + sceneEntryCount
				+ ", dir=" + currentPath + ", format=" + fileFormat + ", inGame=" + inGame
				+ ", previousSelection=" + (previousSelectedPath == null ? "<none>" : previousSelectedPath)
				+ ", present=" + previousSelectionPresent
				+ ", stamp=" + FileManager.lastPackageRefreshTime.ToString("HH:mm:ss.fff")
				+ ", cacheTime=" + lastCacheTime.ToString("HH:mm:ss.fff"));
			SyncSort();
		}
		static bool s_OptimzeFileButton = true;

		private void UpdateDirectoryList()
		{
		}

		private void Awake()
		{
			char directorySeparatorChar = Path.DirectorySeparatorChar;
			slash = directorySeparatorChar.ToString();
			drives = new List<string>(Directory.GetLogicalDrives());
			displayedFileButtons = new HashSet<FileButton>();
			queuedThumbnails = new HashSet<var_browser.CustomImageLoaderThreaded.QueuedImage>();
		}
		void Start()
		{ 
			if (renameFieldAction != null)
			{
				InputFieldAction inputFieldAction = renameFieldAction;
				inputFieldAction.onSubmitHandlers = (InputFieldAction.OnSubmit)Delegate.Combine(inputFieldAction.onSubmitHandlers, new InputFieldAction.OnSubmit(OnRenameConfirm));
			}
			if (onlyShowLatestToggle != null)
			{
				onlyShowLatestToggle.isOn = _onlyShowLatest;
			}
			if (showHiddenToggle != null)//onlyInstalled
			{
				showHiddenToggle.isOn = _onlyInstalled;
				showHiddenToggle.transform.Find("Label").GetComponent<Text>().text = "仅已安装";
				showHiddenToggle.onValueChanged.AddListener(SetOnlyInstalled);
			}

			if (showAutoInstallToggle != null)//onlyInstalled
			{
				showAutoInstallToggle.isOn = _onlyAutoInstall;
				showAutoInstallToggle.transform.Find("Label").GetComponent<Text>().text = "仅自动安装";
				showAutoInstallToggle.onValueChanged.AddListener(SetOnlyAutoInstall);
			}

			if (onlyFavoritesToggle != null)
			{
				onlyFavoritesToggle.isOn = _onlyFavorites;
				onlyFavoritesToggle.onValueChanged.AddListener(SetOnlyFavorites);
				Transform favLabel = onlyFavoritesToggle.transform.Find("Label");
				if (favLabel != null)
				{
					Text favText = favLabel.GetComponent<Text>();
					if (favText != null) favText.text = "仅收藏";
				}
			}

			if (onlyTemplatesToggle != null)
			{
				onlyTemplatesToggle.isOn = _onlyTemplates;
				onlyTemplatesToggle.onValueChanged.AddListener(SetOnlyTemplates);
				Transform tplLabel = onlyTemplatesToggle.transform.Find("Label");
				if (tplLabel != null)
				{
					Text tplText = tplLabel.GetComponent<Text>();
					if (tplText != null) tplText.text = "仅模板";
				}
			}
			if (limitSlider != null)
			{
				limitSlider.value = _limit;
				limitSlider.onValueChanged.AddListener(SetLimit);
			}
			_limitXMultiple = _limit * limitMultiple;
			if (limitValueText != null)
			{
				limitValueText.text = _limitXMultiple.ToString("F0");
			}
			if (openPackageButton != null)
			{
				openPackageButton.onClick.AddListener(OpenPackageInManager);
			}
			if (openOnHubButton != null)
			{
				openOnHubButton.onClick.AddListener(OpenOnHub);
			}
			if (promotionalButton != null)
			{
				promotionalButton.onClick.AddListener(GoToPromotionalLink);
			}
			if (sortByPopup != null)
			{
				sortByPopup.currentValueNoCallback = _sortBy.ToString();
				UIPopup uIPopup = sortByPopup;
				uIPopup.onValueChangeHandlers = SetSortBy;// (UIPopup.OnValueChange)Delegate.Combine(uIPopup.onValueChangeHandlers, new UIPopup.OnValueChange(SetSortBy));
			}
			if (directoryOptionPopup != null)
			{
				directoryOptionPopup.currentValueNoCallback = _directoryOption.ToString();
				UIPopup uIPopup2 = directoryOptionPopup;
				uIPopup2.onValueChangeHandlers = SetDirectoryOption;// (UIPopup.OnValueChange)Delegate.Combine(uIPopup2.onValueChangeHandlers, new UIPopup.OnValueChange(SetDirectoryOption));
			}

			//JSONStorableFloat jsf = new JSONStorableFloat("UI Scale", 1, 0.9f, 1f, true, true);
			//CreateRightSlider(jsf, 0-10);
			//jsf.setCallbackFunction = val =>
			//{
			//	var rt = this.window.GetComponent<RectTransform>();
			//	rt.localScale = new Vector3(val,val,val);
			//};

			int offset = 0;
			CreateRightHeader("自定义", 0-10+ offset, Color.black);
			CreateRightButton("场景", -50 + offset).button.onClick.AddListener(() =>
			{
				VamHookPlugin.singleton.OpenCustomScene();
			});

			CreateRightButton("已保存人物", -100 + offset).button.onClick.AddListener(() =>
			{
				VamHookPlugin.singleton.OpenCustomSavedPerson();
			});
			CreateRightButton("人物预设", -150 + offset).button.onClick.AddListener(() =>
			{
				VamHookPlugin.singleton.OpenPersonPreset();
			});
			CreateRightHeader("分类", -200 - 10 + offset, Color.black);
			CreateRightButton("场景", -250 + offset).button.onClick.AddListener(() =>
			{
				VamHookPlugin.singleton.OpenCategoryScene();
			});
			CreateRightButton("服装", -300 + offset).button.onClick.AddListener(() =>
			{
				VamHookPlugin.singleton.OpenCategoryClothing();
			});
			CreateRightButton("头发", -350 + offset).button.onClick.AddListener(() =>
			{
				VamHookPlugin.singleton.OpenCategoryHair();
			});
			CreateRightButton("姿势", -400 + offset).button.onClick.AddListener(() =>
			{
				VamHookPlugin.singleton.OpenCategoryPose();
			});

			CreateRightHeader("预设", -450 - 10 + offset, Color.black);
			CreateRightButton("人物", -500 + offset).button.onClick.AddListener(() =>
			{
				VamHookPlugin.singleton.OpenPresetPerson();
			});
			CreateRightButton("服装", -550 + offset).button.onClick.AddListener(() =>
			{
				VamHookPlugin.singleton.OpenPresetClothing();
			});
			CreateRightButton("头发",-600 + offset).button.onClick.AddListener(() =>
			{
				VamHookPlugin.singleton.OpenPresetHair();
			});
			CreateRightButton("其他",-650 + offset).button.onClick.AddListener(() =>
			{
				VamHookPlugin.singleton.OpenPresetOther();
			});
			CreateRightHeader("杂项", -700 - 10 + offset, Color.black);
			CreateRightButton("资源包", -750 + offset).button.onClick.AddListener(() =>
			{
				VamHookPlugin.singleton.OpenMiscCUA();
			});
			CreateRightButton("全部", -800 + offset).button.onClick.AddListener(() =>
			{
				VamHookPlugin.singleton.OpenMiscAll();
			});


            //left
            BuildBrowseSidebar();
            ApplyReleaseStartChrome();
        }
		JSONStorableStringChooser unknownClothingTagFilterChooser;
		JSONStorableStringChooser unknownHairTagFilterChooser;
		void SyncUnknownClothingFilter(string s)
		{
			ResetDisplayedPage();
		}
		/// <summary>
		/// 扫描完新包后把新出现的标签补进下拉框，不用重启 VaM。
		/// 原来只在浏览器创建那一刻取一次快照，装了新包必须重启才能按新标签筛选。
		/// </summary>
		void RefreshUnknownTagChoices()
		{
			RefreshChooser(unknownClothingTagFilterChooser, TagRegistry.GetClothingUnknownChoices());
			RefreshChooser(unknownHairTagFilterChooser, TagRegistry.GetHairUnknownChoices());
		}
		static void RefreshChooser(JSONStorableStringChooser chooser, List<string> choices)
		{
			if (chooser == null || choices == null) return;
			// 第一项固定为 "" = (任意)；当前值无效时也回到 (任意)，不要默认选中第一个未知标签
			List<string> list = new List<string>();
			list.Add("");
			for (int i = 0; i < choices.Count; i++)
			{
				string s = choices[i];
				if (!string.IsNullOrEmpty(s) && !list.Contains(s)) list.Add(s);
			}
			string current = chooser.val;
			chooser.choices = list;
			//只设置显示，不触发回调，否则会在这里触发一次多余的列表刷新
			if (!string.IsNullOrEmpty(current) && list.Contains(current))
			{
				chooser.valNoCallback = current;
			}
			else
			{
				chooser.valNoCallback = "";
			}
		}
		void SyncUnknownHairFilter(string s)
		{
			ResetDisplayedPage();
		}

		void OnHairTagChange(JSONStorableBool jsb)
        {
            if (hairOnlyAllowSingleFilter.val && jsb.val)
            {
                //把其他的都去掉掉
                foreach (var item in HairRegionTagsJsonStorable)
                {
                    if (item != jsb) item.valNoCallback = false;
                }
                foreach (var item in HairTypeTagsJsonStorable)
                {
                    if (item != jsb) item.valNoCallback = false;
                }
				foreach (var item in HairOtherTagsJsonStorable)
				{
					if (item != jsb) item.valNoCallback = false;
				}
				//if (ClothingNoTagJsonStorable != jsb) ClothingNoTagJsonStorable.valNoCallback = false;
			}
            ResetDisplayedPage();
		}
		void OnClothingTagChange(JSONStorableBool jsb)
        {
            if (onlyAllowSingleFilter.val && jsb.val)
            {
                //把其他的都去掉掉
                foreach (var item in ClothingRegionTagsJsonStorable)
                {
                    if (item != jsb) item.valNoCallback = false;
                }
                foreach (var item in ClothingOtherTagsJsonStorable)
                {
                    if (item != jsb) item.valNoCallback = false;
                }
                foreach (var item in ClothingTypeTagsJsonStorable)
                {
                    if (item != jsb) item.valNoCallback = false;
                }
            }
            ResetDisplayedPage();
		}
		JSONStorableBool onlyAllowSingleFilter;
		JSONStorableBool hairOnlyAllowSingleFilter;
		void SetClothingOnlyAllowSingleFilter(bool val)
		{
            if (val)
            {
				bool have = false;
                //把其他的都去掉掉
                foreach (var item in ClothingRegionTagsJsonStorable)
                {
                    if (!have)
                    {
                        if (item.val) have = true;
                    }
                    else
                    {
                        item.valNoCallback = false;
                    }
                }
                foreach (var item in ClothingTypeTagsJsonStorable)
                {
                    if (!have)
                    {
                        if (item.val) have = true;
                    }
                    else
                    {
                        item.valNoCallback = false;
                    }
                }
                foreach (var item in ClothingOtherTagsJsonStorable)
                {
                    if (!have)
                    {
                        if (item.val) have = true;
                    }
                    else
                    {
                        item.valNoCallback = false;
                    }
                }
                // no tag优先级最低
                //if (!have)
                //{
                //    if (ClothingNoTagJsonStorable.val) ClothingNoTagJsonStorable.valNoCallback = true;
                //}
                //else
                //{
                //    ClothingNoTagJsonStorable.valNoCallback = false;
                //}
            }
            ResetDisplayedPage();
		}
		void SetHairOnlyAllowSingleFilter(bool val)
		{
            if (val)
            {
                bool have = false;
                //把其他的都去掉掉
                foreach (var item in HairRegionTagsJsonStorable)
                {
                    if (!have)
                    {
                        if (item.val) have = true;
                    }
                    else
                    {
                        item.valNoCallback = false;
                    }
                }
                foreach (var item in HairTypeTagsJsonStorable)
                {
                    if (!have)
                    {
                        if (item.val) have = true;
                    }
                    else
                    {
                        item.valNoCallback = false;
                    }
                }
				foreach (var item in HairOtherTagsJsonStorable)
				{
					if (!have)
					{
						if (item.val) have = true;
					}
					else
					{
						item.valNoCallback = false;
					}
				}
            }
            ResetDisplayedPage();
		}

		protected string _creatorFilter = "All";
		JSONStorableStringChooser creatorFilterChooser;
		public UIDynamicPopup creatorPopup = null;
		protected void SyncCreatorFilter(string s)
		{
			//LogUtil.LogVerbose("SyncCreatorFilter "+s);
			_creatorFilter = s;
			ResetDisplayedPage();
		}
	}


}
