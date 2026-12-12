using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using MVR.FileManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using MeshVR;

namespace var_browser
{
	public class CustomAssetLoader : MonoBehaviour
	{
		protected static CustomAssetLoader singleton;

		protected Dictionary<string, int> assetBundleReferenceCounts;

		protected Dictionary<string, AssetBundle> pathToAssetBundle;

		protected List<MeshVR.AssetLoader.AssetBundleFromFileRequest> assetBundleFromFileQueue;

		protected List<MeshVR.AssetLoader.SceneLoadIntoTransformRequest> sceneLoadIntoTransformQueue;

		// 0.18.23: 组件还没建好时先把请求攒起来，Start() 后补处理，不再丢请求
		static readonly List<MeshVR.AssetLoader.AssetBundleFromFileRequest> s_PendingRequests = new List<MeshVR.AssetLoader.AssetBundleFromFileRequest>();

		// 0.18.23: 累计写入量，超过阈值触发一次缓存修剪
		static long s_BytesWrittenSinceTrim;
		static int s_Trimming;
		const long TrimTriggerBytes = 512L * 1024 * 1024;
		// 单条 bundle 的防御上限（int 数组上限附近，超过直接报错，避免 OOM）
		const long BundleSizeLimit = 1536L * 1024 * 1024;

		protected IEnumerator LoadBundleFileAsync(MeshVR.AssetLoader.AssetBundleFromFileRequest abffr)
		{
			if (assetBundleReferenceCounts == null)
			{
				assetBundleReferenceCounts = new Dictionary<string, int>();
			}
			if (pathToAssetBundle == null)
			{
				pathToAssetBundle = new Dictionary<string, AssetBundle>();
			}

			string path = abffr.path;
			AssetBundle ab = null;

			// 1) 内存里已经加载过，直接复用
			if (pathToAssetBundle.TryGetValue(path, out ab) && ab != null)
			{
				IncRef(path);
				abffr.assetBundle = ab;
				if (abffr.callback != null)
				{
					abffr.callback(abffr);
				}
				yield break;
			}

			bool existsInPackage = false;
			try
			{
				existsInPackage = MVR.FileManagement.FileManager.IsFileInPackage(path);
			}
			catch (Exception ex)
			{
				LogUtil.LogError("[var browser] IsFileInPackage failed for " + path + ": " + ex.Message);
			}

			if (!existsInPackage)
			{
				// 普通磁盘文件
				AssetBundleCreateRequest plainReq = AssetBundle.LoadFromFileAsync(path);
				if (plainReq != null)
				{
					yield return plainReq;
				}
				ab = plainReq != null ? plainReq.assetBundle : null;
			}
			else
			{
				MVR.FileManagement.VarFileEntry vfe = null;
				try
				{
					vfe = MVR.FileManagement.FileManager.GetVarFileEntry(path);
				}
				catch (Exception ex)
				{
					LogUtil.LogError("[var browser] GetVarFileEntry failed for " + path + ": " + ex.Message);
				}

				if (vfe == null)
				{
					vfe = TryResolveLatestEntry(path);
				}

				if (vfe == null)
				{
					LogUtil.LogError("[var browser] package entry not found: " + path);
				}
				else if (vfe.Simulated)
				{
					// VaM 的模拟条目：先按它给的真实路径尝试
					string simulatedPath = vfe.Package.Path + "\\" + vfe.InternalPath;
					if (File.Exists(simulatedPath))
					{
						AssetBundleCreateRequest simReq = AssetBundle.LoadFromFileAsync(simulatedPath);
						if (simReq != null)
						{
							yield return simReq;
						}
						ab = simReq != null ? simReq.assetBundle : null;
					}
					// 模拟路径不可用时，回落到正常包内读取（下面统一处理）
					if (ab != null)
					{
						pathToAssetBundle.Add(path, ab);
						IncRef(path);
						abffr.assetBundle = ab;
						if (abffr.callback != null)
						{
							abffr.callback(abffr);
						}
						yield break;
					}
				}

				if (vfe != null && ab == null)
				{
					string cachePath = BuildCachePath(path, vfe);

					// 2) 文件缓存命中；损坏就删掉自愈
					if (!string.IsNullOrEmpty(cachePath) && File.Exists(cachePath))
					{
						AssetBundleCreateRequest cachedReq = AssetBundle.LoadFromFileAsync(cachePath);
						if (cachedReq != null)
						{
							yield return cachedReq;
						}
						ab = cachedReq != null ? cachedReq.assetBundle : null;
						if (ab == null)
						{
							LogUtil.LogWarning("[var browser] corrupt assetbundle cache, rebuilding: " + cachePath);
							TryDelete(cachePath);
						}
					}

					// 3) 未命中：读进内存加载，写缓存交给后台线程
					if (ab == null)
					{
						long size = 0L;
						try
						{
							size = vfe.Size;
						}
						catch (Exception ex)
						{
							LogUtil.LogError("[var browser] read bundle size failed: " + ex.Message);
						}

						if (size <= 0L || size > BundleSizeLimit)
						{
							LogUtil.LogError("[var browser] invalid bundle size " + size + " for " + path);
						}
						else
						{
							byte[] bytes = null;
							try
							{
								bytes = new byte[(int)size];
							}
							catch (Exception ex)
							{
								LogUtil.LogError("[var browser] allocate " + size + " bytes for " + path + " failed: " + ex.Message);
							}

							if (bytes != null)
							{
								bool readFailed = false;
								IEnumerator reader = null;
								try
								{
									reader = MVR.FileManagement.FileManager.ReadAllBytesCoroutine(vfe, bytes);
								}
								catch (Exception ex)
								{
									readFailed = true;
									LogUtil.LogError("[var browser] open assetbundle stream failed: " + path + " " + ex.Message);
								}

								if (!readFailed && reader != null)
								{
									while (true)
									{
										bool moved = false;
										try
										{
											moved = reader.MoveNext();
										}
										catch (Exception ex)
										{
											readFailed = true;
											LogUtil.LogError("[var browser] read assetbundle failed: " + path + " " + ex.Message);
											break;
										}
										if (!moved)
										{
											break;
										}
										yield return reader.Current;
									}
								}

								if (!readFailed)
								{
									AssetBundleCreateRequest memReq = AssetBundle.LoadFromMemoryAsync(bytes);
									if (memReq != null)
									{
										yield return memReq;
									}
									ab = memReq != null ? memReq.assetBundle : null;
									if (ab != null && !string.IsNullOrEmpty(cachePath))
									{
										QueueCacheWrite(cachePath, bytes, CacheLimitBytes(), Path.GetDirectoryName(cachePath));
									}
									// 0.18.24: 少数 bundle（Unity 2018.1 的 LoadFromMemory 对某些压缩块不兼容）
									// 内存加载会失败，回退成“写临时文件 + 按文件加载”，保证资源能出来。
									if (ab == null && !string.IsNullOrEmpty(cachePath))
									{
										string tmp = cachePath + ".tmp";
										bool wrote = false;
										try
										{
											File.WriteAllBytes(tmp, bytes);
											wrote = true;
										}
										catch (Exception ex)
										{
											LogUtil.LogWarning("[var browser] fallback cache write failed: " + ex.Message);
											TryDelete(tmp);
										}
										if (wrote)
										{
											AssetBundleCreateRequest fileReq = AssetBundle.LoadFromFileAsync(tmp);
											if (fileReq != null)
											{
												yield return fileReq;
											}
											ab = fileReq != null ? fileReq.assetBundle : null;
											if (ab != null)
											{
												try
												{
													if (File.Exists(cachePath))
													{
														File.Delete(cachePath);
													}
													File.Move(tmp, cachePath);
												}
												catch
												{
												}
											}
											else
											{
												TryDelete(tmp);
											}
										}
									}
								}
							}
						}
					}
				}
			}

			if (ab != null)
			{
				if (!pathToAssetBundle.ContainsKey(path))
				{
					pathToAssetBundle.Add(path, ab);
				}
				IncRef(path);
			}
			else
			{
				SuperController.LogError("Error during attempt to load assetbundle " + path + ". Not valid");
			}

			abffr.assetBundle = ab;
			if (abffr.callback != null)
			{
				abffr.callback(abffr);
			}
		}

		void IncRef(string path)
		{
			int cnt;
			if (assetBundleReferenceCounts.TryGetValue(path, out cnt))
			{
				assetBundleReferenceCounts.Remove(path);
				assetBundleReferenceCounts.Add(path, cnt + 1);
			}
			else
			{
				assetBundleReferenceCounts.Add(path, 1);
			}
		}

		static long CacheLimitBytes()
		{
			try
			{
				Settings s = Settings.Instance;
				if (s == null || s.AssetBundleCacheLimitMB == null)
				{
					return 0L;
				}
				return (long)s.AssetBundleCacheLimitMB.Value * 1024L * 1024L;
			}
			catch
			{
				return 0L;
			}
		}

		/// <summary>
		/// 0.18.24: VaM 加载时常传 "creator.name.latest:/..." 这种别名路径，
		/// 但 GetVarFileEntry 只认包的实际 uid。这里用我们自己的包索引把 latest 换成实际版本再查一次。
		/// </summary>
		static MVR.FileManagement.VarFileEntry TryResolveLatestEntry(string path)
		{
			try
			{
				int split = path.IndexOf(":/", StringComparison.Ordinal);
				if (split <= 0)
				{
					return null;
				}
				string head = path.Substring(0, split);
				if (!head.EndsWith(".latest", StringComparison.OrdinalIgnoreCase))
				{
					return null;
				}
				string internalPath = path.Substring(split + 2);
				VarPackage pkg = var_browser.FileManager.GetPackage(head);
				if (pkg == null || string.IsNullOrEmpty(pkg.Uid))
				{
					return null;
				}
				return MVR.FileManagement.FileManager.GetVarFileEntry(pkg.Uid + ":/" + internalPath);
			}
			catch
			{
				return null;
			}
		}

		/// <summary>
		/// 0.18.23: key 里带包标识、包内路径、大小与 zip 条目时间戳。
		/// 旧实现只取「文件名_大小」，不同包同名同大小的 bundle 会命中同一份缓存，
		/// 而且包原地重打包（大小不变）后仍会命中旧缓存。
		/// </summary>
		static string BuildCachePath(string path, MVR.FileManagement.VarFileEntry vfe)
		{
			string dir;
			try
			{
				dir = VamHookPlugin.GetAssetBundleCacheDir();
			}
			catch (Exception ex)
			{
				LogUtil.LogWarning("[var browser] assetbundle cache dir unavailable: " + ex.Message);
				return null;
			}
			if (string.IsNullOrEmpty(dir))
			{
				return null;
			}

			long size = 0L;
			long time = 0L;
			try
			{
				size = vfe.Size;
				time = vfe.LastWriteTime.ToFileTimeUtc();
			}
			catch
			{
			}

			ulong hash = FNV1a64(path + "|" + size + "|" + time);
			return dir + "/v2_" + hash.ToString("x16") + "_" + size + ".ab";
		}

		static ulong FNV1a64(string text)
		{
			ulong hash = 14695981039346656037UL;
			if (text == null)
			{
				return hash;
			}
			for (int i = 0; i < text.Length; i++)
			{
				hash ^= (byte)(text[i] & 0xFF);
				hash *= 1099511628211UL;
				hash ^= (byte)((text[i] >> 8) & 0xFF);
				hash *= 1099511628211UL;
			}
			return hash;
		}

		/// <summary>
		/// 0.18.23: 后台写缓存。临时文件 + 原子改名，失败只记日志，绝不影响加载与队列。
		/// </summary>
		static void QueueCacheWrite(string cachePath, byte[] bytes, long limitBytes, string cacheDir)
		{
			if (string.IsNullOrEmpty(cachePath) || bytes == null || bytes.Length == 0)
			{
				return;
			}
			ThreadPool.QueueUserWorkItem(delegate(object state)
			{
				string tmp = cachePath + ".tmp";
				try
				{
					string dir = Path.GetDirectoryName(cachePath);
					if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
					{
						Directory.CreateDirectory(dir);
					}
					File.WriteAllBytes(tmp, bytes);
					if (File.Exists(cachePath))
					{
						File.Delete(cachePath);
					}
					File.Move(tmp, cachePath);

					long written = Interlocked.Add(ref s_BytesWrittenSinceTrim, bytes.Length);
					if (written > TrimTriggerBytes)
					{
						Interlocked.Exchange(ref s_BytesWrittenSinceTrim, 0L);
						TrimCacheAsync(cacheDir, limitBytes);
					}
				}
				catch (Exception ex)
				{
					try
					{
						if (File.Exists(tmp))
						{
							File.Delete(tmp);
						}
					}
					catch
					{
					}
					LogUtil.LogWarning("[var browser] assetbundle cache write failed: " + ex.Message);
				}
			});
		}

		static void TryDelete(string path)
		{
			try
			{
				if (File.Exists(path))
				{
					File.Delete(path);
				}
			}
			catch
			{
			}
		}

		/// <summary>
		/// 0.18.23: 把缓存修剪到 limitBytes 的 90% 以下，按最后写入时间从旧到新删。
		/// 后台线程执行；最近 10 分钟写过的文件跳过（可能正在被 LoadFromFileAsync 映射）。
		/// </summary>
		public static void TrimCacheAsync(string dir, long limitBytes)
		{
			if (limitBytes <= 0L || string.IsNullOrEmpty(dir))
			{
				return;
			}
			if (Interlocked.CompareExchange(ref s_Trimming, 1, 0) != 0)
			{
				return;
			}
			ThreadPool.QueueUserWorkItem(delegate(object state)
			{
				try
				{
					TrimCache(dir, limitBytes);
				}
				catch (Exception ex)
				{
					LogUtil.LogWarning("[var browser] assetbundle cache trim failed: " + ex.Message);
				}
				finally
				{
					Interlocked.Exchange(ref s_Trimming, 0);
				}
			});
		}

		static void TrimCache(string dir, long limitBytes)
		{
			DirectoryInfo di = new DirectoryInfo(dir);
			if (!di.Exists)
			{
				return;
			}
			FileInfo[] files = di.GetFiles("*.ab");
			long total = 0L;
			for (int i = 0; i < files.Length; i++)
			{
				total += files[i].Length;
			}
			if (total <= limitBytes)
			{
				return;
			}

			Array.Sort(files, delegate(FileInfo a, FileInfo b)
			{
				return a.LastWriteTimeUtc.CompareTo(b.LastWriteTimeUtc);
			});

			long target = limitBytes - limitBytes / 10L;
			DateTime cutoff = DateTime.UtcNow.AddMinutes(-10.0);
			int removed = 0;
			for (int i = 0; i < files.Length && total > target; i++)
			{
				FileInfo f = files[i];
				if (f.LastWriteTimeUtc > cutoff)
				{
					continue;
				}
				try
				{
					long len = f.Length;
					f.Delete();
					total -= len;
					removed++;
				}
				catch
				{
				}
			}
			if (removed > 0)
			{
				LogUtil.Log("[var browser] assetbundle cache trimmed: removed " + removed + " files, now " + (total / (1024L * 1024L)) + " MB");
			}
		}

		/// <summary>
		/// 0.18.23: 旧格式缓存（文件名_大小.ab，没有 v2_ 前缀）不会被新 key 命中，
		/// 启动时一次性清掉；顺便清理残留的 .tmp。
		/// </summary>
		public static void CleanupLegacyCacheAsync(string dir)
		{
			if (string.IsNullOrEmpty(dir))
			{
				return;
			}
			ThreadPool.QueueUserWorkItem(delegate(object state)
			{
				try
				{
					if (!Directory.Exists(dir))
					{
						return;
					}
					int removed = 0;
					string[] files = Directory.GetFiles(dir, "*.ab");
					for (int i = 0; i < files.Length; i++)
					{
						string name = Path.GetFileName(files[i]);
						if (name.StartsWith("v2_", StringComparison.Ordinal))
						{
							continue;
						}
						try
						{
							File.Delete(files[i]);
							removed++;
						}
						catch
						{
						}
					}
					string[] tmps = Directory.GetFiles(dir, "*.tmp");
					for (int i = 0; i < tmps.Length; i++)
					{
						try
						{
							File.Delete(tmps[i]);
						}
						catch
						{
						}
					}
					if (removed > 0)
					{
						LogUtil.Log("[var browser] removed " + removed + " legacy assetbundle cache files");
					}
				}
				catch (Exception ex)
				{
					LogUtil.LogWarning("[var browser] legacy assetbundle cache cleanup failed: " + ex.Message);
				}
			});
		}

		public static void QueueLoadAssetBundleFromFile(MeshVR.AssetLoader.AssetBundleFromFileRequest abffr)
		{
			if (singleton == null)
			{
				// 0.18.23: 组件还没就绪，先攒着，Start() 后处理
				lock (s_PendingRequests)
				{
					s_PendingRequests.Add(abffr);
				}
				return;
			}
			if (singleton.assetBundleFromFileQueue == null)
			{
				singleton.assetBundleFromFileQueue = new List<MeshVR.AssetLoader.AssetBundleFromFileRequest>();
			}
			singleton.assetBundleFromFileQueue.Add(abffr);
		}

		protected IEnumerator AssetBundleFromFileQueueProcessor()
		{
			if (assetBundleFromFileQueue == null)
			{
				assetBundleFromFileQueue = new List<MeshVR.AssetLoader.AssetBundleFromFileRequest>();
			}
			while (true)
			{
				yield return null;
				if (assetBundleFromFileQueue.Count > 0)
				{
					MeshVR.AssetLoader.AssetBundleFromFileRequest abffr = assetBundleFromFileQueue[0];
					assetBundleFromFileQueue.RemoveAt(0);
					yield return LoadBundleFileAsync(abffr);
				}
			}
		}

		public static void DoneWithAssetBundleFromFile(string path)
		{
			int value;
			if (!(singleton != null) || singleton.assetBundleReferenceCounts == null || !singleton.assetBundleReferenceCounts.TryGetValue(path, out value))
			{
				return;
			}
			value--;
			if (value <= 0)
			{
				AssetBundle value2;
				if (singleton.pathToAssetBundle != null && singleton.pathToAssetBundle.TryGetValue(path, out value2))
				{
					Debug.Log("Unloading unused asset bundle " + path);
					value2.Unload(true);
					singleton.pathToAssetBundle.Remove(path);
				}
				singleton.assetBundleReferenceCounts.Remove(path);
			}
			else
			{
				singleton.assetBundleReferenceCounts.Remove(path);
				singleton.assetBundleReferenceCounts.Add(path, value);
			}
		}

		protected IEnumerator LoadSceneIntoTransformAsync(MeshVR.AssetLoader.SceneLoadIntoTransformRequest slr)
		{
			AsyncOperation async = null;
			try
			{
				async = SceneManager.LoadSceneAsync(slr.scenePath, LoadSceneMode.Additive);
			}
			catch (Exception ex)
			{
				SuperController.LogError("Error during attempt to load scene: " + ex);
			}
			if (async == null)
			{
				yield break;
			}
			yield return async;
			Scene sc = SceneManager.GetSceneByPath(slr.scenePath);
			if (!sc.IsValid())
			{
				yield break;
			}
			if (slr.requestCancelled)
			{
				yield return SceneManager.UnloadSceneAsync(sc);
				yield break;
			}
			LightmapData[] newLightmapData = LightmapSettings.lightmaps;
			LightProbes lightProbes = LightmapSettings.lightProbes;
			if (GlobalLightingManager.singleton != null)
			{
				if (GlobalLightingManager.singleton.PushLightmapData(newLightmapData))
				{
					slr.lightmapData = newLightmapData;
					if (!slr.importLightmaps)
					{
						GlobalLightingManager.singleton.RemoveLightmapData(slr.lightmapData);
					}
				}
				else
				{
					slr.lightmapData = null;
				}
				slr.lightProbesHolder = GlobalLightingManager.singleton.PushLightProbes(lightProbes);
				if (slr.lightProbesHolder != null && !slr.importLightProbes)
				{
					GlobalLightingManager.singleton.RemoveLightProbesHolder(slr.lightProbesHolder);
				}
			}
			if (slr.transform != null)
			{
				GameObject[] rootGameObjects = sc.GetRootGameObjects();
				GameObject[] array = rootGameObjects;
				foreach (GameObject gameObject in array)
				{
					Vector3 localPosition = gameObject.transform.localPosition;
					Quaternion localRotation = gameObject.transform.localRotation;
					Vector3 localScale = gameObject.transform.localScale;
					SceneManager.MoveGameObjectToScene(gameObject, SceneManager.GetActiveScene());
					gameObject.transform.SetParent(slr.transform);
					gameObject.transform.localPosition = localPosition;
					gameObject.transform.localRotation = localRotation;
					gameObject.transform.localScale = localScale;
				}
			}
			yield return SceneManager.UnloadSceneAsync(sc);
			if (slr.requestCancelled)
			{
				if (slr.lightmapData != null && slr.importLightmaps)
				{
					GlobalLightingManager.singleton.RemoveLightmapData(slr.lightmapData);
					slr.lightmapData = null;
				}
				if (slr.lightProbesHolder != null && slr.importLightProbes)
				{
					GlobalLightingManager.singleton.RemoveLightProbesHolder(slr.lightProbesHolder);
					slr.lightProbesHolder = null;
				}
			}
			else if (slr.callback != null)
			{
				slr.callback(slr);
			}
		}

		public static void QueueLoadSceneIntoTransform(MeshVR.AssetLoader.SceneLoadIntoTransformRequest slr)
		{
			if (singleton != null)
			{
				if (singleton.sceneLoadIntoTransformQueue == null)
				{
					singleton.sceneLoadIntoTransformQueue = new List<MeshVR.AssetLoader.SceneLoadIntoTransformRequest>();
				}
				singleton.sceneLoadIntoTransformQueue.Add(slr);
			}
		}

		protected IEnumerator SceneLoadIntoTransfromQueueProcessor()
		{
			if (sceneLoadIntoTransformQueue == null)
			{
				sceneLoadIntoTransformQueue = new List<MeshVR.AssetLoader.SceneLoadIntoTransformRequest>();
			}
			while (true)
			{
				yield return null;
				if (sceneLoadIntoTransformQueue.Count > 0)
				{
					MeshVR.AssetLoader.SceneLoadIntoTransformRequest slr = sceneLoadIntoTransformQueue[0];
					sceneLoadIntoTransformQueue.RemoveAt(0);
					yield return LoadSceneIntoTransformAsync(slr);
				}
			}
		}

		private void Awake()
		{
			singleton = this;
		}

		private void Start()
		{
			// 0.18.23: 组件就绪后补处理之前攒下的请求
			if (s_PendingRequests.Count > 0)
			{
				lock (s_PendingRequests)
				{
					if (assetBundleFromFileQueue == null)
					{
						assetBundleFromFileQueue = new List<MeshVR.AssetLoader.AssetBundleFromFileRequest>();
					}
					for (int i = 0; i < s_PendingRequests.Count; i++)
					{
						assetBundleFromFileQueue.Add(s_PendingRequests[i]);
					}
					s_PendingRequests.Clear();
				}
			}
			StartCoroutine(AssetBundleFromFileQueueProcessor());
			StartCoroutine(SceneLoadIntoTransfromQueueProcessor());
		}

		private void OnDestroy()
		{
			if (pathToAssetBundle == null)
			{
				return;
			}
			foreach (AssetBundle value in pathToAssetBundle.Values)
			{
				value.Unload(true);
			}
		}
	}
}
