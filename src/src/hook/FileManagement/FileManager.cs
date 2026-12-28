using ICSharpCode.SharpZipLib.Core;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using UnityEngine;
using Prime31.MessageKit;
namespace var_browser
{
	public class FileManager : MonoBehaviour
	{
		public delegate void OnRefresh();

		public static bool debug;

		public static FileManager singleton;

		// P1: 这三个正则原来在 NormalizeCommon 里每次调用都重新构造（每次加载资源都会走这里），
		// 现在缓存成静态实例。
		static readonly Regex s_LatestPrefixRegex = new Regex("^(([^\\.]+\\.[^\\.]+)\\.latest):");
		static readonly Regex s_MinPrefixRegex = new Regex("^(([^\\.]+\\.[^\\.]+)\\.min([0-9]+)):");
		static readonly Regex s_UidPrefixRegex = new Regex("^([^\\.]+\\.[^\\.]+\\.[0-9]+):");
		static readonly Regex s_DotSlashRegex = new Regex("^\\./");


		protected static Dictionary<string, VarPackage> packagesByUid;
		public static Dictionary<string, VarPackage> PackagesByUid
        {
            get
            {
				return packagesByUid;

			}
        }

		protected static Dictionary<string, VarPackage> packagesByPath;
		// 0.18.28: 索引与包内 zip 访问统一用这把锁。后台线程（纹理/AssetBundle 加载）
		// 会读 packagesByUid / packagesByPath / uidToVarFileEntry，主线程扫描在写；
		// 单锁可重入，避免并发读写 Dictionary 导致条目丢失/异常。
		internal static readonly object IndexLock = new object();

		protected static Dictionary<string, VarPackageGroup> packageGroups;
		protected static HashSet<VarFileEntry> allVarFileEntries;
		protected static Dictionary<string, VarFileEntry> uidToVarFileEntry;
		protected static Dictionary<string, VarFileEntry> pathToVarFileEntry;
		protected static OnRefresh onRefreshHandlers;
		protected static HashSet<string> restrictedReadPaths;

		protected static HashSet<string> secureReadPaths;

		protected static HashSet<string> secureInternalWritePaths;

		protected static HashSet<string> securePluginWritePaths;

		protected static HashSet<string> pluginWritePathsThatDoNotNeedConfirm;

		public Transform userConfirmContainer;

		public Transform userConfirmPrefab;

		public Transform userConfirmPluginActionPrefab;

		protected static Dictionary<string, string> pluginHashToPluginPath;

		//protected AsyncFlag userConfirmFlag;

		//protected static HashSet<string> userConfirmedPlugins;

		//protected static HashSet<string> userDeniedPlugins;

		protected static LinkedList<string> loadDirStack;
		public static DateTime lastPackageRefreshTime
		{
			get;
			protected set;
		}

		public static string CurrentLoadDir
		{
			get
			{
				if (loadDirStack != null && loadDirStack.Count > 0)
				{
					return loadDirStack.Last.Value;
				}
				return null;
			}
		}

		public static string CurrentPackageUid
		{
			get
			{
				string currentLoadDir = CurrentLoadDir;
				if (currentLoadDir != null)
				{
					VarDirectoryEntry varDirectoryEntry = GetVarDirectoryEntry(currentLoadDir);
					if (varDirectoryEntry != null)
					{
						return varDirectoryEntry.Package.Uid;
					}
				}
				return null;
			}
		}

		public static string TopLoadDir
		{
			get
			{
				if (loadDirStack != null && loadDirStack.Count > 0)
				{
					return loadDirStack.First.Value;
				}
				return null;
			}
		}

		public static string TopPackageUid
		{
			get
			{
				string topLoadDir = TopLoadDir;
				if (topLoadDir != null)
				{
					VarDirectoryEntry varDirectoryEntry = GetVarDirectoryEntry(topLoadDir);
					if (varDirectoryEntry != null)
					{
						return varDirectoryEntry.Package.Uid;
					}
				}
				return null;
			}
		}

		public static string CurrentSaveDir
		{
			get;
			protected set;
		}

		protected static string packagePathToUid(string vpath)
		{
			string input = vpath.Replace('\\', '/');
			input = Regex.Replace(input, "\\.(var|zip)$", string.Empty);
			return Regex.Replace(input, ".*/", string.Empty);
		}

		protected static VarPackage RegisterPackage(string vpath,bool clean=false)
		{
			lock (IndexLock) { return RegisterPackageLocked(vpath, clean); }
		}
		static VarPackage RegisterPackageLocked(string vpath,bool clean=false)
		{
			s_ContentVersion++;
            if (debug)
            {
				LogUtil.Log("RegisterPackage " + vpath);
			}
			string text = packagePathToUid(vpath).Trim();
			string[] array = text.Split('.');

			bool isDuplicated = false;
			if (array.Length == 3)
			{
				string text2 = array[0];
				string text3 = array[1];
				string shortName = text2 + "." + text3;
				string s = array[2];
				try
				{
					int version = int.Parse(s);
					if (!packagesByUid.ContainsKey(text))
					{
						VarPackageGroup value;
						if (!packageGroups.TryGetValue(shortName, out value))
						{
							value = new VarPackageGroup(shortName);
							packageGroups.Add(shortName, value);
						}
						VarPackage varPackage = new VarPackage(text, vpath, value, text2, text3, version);
						packagesByUid.Add(text, varPackage);

						packagesByPath.Add(varPackage.Path, varPackage);
						value.AddPackage(varPackage);

						//var包disable，就是在同路径下新建一个disable的文件
						if (varPackage.Enabled)
						{
							//C: 缓存命中的包还没建条目，不登记；查找时按包前缀直接解析
							if (varPackage.EntriesMaterialized && varPackage.FileEntries != null)
							{
								foreach (VarFileEntry fileEntry in varPackage.FileEntries)
								{
									allVarFileEntries.Add(fileEntry);
									uidToVarFileEntry.Add(fileEntry.Uid, fileEntry);
									pathToVarFileEntry.Add(fileEntry.Path, fileEntry);
								}
							}
						}
						return varPackage;
					}
					isDuplicated = true;
					LogUtil.LogError("Duplicate package uid " + text + ". Cannot register");
				}
				catch (Exception)
				{
					LogUtil.LogError("VAR file " + vpath + " does not use integer version field in name <creator>.<name>.<version>");
				}
			}
			else
			{
				LogUtil.LogError("VAR file " + vpath + " is not named with convention <creator>.<name>.<version>");
			}

            //到这里说明不合法
            if (clean)
            {
                if (isDuplicated)
                {
					RemoveToInvalid(vpath, "Duplicated");
				}
				else
					RemoveToInvalid(vpath,"InvalidName");
			}
            return null;
        }
		static void RemoveToInvalid(string vpath,string subPath=null)
        {
			if (!Directory.Exists("InvalidPackages"))
				Directory.CreateDirectory("InvalidPackages");

            if (!string.IsNullOrEmpty(subPath))
            {
				if (!Directory.Exists("InvalidPackages/"+ subPath))
					Directory.CreateDirectory("InvalidPackages/" + subPath);
			}

			string moveToPath = null;
            if (vpath.StartsWith("AllPackages"))
            {
				moveToPath = "InvalidPackages" + vpath.Substring("AllPackages".Length);
				if (!string.IsNullOrEmpty(subPath))
                {
					moveToPath = "InvalidPackages/"+subPath+"/" + vpath.Substring("AllPackages".Length);
				}
			}
			else if (vpath.StartsWith("AddonPackages"))
            {
				moveToPath = "InvalidPackages" + vpath.Substring("AddonPackages".Length);
				if (!string.IsNullOrEmpty(subPath))
				{
					moveToPath = "InvalidPackages/" + subPath + "/" + vpath.Substring("AddonPackages".Length);
				}
			}
			//UnityEngine.Debug.Log(moveToPath);
			string dir = Path.GetDirectoryName(moveToPath);
			if(!Directory.Exists(dir))
            {
				Directory.CreateDirectory(dir);
            }
			while (File.Exists(moveToPath))
			{
				moveToPath += "(clone)";
			}
			try
			{
				File.Move(vpath, moveToPath);
			}
			catch (Exception ex)
			{
				LogUtil.LogWarning("[var browser] move to invalid failed: " + vpath + " -> " + moveToPath + " : " + ex.Message);
			}
		}

		public static void UnregisterPackage(VarPackage vp)
		{
			lock (IndexLock) { UnregisterPackageLocked(vp); }
		}
		static void UnregisterPackageLocked(VarPackage vp)
		{
			s_ContentVersion++;
			LogUtil.Log("UnregisterPackage " + vp.Path);
			if (vp != null)
			{
				if (vp.Group != null)
				{
					vp.Group.RemovePackage(vp);
				}
				packagesByUid.Remove(vp.Uid);
				packagesByPath.Remove(vp.Path);
                if (vp.EntriesMaterialized && vp.FileEntries != null)
                {
					foreach (VarFileEntry fileEntry in vp.FileEntries)
					{
						allVarFileEntries.Remove(fileEntry);
						uidToVarFileEntry.Remove(fileEntry.Uid);
						pathToVarFileEntry.Remove(fileEntry.Path);
					}
				}
				//清理旧条目: 即使条目没被登记进全局索引（惰性包），
				//也按 "uid:/" 前缀扫一遍，避免残留的幽灵条目把已不存在的包留在列表里
				if (pathToVarFileEntry != null && pathToVarFileEntry.Count > 0)
				{
					string prefix = vp.Uid + ":/";
					List<string> ghosts = null;
					foreach (KeyValuePair<string, VarFileEntry> item in pathToVarFileEntry)
					{
						if (item.Key.StartsWith(prefix))
						{
							if (ghosts == null) ghosts = new List<string>();
							ghosts.Add(item.Key);
						}
					}
					if (ghosts != null)
					{
						foreach (string ghost in ghosts)
						{
							VarFileEntry entry;
							if (pathToVarFileEntry.TryGetValue(ghost, out entry))
							{
								pathToVarFileEntry.Remove(ghost);
								if (entry != null) uidToVarFileEntry.Remove(entry.Uid);
							}
						}
					}
				}
				vp.Dispose();
			}
		}

		/// <summary>
		/// Fix 2: 列表可见性不再依赖扫描时写下的 isNewestEnabledVersion 标志。
		/// 那个标志只在 VarPackageGroup 重建版本列表时更新，包刚被移动/替换时还是旧值，
		/// 表现就是刚加载的场景在列表里「消失」。这里按组当前的最新启用版本现算。
		/// </summary>
		public static bool IsPackageVisibleForListing(VarPackage vp)
		{
			if (vp == null) return false;
			VarPackageGroup group = vp.Group;
			if (group == null) return true;
			VarPackage newest = group.NewestEnabledPackage;
			if (newest == null) return true;
			return newest.Version == vp.Version;
		}

		public static void RegisterRefreshHandler(OnRefresh refreshHandler)
		{
			onRefreshHandlers = (OnRefresh)Delegate.Combine(onRefreshHandlers, refreshHandler);
		}

		public static void UnregisterRefreshHandler(OnRefresh refreshHandler)
		{
			onRefreshHandlers = (OnRefresh)Delegate.Remove(onRefreshHandlers, refreshHandler);
		}
		//public static void DoFixVarNameLog(string log)
		//{
		//	File.AppendAllText(GlobalInfo.FixVarNamePath, System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " : " + log + "\n");
		//}
		protected static void ClearAll()
		{
			lock (IndexLock) { ClearAllLocked(); }
		}
		static void ClearAllLocked()
		{
			s_ContentVersion++;
			// P0: 先判空再遍历，避免 packagesByUid 为 null 时抛 NullReferenceException
			if (packagesByUid != null)
			{
				foreach (VarPackage value in packagesByUid.Values)
				{
					value.Dispose();
				}
				packagesByUid.Clear();
			}
			if (packagesByPath != null)
			{
				packagesByPath.Clear();
			}
			if (packageGroups != null)
			{
				packageGroups.Clear();
			}
			if (allVarFileEntries != null)
			{
				allVarFileEntries.Clear();
			}
			if (uidToVarFileEntry != null)
			{
				uidToVarFileEntry.Clear();
			}
			if (pathToVarFileEntry != null)
			{
				pathToVarFileEntry.Clear();
			}
		}

		public static void Refresh(bool init = false,bool clean=false,bool removeOldVersion=false,bool skipUncached=false)
		{
			s_ContentVersion++;
#if DEBUG
			string stackTrace = new System.Diagnostics.StackTrace().ToString();
			LogUtil.LogWarning("Refresh " + stackTrace);
#endif
            //if (debug)
            {
                //v0.18: 这条只是给排查用的，每次刷新都打 Warning 会把日志刷满
                LogUtil.LogVerbose(string.Format("FileManager Refresh({0},{1},{2})",init,clean,removeOldVersion));
			}
			if (packagesByUid == null)
			{
				packagesByUid = new Dictionary<string, VarPackage>();
			}
			if (packagesByPath == null)
			{
				packagesByPath = new Dictionary<string, VarPackage>();
			}
			if (packageGroups == null)
			{
				packageGroups = new Dictionary<string, VarPackageGroup>();
			}
			if (allVarFileEntries == null)
			{
				allVarFileEntries = new HashSet<VarFileEntry>();
			}
			if (uidToVarFileEntry == null)
			{
				uidToVarFileEntry = new Dictionary<string, VarFileEntry>();
			}
			if (pathToVarFileEntry == null)
			{
				pathToVarFileEntry = new Dictionary<string, VarFileEntry>();
			}

			bool flag = false;
			try
			{
                // P2: 缓存目录带 schema 版本号，见 CachePaths
                CachePaths.EnsurePackageCacheDir();
				if (!Directory.Exists("AddonPackages"))
				{
					CreateDirectory("AddonPackages");
				}
				if (!Directory.Exists("AllPackages"))
				{
					CreateDirectory("AllPackages");
				}
				if (Directory.Exists("AllPackages"))
				{
                    string[] addonVarPaths = Directory.GetFiles("AddonPackages", "*.var", SearchOption.AllDirectories);
                    string[] allVarPaths = Directory.GetFiles("AllPackages", "*.var", SearchOption.AllDirectories);
                    string[] varPaths = new string[addonVarPaths.Length + allVarPaths.Length];
                    Array.Copy(addonVarPaths, 0, varPaths, 0, addonVarPaths.Length);
                    Array.Copy(allVarPaths, 0, varPaths, addonVarPaths.Length, allVarPaths.Length);

                    HashSet<string> hashSet = new HashSet<string>();
					HashSet<string> addSet = new HashSet<string>();
					if (varPaths != null)
					{
						string[] _varPaths = varPaths;
						foreach (string _varPath in _varPaths)
						{
							string varPath = CleanFilePath(_varPath);
							hashSet.Add(varPath);

							VarPackage value2;
							if (packagesByPath.TryGetValue(varPath, out value2))
							{
							}
							else
							{
								//没有，登记一下
								addSet.Add(varPath);
							}
						}
					}

					HashSet<VarPackage> removeSet = new HashSet<VarPackage>();
					foreach (VarPackage value3 in packagesByUid.Values)
					{
						if (!hashSet.Contains(value3.Path))
						{
							removeSet.Add(value3);
						}
					}
                    HashSet<string> oldVersion = new HashSet<string>();
                    if (removeOldVersion)
                    {
						HashSet<string> referenced = GetReferencedPackage();
						foreach (var item in packageGroups)
                        {
                            var group = item.Value;
                            foreach (var item2 in group.Packages)
                            {
                                if (item2.Version != group.NewestVersion)
                                {
                                    if (!referenced.Contains(item2.Uid))
                                    {
										removeSet.Add(item2);
										oldVersion.Add(item2.Path);
									}
                                    else
                                    {
#if DEBUG
										LogUtil.Log("keep old version:" + item2.Uid);
#endif
									}
                                }
                            }
                        }
                    }

                    foreach (VarPackage item2 in removeSet)
                    {
                        UnregisterPackage(item2);
                        flag = true;
                    }
                    foreach (string item3 in addSet)
                    {
                        string addUid = packagePathToUid(item3).Trim();
                        VarPackage stale;
                        if (packagesByUid.TryGetValue(addUid, out stale) && stale != null)
                        {
                            // 0.18.27: 同 uid 重复包不再无条件“注销旧的、注册新的”。
                            // 0.18.28: 但也不能永远保留先注册的那份——先注册的可能是 AllPackages 的旧包。
                            // 按 AutoInstall > AddonPackages > 外观 > 插件 > 姿势 > 资产 > mtime 选一份，
                            // 只有新路径优先级更高（或旧文件已不存在）才替换，否则跳过。
                            bool staleExists = false;
                            try { staleExists = File.Exists(stale.Path); } catch { }
                            int oldScore = DuplicatePackagePriority(stale.Path, addUid);
                            int newScore = DuplicatePackagePriority(item3, addUid);
                            bool preferNew;
                            if (!staleExists)
                            {
                                preferNew = true;
                            }
                            else if (newScore != oldScore)
                            {
                                preferNew = newScore > oldScore;
                            }
                            else
                            {
                                long oldTime = 0;
                                long newTime = 0;
                                try { oldTime = File.GetLastWriteTimeUtc(stale.Path).Ticks; } catch { }
                                try { newTime = File.GetLastWriteTimeUtc(item3).Ticks; } catch { }
                                preferNew = newTime > oldTime;
                            }
                            if (!preferNew)
                            {
                                LogUtil.LogWarning("[var browser] duplicate package uid " + addUid + ", keeping " + stale.Path + ", ignoring " + item3);
                                continue;
                            }
                            LogUtil.Log("[var browser] duplicate package uid " + addUid + ", prefer " + item3 + " over " + stale.Path);
                            UnregisterPackage(stale);
                            flag = true;
                        }
                        RegisterPackage(item3, clean);
                        flag = true;
                    }
                    // 0.18.30: 移除后该 uid 已经不在任何扫描根里（不是卸载/移动）才清它自己的缓存。
                    // 用注册后的 packagesByUid 判断：AddonPackages ↔ AllPackages 移动、同 uid 换路径都会重新注册，不清。
                    if (removeSet.Count > 0)
                    {
                        try
                        {
                            List<VarPackage> cacheCleanup = new List<VarPackage>();
                            foreach (VarPackage removedPkg in removeSet)
                            {
                                if (removedPkg == null) continue;
                                VarPackage stillRegistered;
                                if (packagesByUid.TryGetValue(removedPkg.Uid, out stillRegistered) && stillRegistered != null) continue;
                                cacheCleanup.Add(removedPkg);
                            }
                            PackageCacheCleaner.EnqueueRange(cacheCleanup);
                        }
                        catch (Exception ex)
                        {
                            LogUtil.LogWarning("[var browser] cache cleanup enqueue failed: " + ex.Message);
                        }
                    }
                    if (removeOldVersion)
                    {
                        //移除旧版本
                        foreach (var item in oldVersion)
                        {
                            RemoveToInvalid(item, "OldVersion");
                        }
                    }
                }
				if (flag)
				{
					//foreach (VarPackage value4 in packagesByUid.Values)
					//{
					//	UnityEngine.Profiling.Profiler.BeginSample("VarPackage LoadMetaData");
					//	//value4.LoadMetaData();
					//	UnityEngine.Profiling.Profiler.EndSample();
					//}
					//foreach (VarPackageGroup value5 in packageGroups.Values)
					//{
					//	UnityEngine.Profiling.Profiler.BeginSample("VarPackageGroup Init");
					//	value5.Init();
					//	UnityEngine.Profiling.Profiler.EndSample();
					//}
				}
                if (init)
                    FileManager.singleton.StartScan(init,flag, clean, true, skipUncached);
                else
                    FileManager.singleton.StartScan(init,flag, clean, false, skipUncached);

            }
            catch (Exception arg)
			{
				LogUtil.LogError("Exception during package refresh " + arg);
			}
			//v0.18.7: 时间戳挪到扫描真正结束再写（StartScanCo 末尾）。
			//写在扫描开始前，列表可能在「旧包已注销、新包未注册」的中间态重建并缓存下来。

			// 0.18.27: 数量统一由 StartScanCo 扫描完成后重算，这里不再按旧索引算，
			// 否则每次 Refresh 都会先显示一次中间值（93 跳 100）。
		}
		public static int s_InstalledCount=0;

		// 0.18.28: FindVarFilesRegex 的目录/通配符查询结果缓存。
		// 每次打开服装/场景列表都要遍历十几万条目；缓存后同一列表重复打开直接取。
		static Dictionary<string, List<FileEntry>> s_FindCache = new Dictionary<string, List<FileEntry>>();
		static int s_FindCacheVersion = -1;
		static int s_ContentVersion = 0;

		// 0.18.27: 统一重算安装包数量。扫描是协程，只在 Refresh 同步段算一次会显示中间值。
		public static void RecalculateInstalledCount()
		{
			// 0.18.27: 直接按文件系统统计 AddonPackages 下的 .var 数量，
			// 不再遍历 packagesByUid —— 扫描协程进行中时那个字典会变，数字就会来回跳。
			int count = 0;
			try
			{
				if (Directory.Exists("AddonPackages"))
				{
					count = Directory.GetFiles("AddonPackages", "*.var", SearchOption.AllDirectories).Length;
				}
			}
			catch
			{
			}
			s_InstalledCount = count;
		}

		// 0.18.28: 包安装/卸载移动后，packagesByPath 的 key 要跟着换，
		// 否则 GetPackage(path) 查不到新路径，卸载/加载前会误判。
		public static void ReindexPackagePath(string oldPath, VarPackage pkg)
		{
			s_ContentVersion++;
			if (pkg == null || packagesByPath == null) return;
			try
			{
				if (!string.IsNullOrEmpty(oldPath)) packagesByPath.Remove(oldPath);
				packagesByPath[pkg.Path] = pkg;
			}
			catch (Exception ex)
			{
				LogUtil.LogWarning("[var browser] ReindexPackagePath failed: " + ex.Message);
			}
		}

		// 0.18.28: 重复 uid 时选哪一份：AutoInstall > AddonPackages > 外观 > 插件 > 姿势 > 资产，平局看 mtime。
		static int DuplicatePackagePriority(string path, string uid)
		{
			int score = 0;
			try
			{
				if (FileEntry.AutoInstallLookup != null && FileEntry.AutoInstallLookup.Contains(uid)) score += 1000;
			}
			catch
			{
			}
			if (path.StartsWith("AddonPackages/")) score += 500;
			string[] cats = new string[] { "外观", "插件", "姿势", "资产" };
			int[] weights = new int[] { 100, 80, 60, 40 };
			for (int i = 0; i < cats.Length; i++)
			{
				if (path.IndexOf("/" + cats[i] + "/", StringComparison.Ordinal) >= 0) score += weights[i];
			}
			return score;
		}

		static void ScanAndRegister(VarPackage varPackage, bool skipUncached = false)
		{
			lock (IndexLock) { ScanAndRegisterLocked(varPackage, skipUncached); }
		}
		static void ScanAndRegisterLocked(VarPackage varPackage, bool skipUncached = false)
		{
			varPackage.Scan(skipUncached);
            
			if (varPackage.invalid)
            {
				//最后移除
			}
			//else if (varPackage.fixUid)
			//{
			//	//UnityEngine.Debug.Log("need fix name1:" + varPackage.Path);
			//	string dir = Path.GetDirectoryName(varPackage.Path);
			//	string targetPath = dir + "/" + varPackage.Uid + ".var";
			//	//UnityEngine.Debug.Log("need fix name2:" + targetPath);
   //             if (!File.Exists(targetPath))
   //             {
   //                 //File.Move(varPackage.Path, targetPath);
   //                 DoFixVarNameLog("move "+varPackage.Path + " -> " + targetPath);
   //             }
   //             else
			//	{
			//		//RemoveToInvalid(varPackage.Path);
   //                 DoFixVarNameLog("remove "+varPackage.Path);
			//	}
			//}
			else
				RegisterFileEntry(varPackage);
		}

		static void RegisterFileEntry(VarPackage varPackage)
		{
			//C: 缓存命中的包还没建条目，先不登记全局索引
			if (!varPackage.EntriesMaterialized) return;
			foreach (VarFileEntry fileEntry in varPackage.FileEntries)
			{
				if (!allVarFileEntries.Contains(fileEntry))
					allVarFileEntries.Add(fileEntry);
				if (!uidToVarFileEntry.ContainsKey(fileEntry.Uid))
					uidToVarFileEntry.Add(fileEntry.Uid, fileEntry);
				if (!pathToVarFileEntry.ContainsKey(fileEntry.Path))
					pathToVarFileEntry.Add(fileEntry.Path, fileEntry);
			}
		}
		//0.18.20: 惰性包被真正物化后，把条目补登记进全局索引。
		//原来只有 RegisterFileEntry（注册时）会登记，而惰性包注册时条目还没建，
		//于是第一次物化之后这些条目既不在 allVarFileEntries 里、又因为 EntriesMaterialized=true
		//被 FindVarFilesRegex 跳过——表现就是「刚加载的场景从列表里消失，刷新后才回来」。
		internal static void RegisterMaterializedEntries(VarPackage varPackage)
		{
			if (varPackage == null || !varPackage.EntriesMaterialized) return;
			foreach (VarFileEntry fileEntry in varPackage.FileEntries)
			{
				if (allVarFileEntries != null && !allVarFileEntries.Contains(fileEntry)) allVarFileEntries.Add(fileEntry);
				if (uidToVarFileEntry != null && !uidToVarFileEntry.ContainsKey(fileEntry.Uid)) uidToVarFileEntry.Add(fileEntry.Uid, fileEntry);
				if (pathToVarFileEntry != null && !pathToVarFileEntry.ContainsKey(fileEntry.Path)) pathToVarFileEntry.Add(fileEntry.Path, fileEntry);
			}
		}
		Coroutine m_StartScanCo = null;
		IEnumerator StartScanCo(bool init,bool flag, bool clean, bool runCo, bool skipUncached = false)
        {
			List<VarPackage> invalid = new List<VarPackage>();
			long scanStartedAt = System.Diagnostics.Stopwatch.GetTimestamp();
			if (runCo)
			{
				if (m_Co != null)
				{
					StopCoroutine(m_Co);
					m_Co = null;
				}
				// v0.18.4: 启动第一批扫描时，每帧允许花 250ms 计算。
				// 依据：全部 2718 个包的 zip 枚举实测只要 1.3 秒，
				// 之前的 100 秒不是算得慢，而是每 20 个包 yield 一次，
				// 而 VaM 启动阶段一个渲染帧要好几百毫秒。
				// 冷缓存（没有 bytes2）时整盘都要读，注定是长任务，直接按大预算跑；
				// 温缓存手动刷新才用 4ms，保证界面不卡。
				// v0.18.5: 首次冷启动一次做完，中途不让帧。
				// 实测：ScanVarPackage 计算量只有 3~5 秒（2718 个包、13 万条目），
				// 但启动阶段 VaM 一个渲染帧要 1~2 秒，只要 yield 一次就要多等一整帧，
				// 于是 3 秒的活被拖成 16 秒。让帧在这里没有收益，只是把时间挪到等待上。
				bool blockingColdScan = init && !VarPackageMgr.singleton.existCache;
				double frameBudgetMs = blockingColdScan ? double.MaxValue : (init ? 250.0 : 4.0);
				int packagesPerFrame = blockingColdScan ? int.MaxValue : (init ? 500 : 20);
				m_Co = StartCoroutine(ScanVarPackage(clean,invalid, skipUncached, frameBudgetMs, packagesPerFrame));
				yield return m_Co;
			}
            else
            {

				foreach (var item in packagesByUid)
				{
					ScanAndRegister(item.Value, skipUncached);
					if (item.Value.invalid)
					{
						invalid.Add(item.Value);
					}
				}
				
			}
			if (clean)
			{
				foreach (var item in invalid)
				{
					string path = item.Path;
					PackageCacheCleaner.Enqueue(item);
					UnregisterPackage(item);
					RemoveToInvalid(path, "InvalidZip");
				}
			}
            if (init)
            {
				//init的时候，必须要刷新
                if (onRefreshHandlers != null)
                    onRefreshHandlers();
            }
            else
            {
                if (flag && onRefreshHandlers != null)
                    onRefreshHandlers();
            }
			//v0.18: 扫描结束时把攒下的 per-package 缓存一次写完
			VarPackage.FlushPendingCacheWrites();
			//v0.17: 扫描结束就把标签频次落盘，避免异常退出丢掉这一次的统计
			TagRegistry.Save();
			{
				double scanSeconds = (System.Diagnostics.Stopwatch.GetTimestamp() - scanStartedAt) / (double)System.Diagnostics.Stopwatch.Frequency;
				int scannedCount = packagesByUid != null ? packagesByUid.Count : 0;
				LogUtil.Log("[var browser] package scan finished: " + scannedCount + " packages in " + scanSeconds.ToString("0.00") + "s");
			}
			//v0.18.7: 扫描（含注册）全部完成后才允许列表看到新的刷新时间。
			lastPackageRefreshTime = DateTime.Now;
			// 0.18.27: 扫描完成后再算一次安装包数量，避免显示扫描中间值
			RecalculateInstalledCount();
			//不管有没有变化都刷新一下，因为可能文件没有移动，只是favorite或者autoinstall状态变了
			MessageKit.post(MessageDef.FileManagerRefresh);
		}
		public void StartScan(bool init,bool flag,bool clean,bool runCo, bool skipUncached = false)
		{
			if (m_StartScanCo != null)
			{
				StopCoroutine(m_StartScanCo);
				m_StartScanCo = null;
			}
			m_StartScanCo = StartCoroutine(StartScanCo(init,flag, clean, runCo, skipUncached));
		}
		Coroutine m_Co = null;
		// P1: 用 Stopwatch 而不是 Time.realtimeSinceStartup 做帧内预算判断，
		// 后者是 float，游戏连续运行久了精度会掉到 10ms 量级。
		static double ElapsedMs(long sinceTimestamp)
		{
			long delta = System.Diagnostics.Stopwatch.GetTimestamp() - sinceTimestamp;
			return delta * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
		}

		// P1: 扫描进度节流。进度条不需要每个包都刷新，按 2% 或 0.25 秒的粒度发消息即可。
		void ScanPostProgress(ref int lastIdx, ref float lastTime, int idx, int allCount, bool finished)
		{
			int postStep = allCount / 50;
			if (postStep < 1) postStep = 1;
			bool post = lastIdx < 0 || finished || (idx - lastIdx) >= postStep;
			if (!post)
			{
				float now = Time.realtimeSinceStartup;
				if (lastTime < 0f || (now - lastTime) >= 0.25f)
				{
					post = true;
				}
			}
			if (!post) return;
			MessageKit<string>.post(MessageDef.UpdateLoading, idx.ToString() + "/" + allCount);
			lastIdx = idx;
			lastTime = Time.realtimeSinceStartup;
		}

		IEnumerator ScanVarPackage(bool clean, List<VarPackage> invalid, bool skipUncached, double frameBudgetMs, int packagesPerFrame)
		{
			int cnt = 0;
			int allCount = packagesByUid.Count;
			int idx = 0;
			int skipped = 0;
			List<string> list = new List<string>();
			foreach (var item in packagesByUid)
			{
				list.Add(item.Key);
			}
			int step = packagesPerFrame;
            if (VarPackageMgr.singleton.existCache && step < 200)
            {
				step = 200;
            }
			int frameYields = 0;
			// P1: 进度广播节流 + 每帧时间预算分片
			int lastPostedIdx = -1;
			float lastPostTime = -1f;
			long frameStart = System.Diagnostics.Stopwatch.GetTimestamp();
			for (int i = 0; i < list.Count; i++)
            {
				string uid = list[i];
                if (packagesByUid.ContainsKey(uid))
                {
					var pkg = packagesByUid[uid];
					// P1: 原来只按包数分片，遇到大包/冷缓存仍会一帧里连续读几百毫秒；
					// 现在再加一条时间预算：本帧已经花了 4ms 就让出。
					if (cnt > step || ElapsedMs(frameStart) > frameBudgetMs)
					{
						yield return null;
						frameYields++;
						cnt = 0;
						frameStart = System.Diagnostics.Stopwatch.GetTimestamp();
					}
					ScanAndRegister(pkg, skipUncached);
					if (pkg.invalid)
					{
						invalid.Add(pkg);
					}
					else if (pkg.SkippedUncached)
					{
						skipped++;
					}
				}
				idx++;
				// P1: 原来每扫一个包就拼一次字符串并广播一次，2000 包就是 2000 次分配 + 事件派发
				ScanPostProgress(ref lastPostedIdx, ref lastPostTime, idx, allCount, i + 1 == list.Count);

				cnt++;
			}
			LogUtil.LogVerbose("[var browser] scan pacing: " + frameYields + " frame yields, budget "
				+ frameBudgetMs.ToString("0") + "ms, " + step + " packages/frame max");
			// P1: 快速启动模式下把跳过的包数告诉用户，避免以为包丢了
			if (skipped > 0)
			{
				MessageKit<string>.post(MessageDef.UpdateLoading, allCount.ToString() + "/" + allCount + "（" + skipped + " 个包待扫描，点刷新可补全）");
			}
		}

		public List<string> GetAllVars()
        {
            List<string> ret = new List<string>();
            foreach (VarPackage value4 in packagesByUid.Values)
            {
                ret.Add(value4.Path);
            }
            return ret;
        }
		//在移除老包的时候，查看所有的包引用的情况，带版本号的包需要特别记录一下，这部分包就算是老版本，也不能删掉
		public static HashSet<string> GetReferencedPackage()
        {
			HashSet<string> hashSet = new HashSet<string>();
			foreach (var item in packagesByUid)
			{
				var var = item.Value;
				if (var.RecursivePackageDependencies != null)
				{
					foreach (var key in var.RecursivePackageDependencies)
					{
                        if (!key.EndsWith(".latest"))
                        {
							hashSet.Add(key);
						}
					}
				}
			}
			return hashSet;
		}

		public List<string> GetMissingDependenciesNames()
		{
			HashSet<string> hashSet = new HashSet<string>();

			foreach (var item in packagesByUid)
			{
				var var = item.Value;
                if (var.RecursivePackageDependencies != null)
                {
					foreach (var key in var.RecursivePackageDependencies)
					{
						VarPackage package = FileManager.GetPackage(key);
						if (package == null)
						{
							hashSet.Add(key);
						}
					}
				}
			}
		LogUtil.Log("GetMissingDependenciesNames " + hashSet.Count);
		return hashSet.ToList();
	}

		// ====================== 0.20: 清理 / 卸载预演（主窗口确认用，只读） ======================

		/// <summary>快照当前已注册的包（用于缓存体检等只读统计）。</summary>
		public static List<VarPackage> SnapshotPackages()
		{
			List<VarPackage> list = new List<VarPackage>();
			try
			{
				lock (IndexLock)
				{
					if (packagesByUid != null)
					{
						foreach (var kv in packagesByUid)
						{
							if (kv.Value != null) list.Add(kv.Value);
						}
					}
				}
			}
			catch
			{
			}
			return list;
		}

		/// <summary>
		/// 清理旧版本预演：与 Refresh(removeOldVersion=true) 使用同一判断——版本不是该组最新、且没有被其它包引用。
		/// keptReferenced = 因为是旧版本但被引用而保留的数量。
		/// </summary>
		public static List<VarPackage> GetOldVersionCleanupPreview(out int keptReferenced)
		{
			keptReferenced = 0;
			List<VarPackage> list = new List<VarPackage>();
			try
			{
				HashSet<string> referenced = GetReferencedPackage();
				lock (IndexLock)
				{
					if (packageGroups != null)
					{
						foreach (var kv in packageGroups)
						{
							VarPackageGroup group = kv.Value;
							if (group == null || group.Packages == null) continue;
							for (int i = 0; i < group.Packages.Count; i++)
							{
								VarPackage p = group.Packages[i];
								if (p == null) continue;
								if (p.Version != group.NewestVersion)
								{
									if (!referenced.Contains(p.Uid)) list.Add(p);
									else keptReferenced++;
								}
							}
						}
					}
				}
			}
			catch (Exception ex)
			{
				LogUtil.LogWarning("[var browser] old version preview failed: " + ex.Message);
			}
			return list;
		}

		public sealed class CleanInvalidPreview
		{
			public int InvalidNameCount;
			public long InvalidNameBytes;
			public int DuplicateGroups;
			public int DuplicateExcessCount;
			public long DuplicateExcessBytes;
		}

		/// <summary>
		/// 清理无效包预演：扫描 AllPackages / AddonPackages 下的 *.var，统计
		/// 1) 文件名不符合 &lt;creator&gt;.&lt;name&gt;.&lt;version&gt;.var（会被移到 InvalidPackages/InvalidName）；
		/// 2) 同一 uid 多份（多出来的会被移到 InvalidPackages/Duplicated，保留优先级最高的一份）。
		/// 只是估算，不动任何文件；真正执行仍走 Refresh(clean=true) 的既有流程。
		/// </summary>
		public static CleanInvalidPreview GetCleanInvalidPreview()
		{
			CleanInvalidPreview r = new CleanInvalidPreview();
			try
			{
				List<string> files = new List<string>();
				foreach (string f in Directory.GetFiles("AllPackages", "*.var", SearchOption.AllDirectories))
				{
					files.Add(f.Replace('\\', '/'));
				}
				foreach (string f in Directory.GetFiles("AddonPackages", "*.var", SearchOption.AllDirectories))
				{
					files.Add(f.Replace('\\', '/'));
				}
				Dictionary<string, List<string>> byUid = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
				for (int i = 0; i < files.Count; i++)
				{
					string p = files[i];
					string uid = packagePathToUid(p).Trim();
					string[] parts = uid.Split('.');
					bool valid = parts.Length == 3;
					int ver;
					if (valid && !int.TryParse(parts[2], out ver)) valid = false;
					if (!valid)
					{
						long len = 0;
						try { len = new FileInfo(p).Length; } catch { }
						r.InvalidNameCount++;
						r.InvalidNameBytes += len;
						continue;
					}
					List<string> l;
					if (!byUid.TryGetValue(uid, out l))
					{
						l = new List<string>();
						byUid[uid] = l;
					}
					l.Add(p);
				}
				foreach (var kv in byUid)
				{
					List<string> l = kv.Value;
					if (l.Count <= 1) continue;
					r.DuplicateGroups++;
					// 与扫描时一致：保留优先级最高（AutoInstall > AddonPackages > 分类 > mtime 新）的一份
					int keep = 0;
					int bestScore = DuplicatePackagePriority(l[0], kv.Key);
					long bestTime = 0;
					try { bestTime = File.GetLastWriteTimeUtc(l[0]).Ticks; } catch { }
					for (int i = 1; i < l.Count; i++)
					{
						int s = DuplicatePackagePriority(l[i], kv.Key);
						long t = 0;
						try { t = File.GetLastWriteTimeUtc(l[i]).Ticks; } catch { }
						if (s > bestScore || (s == bestScore && t > bestTime))
						{
							keep = i;
							bestScore = s;
							bestTime = t;
						}
					}
					for (int i = 0; i < l.Count; i++)
					{
						if (i == keep) continue;
						long len = 0;
						try { len = new FileInfo(l[i]).Length; } catch { }
						r.DuplicateExcessCount++;
						r.DuplicateExcessBytes += len;
					}
				}
			}
			catch (Exception ex)
			{
				LogUtil.LogWarning("[var browser] clean invalid preview failed: " + ex.Message);
			}
			return r;
		}

		/// <summary>
		/// 全部卸载预演：与 UninstallAllRoutine 一致——AddonPackages 下除 AutoInstall 以外的 *.var
		/// 会被移回 AllPackages（目标已存在同名文件的跳过）。返回待移动的相对路径列表。
		/// </summary>
		public static List<string> GetUninstallAllPreview(out int keptAuto)
		{
			keptAuto = 0;
			List<string> files = new List<string>();
			try
			{
				HashSet<string> auto = FileEntry.AutoInstallLookup != null
					? new HashSet<string>(FileEntry.AutoInstallLookup)
					: new HashSet<string>();
				string[] paths = Directory.GetFiles("AddonPackages", "*.var", SearchOption.AllDirectories);
				for (int i = 0; i < paths.Length; i++)
				{
					string item = paths[i];
					string name = Path.GetFileNameWithoutExtension(item);
					if (auto.Contains(name)) { keptAuto++; continue; }
					string targetPath = "AllPackages" + item.Substring("AddonPackages".Length);
					if (File.Exists(targetPath)) continue;
					files.Add(item);
				}
			}
			catch (Exception ex)
			{
				LogUtil.LogWarning("[var browser] uninstall all preview failed: " + ex.Message);
			}
			return files;
		}

		/// <summary>包文件字节数（取包索引里的 PackageSize；拿不到就查磁盘，失败返回 0）。</summary>
		public static long PackageFileBytes(VarPackage pkg)
		{
			if (pkg == null) return 0;
			try
			{
				if (pkg.Size > 0) return pkg.Size;
			}
			catch
			{
			}
			try
			{
				return new FileInfo(pkg.Path).Length;
			}
			catch
			{
				return 0;
			}
		}


		public static void RegisterRestrictedReadPath(string path)
		{
			if (restrictedReadPaths == null)
			{
				restrictedReadPaths = new HashSet<string>();
			}
			restrictedReadPaths.Add(Path.GetFullPath(path));
		}

		public static void RegisterSecureReadPath(string path)
		{
			if (secureReadPaths == null)
			{
				secureReadPaths = new HashSet<string>();
			}
			secureReadPaths.Add(Path.GetFullPath(path));
		}

		public static void ClearSecureReadPaths()
		{
			if (secureReadPaths == null)
			{
				secureReadPaths = new HashSet<string>();
			}
			else
			{
				secureReadPaths.Clear();
			}
		}

		public static bool IsSecureReadPath(string path)
		{
			return true;
		}

		public static void ClearSecureWritePaths()
		{
			if (secureInternalWritePaths == null)
			{
				secureInternalWritePaths = new HashSet<string>();
			}
			else
			{
				secureInternalWritePaths.Clear();
			}
			if (securePluginWritePaths == null)
			{
				securePluginWritePaths = new HashSet<string>();
			}
			else
			{
				securePluginWritePaths.Clear();
			}
			if (pluginWritePathsThatDoNotNeedConfirm == null)
			{
				pluginWritePathsThatDoNotNeedConfirm = new HashSet<string>();
			}
			else
			{
				pluginWritePathsThatDoNotNeedConfirm.Clear();
			}
		}

		public static void RegisterInternalSecureWritePath(string path)
		{
			if (secureInternalWritePaths == null)
			{
				secureInternalWritePaths = new HashSet<string>();
			}
			secureInternalWritePaths.Add(Path.GetFullPath(path));
		}

		public static void RegisterPluginSecureWritePath(string path, bool doesNotNeedConfirm)
		{
			if (securePluginWritePaths == null)
			{
				securePluginWritePaths = new HashSet<string>();
			}
			if (pluginWritePathsThatDoNotNeedConfirm == null)
			{
				pluginWritePathsThatDoNotNeedConfirm = new HashSet<string>();
			}
			string fullPath = Path.GetFullPath(path);
			securePluginWritePaths.Add(fullPath);
			if (doesNotNeedConfirm)
			{
				pluginWritePathsThatDoNotNeedConfirm.Add(fullPath);
			}
		}

		public static bool IsSecureWritePath(string path)
		{
			//if (secureInternalWritePaths == null)
			//{
			//	secureInternalWritePaths = new HashSet<string>();
			//}
			//string fullPath = GetFullPath(path);
			//bool result = false;
			//foreach (string secureInternalWritePath in secureInternalWritePaths)
			//{
			//	if (fullPath.StartsWith(secureInternalWritePath))
			//	{
			//		return true;
			//	}
			//}
			//return result;
			return true;
		}

		public static bool IsSecurePluginWritePath(string path)
		{
			if (securePluginWritePaths == null)
			{
				securePluginWritePaths = new HashSet<string>();
			}
			string fullPath = GetFullPath(path);
			bool result = false;
			foreach (string securePluginWritePath in securePluginWritePaths)
			{
				if (fullPath.StartsWith(securePluginWritePath))
				{
					return true;
				}
			}
			return result;
		}

		public static bool IsPluginWritePathThatNeedsConfirm(string path)
		{
			if (pluginWritePathsThatDoNotNeedConfirm == null)
			{
				pluginWritePathsThatDoNotNeedConfirm = new HashSet<string>();
			}
			string fullPath = GetFullPath(path);
			bool result = true;
			foreach (string item in pluginWritePathsThatDoNotNeedConfirm)
			{
				if (fullPath.StartsWith(item))
				{
					return false;
				}
			}
			return result;
		}

		public static void RegisterPluginHashToPluginPath(string hash, string path)
		{
			if (pluginHashToPluginPath == null)
			{
				pluginHashToPluginPath = new Dictionary<string, string>();
			}
			pluginHashToPluginPath.Remove(hash);
			pluginHashToPluginPath.Add(hash, path);
		}

		protected static string GetPluginHash()
		{
			StackTrace stackTrace = new StackTrace();
			string result = null;
			for (int i = 0; i < stackTrace.FrameCount; i++)
			{
				StackFrame frame = stackTrace.GetFrame(i);
				MethodBase method = frame.GetMethod();
				AssemblyName name = method.DeclaringType.Assembly.GetName();
				string name2 = name.Name;
				if (name2.StartsWith("MVRPlugin_"))
				{
					result = Regex.Replace(name2, "_[0-9]+$", string.Empty);
					break;
				}
			}
			return result;
		}

		public static void AssertNotCalledFromPlugin()
		{
			string pluginHash = GetPluginHash();
			if (pluginHash != null)
			{
				throw new Exception("Plugin with signature " + pluginHash + " tried to execute forbidden operation");
			}
		}

		public static string GetFullPath(string path)
		{
			string path2 = Regex.Replace(path, "^file:///", string.Empty);
			return Path.GetFullPath(path2);
		}

		public static bool IsPackagePath(string path)
		{
			string input = path.Replace('\\', '/');
			string packageUidOrPath = Regex.Replace(input, ":/.*", string.Empty);
			VarPackage package = GetPackage(packageUidOrPath);
			return package != null;
		}

		public static bool IsSimulatedPackagePath(string path)
		{
			string input = path.Replace('\\', '/');
			string packageUidOrPath = Regex.Replace(input, ":/.*", string.Empty);
			return GetPackage(packageUidOrPath)?.IsSimulated ?? false;
		}

		public static string ConvertSimulatedPackagePathToNormalPath(string path)
		{
			string text = path.Replace('\\', '/');
			if (text.Contains(":/"))
			{
				string packageUidOrPath = Regex.Replace(text, ":/.*", string.Empty);
				VarPackage package = GetPackage(packageUidOrPath);
				if (package != null && package.IsSimulated)
				{
					string str = Regex.Replace(text, ".*:/", string.Empty);
					path = package.Path + "/" + str;
				}
			}
			return path;
		}

		public static string RemovePackageFromPath(string path)
		{
			string input = Regex.Replace(path, ".*:/", string.Empty);
			return Regex.Replace(input, ".*:\\\\", string.Empty);
		}

		public static string NormalizePath(string path)
		{
			string text = path;
			VarFileEntry varFileEntry = GetVarFileEntry(path);
			if (varFileEntry == null)
			{
				string fullPath = GetFullPath(path);
				string oldValue = Path.GetFullPath(".") + "\\";
				string text2 = fullPath.Replace(oldValue, string.Empty);
				if (text2 != fullPath)
				{
					text = text2;
				}
				return text.Replace('\\', '/');
			}
			return varFileEntry.Uid;
		}

		public static string GetDirectoryName(string path, bool returnSlashPath = false)
		{
			VarFileEntry value = null;
			if (uidToVarFileEntry == null || !uidToVarFileEntry.TryGetValue(path, out value))
			{
				TryResolveEntry(CleanFilePath(path), out value);
			}
			string path2 = (value != null) ? value.Path : path.Replace('\\', '/');
			return Path.GetDirectoryName(path2);
		}

		public static string GetSuggestedBrowserDirectoryFromDirectoryPath(string suggestedDir, string currentDir, bool allowPackagePath = true)
		{
			if (currentDir == null || currentDir == string.Empty)
			{
				return suggestedDir;
			}
			string input = suggestedDir.Replace('\\', '/');
			input = Regex.Replace(input, "/$", string.Empty);
			string text = currentDir.Replace('\\', '/');
			VarDirectoryEntry varDirectoryEntry = GetVarDirectoryEntry(text);
			if (varDirectoryEntry != null)
			{
				if (!allowPackagePath)
				{
					return null;
				}
				string text2 = varDirectoryEntry.InternalPath.Replace(input, string.Empty);
				if (varDirectoryEntry.InternalPath != text2)
				{
					//text2 = text2.Replace('/', '\\');
					return varDirectoryEntry.Package.Path + ":/" + input + text2;
				}
			}
			else
			{
				string text3 = text.Replace(input, string.Empty);
				if (text != text3)
				{
					//text3 = text3.Replace('/', '\\');
					return suggestedDir + text3;
				}
			}
			return null;
		}

		public static void SetLoadDir(string dir, bool restrictPath = false)
		{
			if (loadDirStack != null)
			{
				loadDirStack.Clear();
			}
			PushLoadDir(dir, restrictPath);
		}

		public static void PushLoadDir(string dir, bool restrictPath = false)
		{
			string text = dir.Replace('\\', '/');
			if (text != "/")
			{
				text = Regex.Replace(text, "/$", string.Empty);
			}
			if (restrictPath && !IsSecureReadPath(text))
			{
				throw new Exception("Attempted to push load dir for non-secure dir " + text);
			}
			if (loadDirStack == null)
			{
				loadDirStack = new LinkedList<string>();
			}
			loadDirStack.AddLast(text);
		}

		public static string PopLoadDir()
		{
			string result = null;
			if (loadDirStack != null && loadDirStack.Count > 0)
			{
				result = loadDirStack.Last.Value;
				loadDirStack.RemoveLast();
			}
			return result;
		}

		public static void SetLoadDirFromFilePath(string path, bool restrictPath = false)
		{
			if (loadDirStack != null)
			{
				loadDirStack.Clear();
			}
			PushLoadDirFromFilePath(path, restrictPath);
		}

		public static void PushLoadDirFromFilePath(string path, bool restrictPath = false)
		{
			if (restrictPath && !IsSecureReadPath(path))
			{
				throw new Exception("Attempted to set load dir from non-secure path " + path);
			}
			FileEntry fileEntry = GetFileEntry(path);
			string dir;
			if (fileEntry != null)
			{
				if (fileEntry is VarFileEntry)
				{
					dir = Path.GetDirectoryName(fileEntry.Uid);
				}
				else
				{
					dir = Path.GetDirectoryName(fileEntry.Path);
					string oldValue = Path.GetFullPath(".") + "\\";
					dir = dir.Replace(oldValue, string.Empty);
				}
			}
			else
			{
				dir = Path.GetDirectoryName(GetFullPath(path));
				string oldValue2 = Path.GetFullPath(".") + "\\";
				dir = dir.Replace(oldValue2, string.Empty);
			}
			PushLoadDir(dir, restrictPath);
		}

		public static string PackageIDToPackageGroupID(string packageId)
		{
			string input = Regex.Replace(packageId, "\\.[0-9]+$", string.Empty);
			input = Regex.Replace(input, "\\.latest$", string.Empty);
			return Regex.Replace(input, "\\.min[0-9]+$", string.Empty);
		}

		public static string PackageIDToPackageVersion(string packageId)
		{
			Match match = Regex.Match(packageId, "[0-9]+$");
			if (match.Success)
			{
				return match.Value;
			}
			return null;
		}

		public static string NormalizeID(string id)
		{
			if (id.StartsWith("SELF:"))
			{
				string currentPackageUid = CurrentPackageUid;
				if (currentPackageUid != null)
				{
					return id.Replace("SELF:", currentPackageUid + ":");
				}
				return id.Replace("SELF:", string.Empty);
			}
			return NormalizeCommon(id);
		}

		protected static string NormalizeCommon(string path)
		{
			string text = path;
			Match match;
			if ((match = s_LatestPrefixRegex.Match(text)).Success)
			{
				string value = match.Groups[1].Value;
				string value2 = match.Groups[2].Value;
				VarPackageGroup packageGroup = GetPackageGroup(value2);
				if (packageGroup != null)
				{
					VarPackage newestEnabledPackage = packageGroup.NewestEnabledPackage;
					if (newestEnabledPackage != null)
					{
						text = text.Replace(value, newestEnabledPackage.Uid);
					}
				}
			}
			else if ((match = s_MinPrefixRegex.Match(text)).Success)
			{
				string value3 = match.Groups[1].Value;
				string value4 = match.Groups[2].Value;
				int requestVersion = int.Parse(match.Groups[3].Value);
				VarPackageGroup packageGroup2 = GetPackageGroup(value4);
				if (packageGroup2 != null)
				{
					VarPackage closestMatchingPackageVersion = packageGroup2.GetClosestMatchingPackageVersion(requestVersion, true, false);
					if (closestMatchingPackageVersion != null)
					{
						text = text.Replace(value3, closestMatchingPackageVersion.Uid);
					}
				}
			}
			else if ((match = s_UidPrefixRegex.Match(text)).Success)
			{
				string value5 = match.Groups[1].Value;
				VarPackage package = GetPackage(value5);
				if (package == null || !package.Enabled)
				{
					string packageGroupUid = PackageIDToPackageGroupID(value5);
					VarPackageGroup packageGroup3 = GetPackageGroup(packageGroupUid);
					if (packageGroup3 != null)
					{
						package = packageGroup3.NewestEnabledPackage;
						if (package != null)
						{
							text = text.Replace(value5, package.Uid);
						}
					}
				}
			}
			return text;
		}

		public static string NormalizeLoadPath(string path)
		{
			string result = path;
			if (path != null && path != string.Empty && path != "/" && path != "NULL")
			{
				result = path.Replace('\\', '/');
				string currentLoadDir = CurrentLoadDir;
				if (currentLoadDir != null && currentLoadDir != string.Empty)
				{
					if (!result.Contains("/"))
					{
						result = currentLoadDir + "/" + result;
					}
					else if (s_DotSlashRegex.IsMatch(result))
					{
						result = currentLoadDir + "/" + result.Substring(2); // P1: 已确认以 "./" 开头，直接切串，避免替换串里的 $ 被当成组引用
					}
				}
				if (result.StartsWith("SELF:/"))
				{
					string currentPackageUid = CurrentPackageUid;
					result = ((currentPackageUid == null) ? result.Replace("SELF:/", string.Empty) : result.Replace("SELF:/", currentPackageUid + ":/"));
				}
				else
				{
					result = NormalizeCommon(result);
				}
			}
			return result;
		}

		public static void SetSaveDir(string path, bool restrictPath = true)
		{
			if (path == null || path == string.Empty)
			{
				CurrentSaveDir = string.Empty;
				return;
			}
			path = ConvertSimulatedPackagePathToNormalPath(path);
			if (!IsPackagePath(path))
			{
				if (restrictPath && !IsSecureWritePath(path))
				{
					throw new Exception("Attempted to set save dir from non-secure path " + path);
				}
				string fullPath = GetFullPath(path);
				string oldValue = Path.GetFullPath(".") + "\\";
				fullPath = fullPath.Replace(oldValue, string.Empty);
				CurrentSaveDir = fullPath.Replace('\\', '/');
			}
		}

		public static void SetSaveDirFromFilePath(string path, bool restrictPath = true)
		{
			path = ConvertSimulatedPackagePathToNormalPath(path);
			if (!IsPackagePath(path))
			{
				if (restrictPath && !IsSecureWritePath(path))
				{
					throw new Exception("Attempted to set save dir from non-secure path " + path);
				}
				string directoryName = Path.GetDirectoryName(GetFullPath(path));
				string oldValue = Path.GetFullPath(".") + "\\";
				directoryName = directoryName.Replace(oldValue, string.Empty);
				CurrentSaveDir = directoryName.Replace('\\', '/');
			}
		}

		public static void SetNullSaveDir()
		{
			CurrentSaveDir = null;
		}

		public static string NormalizeSavePath(string path)
		{
			string text = path;
			if (path != null && path != string.Empty && path != "/" && path != "NULL")
			{
				string path2 = Regex.Replace(path, "^file:///", string.Empty);
				string fullPath = Path.GetFullPath(path2);
				string oldValue = Path.GetFullPath(".") + "\\";
				string text2 = fullPath.Replace(oldValue, string.Empty);
				if (text2 != fullPath)
				{
					text = text2;
				}
				text = text.Replace('\\', '/');
				string fileName = Path.GetFileName(text2);
				string text3 = Path.GetDirectoryName(text2);
				if (text3 != null)
				{
					text3 = text3.Replace('\\', '/');
				}
				if (CurrentSaveDir == text3)
				{
					text = fileName;
				}
				else if (CurrentSaveDir != null && CurrentSaveDir != string.Empty && Regex.IsMatch(text3, "^" + CurrentSaveDir + "/"))
				{
					text = text3.Replace(CurrentSaveDir, ".") + "/" + fileName;
				}
			}
			return text;
		}

		public static List<VarPackage> GetPackages()
		{
			if (packagesByUid != null)
			{
				return packagesByUid.Values.ToList();
			}
			return new List<VarPackage>();
		}

		public static List<string> GetPackageUids()
		{
			List<string> list;
			if (packagesByUid != null)
			{
				list = packagesByUid.Keys.ToList();
				list.Sort();
			}
			else
			{
				list = new List<string>();
			}
			return list;
		}

		public static bool IsPackage(string packageUidOrPath)
		{
			if (packagesByUid != null && packagesByUid.ContainsKey(packageUidOrPath))
			{
				return true;
			}
			if (packagesByPath != null && packagesByPath.ContainsKey(packageUidOrPath))
			{
				return true;
			}
			return false;
		}

		public static VarPackage GetPackage(string packageUidOrPath)
		{
			lock (IndexLock) { return GetPackageLocked(packageUidOrPath); }
		}
		static VarPackage GetPackageLocked(string packageUidOrPath)
		{
			VarPackage value = null;
			Match match;
			if ((match = Regex.Match(packageUidOrPath, "^([^\\.]+\\.[^\\.]+)\\.latest$")).Success)
			{
				string value2 = match.Groups[1].Value;
				VarPackageGroup packageGroup = GetPackageGroup(value2);
				if (packageGroup != null)
				{
					value = packageGroup.NewestPackage;
				}
			}
			else if ((match = Regex.Match(packageUidOrPath, "^([^\\.]+\\.[^\\.]+)\\.min([0-9]+)$")).Success)
			{
				string value3 = match.Groups[1].Value;
				int requestVersion = int.Parse(match.Groups[2].Value);
				VarPackageGroup packageGroup2 = GetPackageGroup(value3);
				if (packageGroup2 != null)
				{
					value = packageGroup2.GetClosestMatchingPackageVersion(requestVersion, false, false);
				}
			}
			else if (packagesByUid != null && packagesByUid.ContainsKey(packageUidOrPath))
			{
				packagesByUid.TryGetValue(packageUidOrPath, out value);
			}
			else if (packagesByPath != null && packagesByPath.ContainsKey(packageUidOrPath))
			{
				packagesByPath.TryGetValue(packageUidOrPath, out value);
			}
			return value;
		}

		public static List<VarPackageGroup> GetPackageGroups()
		{
			if (packageGroups != null)
			{
				return packageGroups.Values.ToList();
			}
			return new List<VarPackageGroup>();
		}

		public static VarPackageGroup GetPackageGroup(string packageGroupUid)
		{
			VarPackageGroup value = null;
			if (packageGroups != null)
			{
				packageGroups.TryGetValue(packageGroupUid, out value);
			}
			return value;
		}

		public static string CleanFilePath(string path)
		{
			return path?.Replace('\\', '/');
		}

		//public static void FindAllFiles(string dir, string pattern, List<FileEntry> foundFiles, bool restrictPath = false)
		//{
		//	FindRegularFiles(dir, pattern, foundFiles, restrictPath);
		//	FindVarFiles(dir, pattern, foundFiles);
		//}

		//public static void FindAllFilesRegex(string dir, string regex, List<FileEntry> foundFiles, bool restrictPath = false)
		//{
		//	FindRegularFilesRegex(dir, regex, foundFiles, restrictPath);
		//	FindVarFilesRegex(dir, regex, foundFiles);
		//}

		//public static void FindRegularFiles(string dir, string pattern, List<FileEntry> foundFiles, bool restrictPath = false)
		//{
		//	if (Directory.Exists(dir))
		//	{
		//		if (restrictPath && !IsSecureReadPath(dir))
		//		{
		//			throw new Exception("Attempted to find files for non-secure path " + dir);
		//		}
		//		string regex = "^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$";
		//		FindRegularFilesRegex(dir, regex, foundFiles, restrictPath);
		//	}
		//}

		public static bool CheckIfDirectoryChanged(string dir, DateTime previousCheckTime, bool recurse = true)
		{
			if (Directory.Exists(dir))
			{
				DateTime lastWriteTime = Directory.GetLastWriteTime(dir);
				if (lastWriteTime > previousCheckTime)
				{
					return true;
				}
				if (recurse)
				{
					string[] directories = Directory.GetDirectories(dir);
					foreach (string dir2 in directories)
					{
						if (CheckIfDirectoryChanged(dir2, previousCheckTime, recurse))
						{
							return true;
						}
					}
				}
			}
			return false;
		}

		//public static void FindRegularFilesRegex(string dir, string regex, List<FileEntry> foundFiles, bool restrictPath = false)
		//{
		//	dir = CleanDirectoryPath(dir);
		//	if (!Directory.Exists(dir))
		//	{
		//		return;
		//	}
		//	if (restrictPath && !IsSecureReadPath(dir))
		//	{
		//		throw new Exception("Attempted to find files for non-secure path " + dir);
		//	}
		//	string[] files = Directory.GetFiles(dir);
		//	foreach (string text in files)
		//	{
		//		if (Regex.IsMatch(text, regex, RegexOptions.IgnoreCase))
		//		{
		//			SystemFileEntry systemFileEntry = new SystemFileEntry(text);
		//			if (systemFileEntry.Exists)
		//			{
		//				foundFiles.Add(systemFileEntry);
		//			}
		//			else
		//			{
		//				UnityEngine.Debug.LogError("Error in lookup SystemFileEntry for " + text);
		//			}
		//		}
		//	}
		//	string[] directories = Directory.GetDirectories(dir);
		//	foreach (string dir2 in directories)
		//	{
		//		FindRegularFilesRegex(dir2, regex, foundFiles);
		//	}
		//}

		public static void FindVarFiles(string dir, string pattern, List<FileEntry> foundFiles)
		{
			if (allVarFileEntries != null)
			{
				string regex = "^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$";
				FindVarFilesRegex(dir, regex, foundFiles);
			}
		}

		public static void FindVarFilesRegex(string dir, string regex, List<FileEntry> foundFiles)
		{
			dir = CleanDirectoryPath(dir);
			// 0.18.28: 结果按 dir+regex 缓存，Refresh/安装/卸载/路径变化时版本号自增使缓存失效。
			// 原来每次打开列表都要遍历全部已物化条目 + 未物化包的缓存条目名。
			lock (IndexLock)
			{
				if (s_FindCacheVersion != s_ContentVersion)
				{
					s_FindCache.Clear();
					s_FindCacheVersion = s_ContentVersion;
				}
				string cacheKey = dir + "|" + regex;
				List<FileEntry> cached;
				if (s_FindCache.TryGetValue(cacheKey, out cached))
				{
					for (int ci = 0; ci < cached.Count; ci++) foundFiles.Add(cached[ci]);
					return;
				}
				List<FileEntry> result = new List<FileEntry>();
				if (allVarFileEntries != null)
				{
					foreach (VarFileEntry allVarFileEntry in allVarFileEntries)
					{
						if (allVarFileEntry.InternalPath.StartsWith(dir) && Regex.IsMatch(allVarFileEntry.Name, regex, RegexOptions.IgnoreCase))
						{
							result.Add(allVarFileEntry);
						}
					}
				}
				//C: 缓存命中、还没建条目的包，按名字直接匹配，命中才建条目
				if (packagesByUid != null)
				{
					foreach (VarPackage vp in packagesByUid.Values)
					{
						if (vp.EntriesMaterialized) continue;
						int count = vp.CachedEntryCount;
						for (int i = 0; i < count; i++)
						{
							string name = vp.CachedEntryName(i);
							if (name == null || !name.StartsWith(dir)) continue;
							int slash = name.LastIndexOf('/');
							string baseName = slash >= 0 ? name.Substring(slash + 1) : name;
							if (!Regex.IsMatch(baseName, regex, RegexOptions.IgnoreCase)) continue;
							VarFileEntry entry = vp.FindEntryFromCache(name);
							if (entry != null) result.Add(entry);
						}
					}
				}
				s_FindCache[cacheKey] = result;
				for (int ci = 0; ci < result.Count; ci++) foundFiles.Add(result[ci]);
			}
		}

		public static bool FileExists(string path, bool onlySystemFiles = false, bool restrictPath = false)
		{
			lock (IndexLock) { return FileExistsLocked(path, onlySystemFiles, restrictPath); }
		}
		static bool FileExistsLocked(string path, bool onlySystemFiles = false, bool restrictPath = false)
		{
			if (path != null && path != string.Empty)
			{
				if (!onlySystemFiles)
				{
					string key = CleanFilePath(path);
					if (uidToVarFileEntry != null && uidToVarFileEntry.ContainsKey(path))
					{
						return true;
					}
					if (pathToVarFileEntry != null && pathToVarFileEntry.ContainsKey(key))
					{
						return true;
					}
					//C: 未建条目索引的包直接按「包前缀 + 包内路径」解析
					VarFileEntry lazyEntry;
					if (TryResolveEntry(key, out lazyEntry))
					{
						return true;
					}
				}
				if (File.Exists(path))
				{
					if (restrictPath && !IsSecureReadPath(path))
					{
						throw new Exception("Attempted to check file existence for non-secure path " + path);
					}
					return true;
				}
			}
			return false;
		}

		public static bool IsFileInPackage(string path)
		{
			lock (IndexLock) { return IsFileInPackageLocked(path); }
		}
		static bool IsFileInPackageLocked(string path)
		{
			string key = CleanFilePath(path);
			if (uidToVarFileEntry != null && uidToVarFileEntry.ContainsKey(key))
			{
				return true;
			}
			if (pathToVarFileEntry != null && pathToVarFileEntry.ContainsKey(key))
			{
				return true;
			}
			VarFileEntry lazyEntry;
			return TryResolveEntry(key, out lazyEntry);
		}

		//public static bool IsFavorite(string path, bool restrictPath = false)
		//{
		//	FileEntry fileEntry = GetVarFileEntry(path);
		//	if (fileEntry == null)
		//	{
		//		fileEntry = GetSystemFileEntry(path, restrictPath);
		//	}
		//	return fileEntry?.IsFavorite() ?? false;
		//}

		//public static void SetFavorite(string path, bool fav, bool restrictPath = false)
		//{
		//	FileEntry fileEntry = GetVarFileEntry(path);
		//	if (fileEntry == null)
		//	{
		//		fileEntry = GetSystemFileEntry(path, restrictPath);
		//	}
		//	fileEntry?.SetFavorite(fav);
		//}

		//public static bool IsHidden(string path, bool restrictPath = false)
		//{
		//	FileEntry fileEntry = GetVarFileEntry(path);
		//	if (fileEntry == null)
		//	{
		//		fileEntry = GetSystemFileEntry(path, restrictPath);
		//	}
		//	return fileEntry?.IsHidden() ?? false;
		//}

		//public static void SetHidden(string path, bool hide, bool restrictPath = false)
		//{
		//	FileEntry fileEntry = GetVarFileEntry(path);
		//	if (fileEntry == null)
		//	{
		//		fileEntry = GetSystemFileEntry(path, restrictPath);
		//	}
		//	fileEntry?.SetHidden(hide);
		//}

		public static FileEntry GetFileEntry(string path, bool restrictPath = false)
		{
			lock (IndexLock) { return GetFileEntryLocked(path, restrictPath); }
		}
		static FileEntry GetFileEntryLocked(string path, bool restrictPath = false)
		{
			FileEntry fileEntry = GetVarFileEntry(path);
			if (fileEntry == null)
			{
				fileEntry = GetSystemFileEntry(path, restrictPath);
			}
			return fileEntry;
		}

		public static SystemFileEntry GetSystemFileEntry(string path, bool restrictPath = false)
		{
			SystemFileEntry result = null;
			if (File.Exists(path))
			{
				if (restrictPath && !IsSecureReadPath(path))
				{
					throw new Exception("Attempted to get file entry for non-secure path " + path);
				}
				result = new SystemFileEntry(path);
			}
			return result;
		}

		public static VarFileEntry GetVarFileEntry(string path)
		{
			lock (IndexLock) { return GetVarFileEntryLocked(path); }
		}
		static VarFileEntry GetVarFileEntryLocked(string path)
		{
			string key = CleanFilePath(path);
			VarFileEntry value = null;
			if (uidToVarFileEntry != null && uidToVarFileEntry.TryGetValue(key, out value))
			{
				return value;
			}
			if (pathToVarFileEntry != null && pathToVarFileEntry.TryGetValue(key, out value))
			{
				return value;
			}
			VarFileEntry lazyEntry;
			if (TryResolveEntry(key, out lazyEntry)) return lazyEntry;
			return null;
		}

		/// <summary>
		/// C: 按 "包标识:/包内路径" 直接解析条目。缓存命中的包不再为每个条目建全局索引，
		/// 这里用 packagesByUid / packagesByPath 定位包，再交给包自己的惰性索引。
		/// </summary>
		static bool TryResolveEntry(string path, out VarFileEntry entry)
		{
			lock (IndexLock) { return TryResolveEntryLocked(path, out entry); }
		}
		static bool TryResolveEntryLocked(string path, out VarFileEntry entry)
		{
			entry = null;
			if (string.IsNullOrEmpty(path)) return false;
			int split = path.IndexOf(":/");
			if (split <= 0) return false;
			string head = path.Substring(0, split);
			string internalPath = path.Substring(split + 2);
			VarPackage vp = null;
			if (packagesByUid != null) packagesByUid.TryGetValue(head, out vp);
			if (vp == null && packagesByPath != null) packagesByPath.TryGetValue(head, out vp);
			if (vp == null) return false;
			entry = vp.FindEntryFromCache(internalPath);
			return entry != null;
		}

		public static void SortFileEntriesByLastWriteTime(List<FileEntry> fileEntries)
		{
			fileEntries.Sort((FileEntry e1, FileEntry e2) => e1.LastWriteTime.CompareTo(e2.LastWriteTime));
		}

		public static string CleanDirectoryPath(string path)
		{
			if (path != null)
			{
				string input = path.Replace('\\', '/');
				return Regex.Replace(input, "/$", string.Empty);
			}
			return null;
		}

		public static int FolderContentsCount(string path)
		{
			int num = Directory.GetFiles(path).Length;
			string[] directories = Directory.GetDirectories(path);
			string[] array = directories;
			foreach (string path2 in array)
			{
				num += FolderContentsCount(path2);
			}
			return num;
		}

		public static bool DirectoryExists(string path, bool onlySystemDirectories = false, bool restrictPath = false)
		{
			return false;
		}

		public static bool IsDirectoryInPackage(string path)
		{
			//string key = CleanDirectoryPath(path);
			//if (uidToVarDirectoryEntry != null && uidToVarDirectoryEntry.ContainsKey(key))
			//{
			//	return true;
			//}
			//if (pathToVarDirectoryEntry != null && pathToVarDirectoryEntry.ContainsKey(key))
			//{
			//	return true;
			//}
			return false;
		}

		//public static DirectoryEntry GetDirectoryEntry(string path, bool restrictPath = false)
		//{
		//	string path2 = Regex.Replace(path, "(/|\\\\)$", string.Empty);
		//	DirectoryEntry directoryEntry = GetVarDirectoryEntry(path2);
		//	if (directoryEntry == null)
		//	{
		//		directoryEntry = GetSystemDirectoryEntry(path2, restrictPath);
		//	}
		//	return directoryEntry;
		//}

		//public static SystemDirectoryEntry GetSystemDirectoryEntry(string path, bool restrictPath = false)
		//{
		//	SystemDirectoryEntry result = null;
		//	if (Directory.Exists(path))
		//	{
		//		if (restrictPath && !IsSecureReadPath(path))
		//		{
		//			throw new Exception("Attempted to get directory entry for non-secure path " + path);
		//		}
		//		result = new SystemDirectoryEntry(path);
		//	}
		//	return result;
		//}

		public static VarDirectoryEntry GetVarDirectoryEntry(string path)
		{
			VarDirectoryEntry value = null;
			//string key = CleanDirectoryPath(path);
			//if ((uidToVarDirectoryEntry != null && uidToVarDirectoryEntry.TryGetValue(key, out value)) 
			//	|| pathToVarDirectoryEntry == null || pathToVarDirectoryEntry.TryGetValue(key, out value))
			//{
			//}
			return value;
		}

		public static VarDirectoryEntry GetVarRootDirectoryEntryFromPath(string path)
		{
			VarDirectoryEntry value = null;
			//if (varPackagePathToRootVarDirectory != null)
			//{
			//	varPackagePathToRootVarDirectory.TryGetValue(path, out value);
			//}
			return value;
		}

		//public static string[] GetDirectories(string dir, string pattern = null, bool restrictPath = false)
		//{
		//	if (restrictPath && !IsSecureReadPath(dir))
		//	{
		//		throw new Exception("Attempted to get directories at non-secure path " + dir);
		//	}
		//	List<string> list = new List<string>();
		//	DirectoryEntry directoryEntry = GetDirectoryEntry(dir, restrictPath);
		//	if (directoryEntry == null)
		//	{
		//		throw new Exception("Attempted to get directories at non-existent path " + dir);
		//	}
		//	string text = null;
		//	if (pattern != null)
		//	{
		//		text = "^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$";
		//	}
		//	foreach (DirectoryEntry subDirectory in directoryEntry.SubDirectories)
		//	{
		//		if (text == null || Regex.IsMatch(subDirectory.Name, text))
		//		{
		//			list.Add(dir + "\\" + subDirectory.Name);
		//		}
		//	}
		//	return list.ToArray();
		//}

		//public static string[] GetFiles(string dir, string pattern = null, bool restrictPath = false)
		//{
		//	if (restrictPath && !IsSecureReadPath(dir))
		//	{
		//		throw new Exception("Attempted to get files at non-secure path " + dir);
		//	}
		//	List<string> list = new List<string>();
		//	DirectoryEntry directoryEntry = GetDirectoryEntry(dir, restrictPath);
		//	if (directoryEntry == null)
		//	{
		//		throw new Exception("Attempted to get files at non-existent path " + dir);
		//	}
		//	foreach (FileEntry file in directoryEntry.GetFiles(pattern))
		//	{
		//		list.Add(dir + "\\" + file.Name);
		//	}
		//	return list.ToArray();
		//}

		public static void CreateDirectory(string path)
		{
			path = ConvertSimulatedPackagePathToNormalPath(path);
			if (!DirectoryExists(path))
			{
				//if (!IsSecureWritePath(path))
				//{
				//	throw new Exception("Attempted to create directory at non-secure path " + path);
				//}
				Directory.CreateDirectory(path);
			}
		}
		public static void DeleteDirectory(string path, bool recursive = false)
		{
			path = ConvertSimulatedPackagePathToNormalPath(path);
			if (DirectoryExists(path))
			{
				if (!IsSecureWritePath(path))
				{
					throw new Exception("Attempted to delete file at non-secure path " + path);
				}
				Directory.Delete(path, recursive);
			}
		}
		public static void MoveDirectory(string oldPath, string newPath)
		{
			oldPath = ConvertSimulatedPackagePathToNormalPath(oldPath);
			if (!IsSecureWritePath(oldPath))
			{
				throw new Exception("Attempted to move directory from non-secure path " + oldPath);
			}
			newPath = ConvertSimulatedPackagePathToNormalPath(newPath);
			if (!IsSecureWritePath(newPath))
			{
				throw new Exception("Attempted to move directory to non-secure path " + newPath);
			}
			Directory.Move(oldPath, newPath);
		}
		public static FileEntryStream OpenStream(FileEntry fe)
		{
			if (fe == null)
			{
				throw new Exception("Null FileEntry passed to OpenStreamReader");
			}
			if (fe is VarFileEntry)
			{
				return new VarFileEntryStream(fe as VarFileEntry);
			}
			if (fe is SystemFileEntry)
			{
				return new SystemFileEntryStream(fe as SystemFileEntry);
			}
			throw new Exception("Unknown FileEntry class passed to OpenStreamReader");
		}

		public static FileEntryStream OpenStream(string path, bool restrictPath = false)
		{
			FileEntry fileEntry = GetFileEntry(path, restrictPath);
			if (fileEntry == null)
			{
				throw new Exception("Path " + path + " not found");
			}
			return OpenStream(fileEntry);
		}

		public static FileEntryStreamReader OpenStreamReader(FileEntry fe)
		{
			if (fe == null)
			{
				throw new Exception("Null FileEntry passed to OpenStreamReader");
			}
			if (fe is VarFileEntry)
			{
				return new VarFileEntryStreamReader(fe as VarFileEntry);
			}
			if (fe is SystemFileEntry)
			{
				return new SystemFileEntryStreamReader(fe as SystemFileEntry);
			}
			throw new Exception("Unknown FileEntry class passed to OpenStreamReader");
		}

		public static FileEntryStreamReader OpenStreamReader(string path, bool restrictPath = false)
		{
			FileEntry fileEntry = GetFileEntry(path, restrictPath);
			if (fileEntry == null)
			{
				throw new Exception("Path " + path + " not found");
			}
			return OpenStreamReader(fileEntry);
		}

		public static IEnumerator ReadAllBytesCoroutine(FileEntry fe, byte[] result)
		{
			Exception error = null;
			Thread loadThread = new Thread((ThreadStart)delegate
			{
				try
				{
					byte[] buffer = new byte[32768];
					using (FileEntryStream fileEntryStream = OpenStream(fe))
					using (MemoryStream destination = new MemoryStream())
					{
						StreamUtils.Copy(fileEntryStream.Stream, destination, buffer);
						int len = (int)Math.Min(destination.Length, result.Length);
						destination.Position = 0;
						destination.Read(result, 0, len);
					}
				}
				catch (Exception ex)
				{
					error = ex;
				}
			});
			loadThread.IsBackground = true;
			loadThread.Start();
			while (loadThread.IsAlive)
			{
				yield return null;
			}
			if (error != null)
			{
				LogUtil.LogWarning("[var browser] ReadAllBytesCoroutine failed: " + error.Message);
			}
		}

		public static byte[] ReadAllBytes(string path, bool restrictPath = false)
		{
			FileEntry fileEntry = GetFileEntry(path, restrictPath);
			if (fileEntry == null)
			{
				throw new Exception("Path " + path + " not found");
			}
			return ReadAllBytes(fileEntry);
		}

		public static byte[] ReadAllBytes(FileEntry fe)
		{
			if (fe is VarFileEntry)
			{
				byte[] buffer = new byte[32768];
				using (FileEntryStream fileEntryStream = OpenStream(fe))
				{
					byte[] array = new byte[fe.Size];
					using (MemoryStream destination = new MemoryStream(array))
					{
						StreamUtils.Copy(fileEntryStream.Stream, destination, buffer);
					}
					return array;
				}
			}
			return File.ReadAllBytes(fe.Path);
		}

		public static string ReadAllText(string path, bool restrictPath = false)
		{
			FileEntry fileEntry = GetFileEntry(path, restrictPath);
			if (fileEntry == null)
			{
				throw new Exception("Path " + path + " not found");
			}
			return ReadAllText(fileEntry);
		}

		public static string ReadAllText(FileEntry fe)
		{
			using (FileEntryStreamReader fileEntryStreamReader = OpenStreamReader(fe))
			{
				return fileEntryStreamReader.ReadToEnd();
			}
		}

		public static FileStream OpenStreamForCreate(string path)
		{
			path = ConvertSimulatedPackagePathToNormalPath(path);
			if (!IsSecureWritePath(path))
			{
				throw new Exception("Attempted to open stream for create at non-secure path " + path);
			}
			return File.Open(path, FileMode.Create);
		}

		public static StreamWriter OpenStreamWriter(string path)
		{
			path = ConvertSimulatedPackagePathToNormalPath(path);
			if (!IsSecureWritePath(path))
			{
				throw new Exception("Attempted to open stream writer at non-secure path " + path);
			}
			return new StreamWriter(path);
		}

		public static void WriteAllText(string path, string text)
		{
			path = ConvertSimulatedPackagePathToNormalPath(path);
			if (!IsSecureWritePath(path))
			{
				throw new Exception("Attempted to write all text at non-secure path " + path);
			}
			File.WriteAllText(path, text);
		}

		public static void WriteAllBytes(string path, byte[] bytes)
		{
			path = ConvertSimulatedPackagePathToNormalPath(path);
			if (!IsSecureWritePath(path))
			{
				throw new Exception("Attempted to write all bytes at non-secure path " + path);
			}
			File.WriteAllBytes(path, bytes);
		}

		public static void SetFileAttributes(string path, FileAttributes attrs)
		{
			path = ConvertSimulatedPackagePathToNormalPath(path);
			if (!IsSecureWritePath(path))
			{
				throw new Exception("Attempted to set file attributes at non-secure path " + path);
			}
			File.SetAttributes(path, attrs);
		}

		public static void DeleteFile(string path)
		{
			path = ConvertSimulatedPackagePathToNormalPath(path);
			if (File.Exists(path))
			{
				if (!IsSecureWritePath(path))
				{
					throw new Exception("Attempted to delete file at non-secure path " + path);
				}
				File.Delete(path);
			}
		}

		protected static void DoFileCopy(string oldPath, string newPath)
		{
			FileEntry fileEntry = GetFileEntry(oldPath);
			if (fileEntry != null && fileEntry is VarFileEntry)
			{
				byte[] buffer = new byte[4096];
				using (FileEntryStream fileEntryStream = OpenStream(fileEntry))
				{
					using (FileStream destination = OpenStreamForCreate(newPath))
					{
						StreamUtils.Copy(fileEntryStream.Stream, destination, buffer);
					}
				}
			}
			else
			{
				File.Copy(oldPath, newPath);
			}
		}

		public static void CopyFile(string oldPath, string newPath, bool restrictPath = false)
		{
			oldPath = ConvertSimulatedPackagePathToNormalPath(oldPath);
			if (restrictPath && !IsSecureReadPath(oldPath))
			{
				throw new Exception("Attempted to copy file from non-secure path " + oldPath);
			}
			newPath = ConvertSimulatedPackagePathToNormalPath(newPath);
			if (!IsSecureWritePath(newPath))
			{
				throw new Exception("Attempted to copy file to non-secure path " + newPath);
			}
			DoFileCopy(oldPath, newPath);
		}


		protected static void DoFileMove(string oldPath, string newPath, bool overwrite = true)
		{
			if (File.Exists(newPath))
			{
				if (!overwrite)
				{
					throw new Exception("File " + newPath + " exists. Cannot move into");
				}
				File.Delete(newPath);
			}
			File.Move(oldPath, newPath);
		}

		public static void MoveFile(string oldPath, string newPath, bool overwrite = true)
		{
			oldPath = ConvertSimulatedPackagePathToNormalPath(oldPath);
			if (!IsSecureWritePath(oldPath))
			{
				throw new Exception("Attempted to move file from non-secure path " + oldPath);
			}
			newPath = ConvertSimulatedPackagePathToNormalPath(newPath);
			if (!IsSecureWritePath(newPath))
			{
				throw new Exception("Attempted to move file to non-secure path " + newPath);
			}
			DoFileMove(oldPath, newPath, overwrite);
		}

		private void Awake()
		{
			singleton = this;
		}

		private void OnDestroy()
		{
			//UnityEngine.Debug.Log("Hook FileManager OnDestroy");
			ClearAll();
		}
	}

}
