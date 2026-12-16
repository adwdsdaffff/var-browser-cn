using ICSharpCode.SharpZipLib.Zip;
using SimpleJSON;
using System;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;
using System.Runtime.InteropServices;
using Valve.Newtonsoft.Json;

namespace var_browser
{
    
    [System.Serializable]
	public class SerializableVarPackage
	{
        public List<string> FileEntryNames;
        public List<string> FileEntryLastWriteTimes;
        public List<long> FileEntrySizes;
		public List<string> RecursivePackageDependencies;


		public List<string> ClothingFileEntryNames;
        public List<string> ClothingTags;
        public List<string> HairFileEntryNames;
        public List<string> HairTags;

		// P0: 记录 .var 文件本身的大小与 UTC 时间戳，用于判断缓存是否已经过期
		public long PackageSize;
		public long PackageWriteTimeUtc;

		public void Read(BinaryReader reader)
		{
            //FileEntryNames
            {
                var count = reader.ReadInt32();
                if (count > 0)
                {
                    FileEntryNames = new List<string>(count);
                    for (int i = 0; i < count; i++)
                    {
                        FileEntryNames.Add(reader.ReadString());
                    }
                }
            }
            //FileEntryLastWriteTimes
            {
                var count = reader.ReadInt32();
                if (count > 0)
                {
                    FileEntryLastWriteTimes = new List<string>(count);
                    for (int i = 0; i < count; i++)
                    {
                        FileEntryLastWriteTimes.Add(reader.ReadString());
                    }
                }
            }
            //FileEntrySizes
            {
                var count = reader.ReadInt32();
                if (count > 0)
                {
                    FileEntrySizes = new List<long>(count);
                    for (int i = 0; i < count; i++)
                    {
                        FileEntrySizes.Add(reader.ReadInt64());
                    }
                }
            }
            //RecursivePackageDependencies
            {
                var count = reader.ReadInt32();
                if (count > 0)
                {
                    RecursivePackageDependencies = new List<string>(count);
                    for (int i = 0; i < count; i++)
                    {
                        RecursivePackageDependencies.Add(reader.ReadString());
                    }
                }
            }

            //ClothingFileEntryNames
            {
                var count = reader.ReadInt32();
                if (count > 0)
                {
                    ClothingFileEntryNames = new List<string>(count);
                    for (int i = 0; i < count; i++)
                    {
                        ClothingFileEntryNames.Add(reader.ReadString());
                    }
                }
            }
            //ClothingTags
            {
                var count = reader.ReadInt32();
                if (count > 0)
                {
                    ClothingTags = new List<string>(count);
                    for (int i = 0; i < count; i++)
                    {
                        ClothingTags.Add(reader.ReadString());
                    }
                }
            }
            //HairFileEntryNames
            {
                var count = reader.ReadInt32();
                if (count > 0)
                {
                    HairFileEntryNames = new List<string>(count);
                    for (int i = 0; i < count; i++)
                    {
                        HairFileEntryNames.Add(reader.ReadString());
                    }
                }
            }
            //HairTags
            {
                var count = reader.ReadInt32();
                if (count > 0)
                {
                    HairTags = new List<string>(count);
                    for (int i = 0; i < count; i++)
                    {
                        HairTags.Add(reader.ReadString());
                    }
                }
            }
            //P0: 缓存有效性校验字段
            PackageSize = reader.ReadInt64();
            PackageWriteTimeUtc = reader.ReadInt64();
        }

		public void Write(BinaryWriter writer)
		{
            //FileEntryNames
            {
                var count = FileEntryNames?.Count ?? 0;
                writer.Write(count);
                if (count > 0)
                {
                    for (int i = 0; i < FileEntryNames.Count; i++)
                    {
						writer.Write(FileEntryNames[i]);
                    }
                }
            }
            //FileEntryLastWriteTimes
            {
                var count = FileEntryLastWriteTimes?.Count ?? 0;
                writer.Write(count);
                if (count > 0)
                {
                    for (int i = 0; i < FileEntryLastWriteTimes.Count; i++)
                    {
                        writer.Write(FileEntryLastWriteTimes[i]);
                    }
                }
            }
            //FileEntrySizes
            {
                var count = FileEntrySizes?.Count ?? 0;
                writer.Write(count);
                if (count > 0)
                {
                    for (int i = 0; i < FileEntrySizes.Count; i++)
                    {
                        writer.Write(FileEntrySizes[i]);
                    }
                }
            }
            //RecursivePackageDependencies
            {
                var count = RecursivePackageDependencies?.Count ?? 0;
                writer.Write(count);
                if (count > 0)
                {
                    for (int i = 0; i < RecursivePackageDependencies.Count; i++)
                    {
                        writer.Write(RecursivePackageDependencies[i]);
                    }
                }
            }

            //ClothingFileEntryNames
            {
                var count = ClothingFileEntryNames?.Count ?? 0;
                writer.Write(count);
                if (count > 0)
                {
                    for (int i = 0; i < ClothingFileEntryNames.Count; i++)
                    {
                        writer.Write(ClothingFileEntryNames[i]);
                    }
                }
            }
            //ClothingTags
            {
                var count = ClothingTags?.Count ?? 0;
                writer.Write(count);
                if (count > 0)
                {
                    for (int i = 0; i < ClothingTags.Count; i++)
                    {
                        writer.Write(ClothingTags[i]);
                    }
                }
            }
            //HairFileEntryNames
            {
                var count = HairFileEntryNames?.Count ?? 0;
                writer.Write(count);
                if (count > 0)
                {
                    for (int i = 0; i < HairFileEntryNames.Count; i++)
                    {
                        writer.Write(HairFileEntryNames[i]);
                    }
                }
            }
            //HairTags
            {
                var count = HairTags?.Count ?? 0;
                writer.Write(count);
                if (count > 0)
                {
                    for (int i = 0; i < HairTags.Count; i++)
                    {
                        writer.Write(HairTags[i]);
                    }
                }
            }
            //P0: 缓存有效性校验字段
            writer.Write(PackageSize);
            writer.Write(PackageWriteTimeUtc);
        }
    }

	public class VarPackage
	{
		public enum ReferenceVersionOption
		{
			Latest,
			Minimum,
			Exact
		}

		protected bool _enabled;
		public bool isNewestVersion;
		public bool isNewestEnabledVersion;
		protected string[] cacheFilePatterns = new string[2]
		{
			"*.vmi",
			"*.vam"
		};

		protected JSONClass jsonCache;

		protected VarFileEntry metaEntry;

		public bool invalid
		{
			get;
			protected set;
		}
		/// <summary>P1: 快速启动模式下因为「还没有缓存」被跳过的包。下次完整扫描会补上。</summary>
		public bool SkippedUncached
		{
			get;
			protected set;
		}
		public bool IsCorruptedArchive = false;
		public bool Enabled
		{
			get
			{
				return true;
			}

		}

		public bool PluginsAlwaysEnabled
		{
			get
			{
				return true;
			}
		}

		public bool PluginsAlwaysDisabled
		{
			get
			{
				return false;
			}
		}

		public float packProgress
		{
			get;
			protected set;
		}

		public bool IsUnpacking
		{
			get
			{
				return false;
			}
		}

		public bool IsRepacking
		{
			get
			{
				return false;
			}
		}

		public bool HasOriginalCopy
		{
			get
			{
				string path = Path + ".orig";
				return FileManager.FileExists(path);
			}
		}

		// 解压之后的形式称为simulated
		public bool IsSimulated
		{
			get { return false; }
		}

		ZipFile m_ZipFile;

		//A2: per-uid json 的写入攒批。首次全量扫描是 2783 次小文件写，
		//和 zip 读取、目录枚举交错在一起，比批量顺序写慢得多。
		static readonly List<KeyValuePair<string, string>> s_PendingCacheWrites = new List<KeyValuePair<string, string>>();
		const int MaxPendingCacheWrites = 128;

		//B2: 打开的 zip 只保留最近若干个。Scan 结束原本对所有包执行 ZipFile = zipFile，
		//等于让 2783 个包各挂一个 FileStream 和一份中央目录（粗估 100~200MB 与同量句柄）。
		static readonly LinkedList<VarPackage> s_OpenZipPackages = new LinkedList<VarPackage>();
		const int MaxOpenZipFiles = 32;
		int m_ZipPins;
		LinkedListNode<VarPackage> m_OpenZipNode;

		public ZipFile ZipFile
		{
			get
			{
				if (m_ZipFile == null)
				{
					FileStream file = File.Open(Path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Write | FileShare.Delete);
					m_ZipFile = new ZipFile(file);
					m_ZipFile.IsStreamOwner = true;
					TrackOpenZip();
				}
				else
				{
					TouchOpenZip();
				}
				return m_ZipFile;
			}
			protected set
			{
				m_ZipFile = value;
				if (value != null)
				{
					TrackOpenZip();
				}
				else
				{
					UntrackOpenZip();
				}
			}
		}

		//正在读条目的流会给包加 pin，淘汰时跳过，避免把还在读的 zip 关掉
		public void PinZipFile()
		{
			m_ZipPins++;
		}

		public void UnpinZipFile()
		{
			if (m_ZipPins > 0) m_ZipPins--;
		}

		void TrackOpenZip()
		{
			if (m_OpenZipNode != null)
			{
				s_OpenZipPackages.Remove(m_OpenZipNode);
			}
			m_OpenZipNode = s_OpenZipPackages.AddLast(this);
			TrimOpenZips();
		}

		void TouchOpenZip()
		{
			if (m_OpenZipNode == null)
			{
				m_OpenZipNode = s_OpenZipPackages.AddLast(this);
				return;
			}
			//这里不再 Trim：命中已有 zip 说明有人正在用它读条目，
			//此刻淘汰别人可能把外层协程正在遍历的包关掉。只在新建时淘汰。
			if (m_OpenZipNode != s_OpenZipPackages.Last)
			{
				s_OpenZipPackages.Remove(m_OpenZipNode);
				m_OpenZipNode = s_OpenZipPackages.AddLast(this);
			}
		}

		void UntrackOpenZip()
		{
			if (m_OpenZipNode != null)
			{
				s_OpenZipPackages.Remove(m_OpenZipNode);
				m_OpenZipNode = null;
			}
		}

		static void TrimOpenZips()
		{
			if (s_OpenZipPackages.Count <= MaxOpenZipFiles) return;
			LinkedListNode<VarPackage> node = s_OpenZipPackages.First;
			int guard = s_OpenZipPackages.Count;
			while (node != null && s_OpenZipPackages.Count > MaxOpenZipFiles && guard-- > 0)
			{
				LinkedListNode<VarPackage> next = node.Next;
				VarPackage package = node.Value;
				if (package.m_ZipPins == 0)
				{
					package.CloseZipFile();
				}
				node = next;
			}
		}

		void CloseZipFile()
		{
			UntrackOpenZip();
			if (m_ZipFile != null)
			{
				try
				{
					m_ZipFile.Close();
				}
				catch (Exception ex)
				{
					LogUtil.LogWarning("var_browser: failed to close zip " + Path + ": " + ex.Message);
				}
				m_ZipFile = null;
			}
		}

		static void QueueCacheWrite(string path, string json)
		{
			s_PendingCacheWrites.Add(new KeyValuePair<string, string>(path, json));
			if (s_PendingCacheWrites.Count >= MaxPendingCacheWrites)
			{
				FlushPendingCacheWrites();
			}
		}

		public static void FlushPendingCacheWrites()
		{
			if (s_PendingCacheWrites.Count == 0) return;
			int failed = 0;
			for (int i = 0; i < s_PendingCacheWrites.Count; i++)
			{
				KeyValuePair<string, string> item = s_PendingCacheWrites[i];
				try
				{
					File.WriteAllText(item.Key, item.Value);
				}
				catch (Exception ex)
				{
					failed++;
					if (failed == 1)
					{
						LogUtil.LogWarning("var_browser: failed to write package cache " + item.Key + ": " + ex.Message);
					}
				}
			}
			s_PendingCacheWrites.Clear();
		}

		public string Uid
		{
			get;
			protected set;
		}

		string m_UidLowerInvariant;
		public string UidLowerInvariant
		{
			get
			{
				if (m_UidLowerInvariant == null)
				{
					m_UidLowerInvariant = this.Uid.ToLowerInvariant();
				}
				return m_UidLowerInvariant;
			}
		}

		public string Path
		{
			get;
			protected set;
		}
		public bool IsInstalled()
        {
			return Path.StartsWith("AddonPackages/");
		}

		public string RelativePath;
		public VarPackageGroup Group
		{
			get;
			protected set;
		}

		public string Name
		{
			get;
			protected set;
		}

		public int Version
		{
			get;
			protected set;
		}

		public ReferenceVersionOption StandardReferenceVersionOption
		{
			get;
			protected set;
		}

		public ReferenceVersionOption ScriptReferenceVersionOption
		{
			get;
			protected set;
		}

		public DateTime LastWriteTime
		{
			get;
			protected set;
		}
		public DateTime CreationTime
		{
			get;
			protected set;
		}

		public long Size
		{
			get;
			protected set;
		}

		//C: 缓存命中时不再为每个条目建 VarFileEntry（2780 个包 × 约 200 条 = 55 万个对象），
		//只记住缓存里的名字/时间/大小，第一次真正需要时再建。
		List<VarFileEntry> m_FileEntries;
		SerializableVarPackage m_LazyPayload;
		Dictionary<string, string> m_ClothingTagMap;
		Dictionary<string, string> m_HairTagMap;
		Dictionary<string, int> m_EntryIndex;
		// 0.18.28: 按需单条构造用的条目缓存与名字索引（不展开整包）
		Dictionary<string, VarFileEntry> m_EntryCache;
		Dictionary<string, int> m_LazyNameIndex;

		public List<VarFileEntry> FileEntries
		{
			get
			{
				EnsureFileEntries();
				return m_FileEntries;
			}
			protected set
			{
				m_FileEntries = value;
			}
		}

		/// <summary>条目是否已经真正建出来；false 表示还在用缓存里的原始数组。</summary>
		public bool EntriesMaterialized
		{
			get { return m_LazyPayload == null; }
		}

		public int CachedEntryCount
		{
			get
			{
				if (m_LazyPayload != null && m_LazyPayload.FileEntryNames != null) return m_LazyPayload.FileEntryNames.Count;
				return m_FileEntries != null ? m_FileEntries.Count : 0;
			}
		}

		public string CachedEntryName(int index)
		{
			if (m_LazyPayload != null && m_LazyPayload.FileEntryNames != null) return m_LazyPayload.FileEntryNames[index];
			return m_FileEntries != null ? m_FileEntries[index].InternalPath : null;
		}

		/// <summary>
		/// 0.18.30: 只读缓存里的条目信息（不展开整包、不打开 zip），给被删包的缓存清理用。
		/// </summary>
		public bool TryGetCachedEntryInfo(int index, out string name, out long size, out DateTime lastWriteTime)
		{
			name = null;
			size = 0L;
			lastWriteTime = default(DateTime);
			SerializableVarPackage payload = m_LazyPayload;
			if (payload != null)
			{
				if (payload.FileEntryNames == null || index < 0 || index >= payload.FileEntryNames.Count) return false;
				if (payload.FileEntrySizes == null || payload.FileEntryLastWriteTimes == null
					|| index >= payload.FileEntrySizes.Count || index >= payload.FileEntryLastWriteTimes.Count) return false;
				try
				{
					lastWriteTime = ParseCachedFileTime(payload.FileEntryLastWriteTimes[index]);
				}
				catch
				{
					return false;
				}
				name = payload.FileEntryNames[index];
				size = payload.FileEntrySizes[index];
				return true;
			}
			if (m_FileEntries != null && index >= 0 && index < m_FileEntries.Count)
			{
				VarFileEntry entry = m_FileEntries[index];
				name = entry.InternalPath;
				size = entry.Size;
				lastWriteTime = entry.LastWriteTime;
				return true;
			}
			return false;
		}

		/// <summary>按包内路径查条目，必要时现场建出全部条目并建索引。</summary>
		public VarFileEntry FindEntry(string internalPath)
		{
			lock (FileManager.IndexLock) { return FindEntryLocked(internalPath); }
		}
		VarFileEntry FindEntryLocked(string internalPath)
		{
			if (internalPath == null) return null;
			EnsureFileEntries();
			if (m_EntryIndex == null)
			{
				m_EntryIndex = new Dictionary<string, int>(m_FileEntries.Count);
				for (int i = 0; i < m_FileEntries.Count; i++) m_EntryIndex[m_FileEntries[i].InternalPath] = i;
			}
			int index;
			return m_EntryIndex.TryGetValue(internalPath, out index) ? m_FileEntries[index] : null;
		}

		/// <summary>
		/// 0.18.28: 按需单条构造。已物化则走 FindEntry；未物化时只从缓存数组里取这一条，
		/// 不展开整包。同一 internalPath 始终返回同一个对象（m_EntryCache 复用）。
		/// </summary>
		public VarFileEntry FindEntryFromCache(string internalPath)
		{
			if (internalPath == null) return null;
			lock (FileManager.IndexLock)
			{
				if (m_FileEntries != null)
				{
					return FindEntryLocked(internalPath);
				}
				if (m_EntryCache != null)
				{
					VarFileEntry cached;
					if (m_EntryCache.TryGetValue(internalPath, out cached))
					{
						return cached;
					}
				}
				SerializableVarPackage payload = m_LazyPayload;
				if (payload == null || payload.FileEntryNames == null)
				{
					return FindEntryLocked(internalPath);
				}
				if (m_LazyNameIndex == null)
				{
					m_LazyNameIndex = new Dictionary<string, int>(payload.FileEntryNames.Count);
					for (int i = 0; i < payload.FileEntryNames.Count; i++)
					{
						m_LazyNameIndex[payload.FileEntryNames[i]] = i;
					}
				}
				int idx;
				if (!m_LazyNameIndex.TryGetValue(internalPath, out idx))
				{
					return null;
				}
				if (payload.FileEntrySizes == null || payload.FileEntryLastWriteTimes == null
					|| idx >= payload.FileEntrySizes.Count || idx >= payload.FileEntryLastWriteTimes.Count)
				{
					return FindEntryLocked(internalPath);
				}
				DateTime time;
				try
				{
					time = ParseCachedFileTime(payload.FileEntryLastWriteTimes[idx]);
				}
				catch
				{
					return FindEntryLocked(internalPath);
				}
				VarFileEntry entry = new VarFileEntry(this, internalPath, time, payload.FileEntrySizes[idx]);
				if (m_EntryCache == null)
				{
					m_EntryCache = new Dictionary<string, VarFileEntry>();
				}
				m_EntryCache[internalPath] = entry;
				return entry;
			}
		}

		void EnsureFileEntries()
		{
			lock (FileManager.IndexLock) { EnsureFileEntriesLocked(); }
		}
		void EnsureFileEntriesLocked()
		{
			if (m_FileEntries == null) m_FileEntries = new List<VarFileEntry>();
			SerializableVarPackage payload = m_LazyPayload;
			if (payload == null) return;
			m_LazyPayload = null;
			m_LazyNameIndex = null;
			if (payload.FileEntryNames == null) return;
			for (int i = 0; i < payload.FileEntryNames.Count; i++)
			{
				string item = payload.FileEntryNames[i];
				VarFileEntry entry;
				if (m_EntryCache == null || !m_EntryCache.TryGetValue(item, out entry))
				{
					entry = new VarFileEntry(this, item, ParseCachedFileTime(payload.FileEntryLastWriteTimes[i]), payload.FileEntrySizes[i]);
					if (m_EntryCache != null)
					{
						m_EntryCache[item] = entry;
					}
				}
				m_FileEntries.Add(entry);
				if (item == "meta.json") metaEntry = entry;
			}
			if (payload.ClothingFileEntryNames != null && payload.ClothingFileEntryNames.Count > 0)
			{
				ClothingFileEntries = new List<VarFileEntry>();
				for (int i = 0; i < payload.ClothingFileEntryNames.Count; i++)
				{
					VarFileEntry entry = FindEntry(payload.ClothingFileEntryNames[i]);
					if (entry != null) ClothingFileEntries.Add(entry);
				}
			}
			if (payload.HairFileEntryNames != null && payload.HairFileEntryNames.Count > 0)
			{
				HairFileEntries = new List<VarFileEntry>();
				for (int i = 0; i < payload.HairFileEntryNames.Count; i++)
				{
					VarFileEntry entry = FindEntry(payload.HairFileEntryNames[i]);
					if (entry != null) HairFileEntries.Add(entry);
				}
			}
			ApplyTagMaps();
			//0.18.20: 物化后补登记全局索引（否则列表会漏掉这些条目）
			FileManager.RegisterMaterializedEntries(this);
		}

		void ApplyTagMaps()
		{
			if (m_FileEntries == null) return;
			for (int i = 0; i < m_FileEntries.Count; i++)
			{
				VarFileEntry entry = m_FileEntries[i];
				string tag;
				if (m_ClothingTagMap != null && m_ClothingTagMap.TryGetValue(entry.InternalPath, out tag))
				{
					entry.ClothingTags = SplitTagList(tag);
				}
				if (m_HairTagMap != null && m_HairTagMap.TryGetValue(entry.InternalPath, out tag))
				{
					entry.HairTags = SplitTagList(tag);
				}
			}
		}

		static List<string> SplitTagList(string tag)
		{
			List<string> list = new List<string>();
			string[] splits = tag.Split(',');
			for (int i = 0; i < splits.Length; i++)
			{
				string t = splits[i].Trim();
				if (!string.IsNullOrEmpty(t)) list.Add(t);
			}
			return list;
		}

		/// <summary>把「条目名 → 标签串」建成字典，同时登记标签频次；不遍历条目对象。</summary>
		void BuildTagMap(bool clothing)
		{
			List<string> names = clothing ? ClothingFileEntryNames : HairFileEntryNames;
			List<string> tags = clothing ? ClothingTags : HairTags;
			if (names == null || tags == null || names.Count == 0) return;
			Dictionary<string, string> map = new Dictionary<string, string>(names.Count);
			for (int i = 0; i < names.Count && i < tags.Count; i++) map[names[i]] = tags[i];
			if (clothing) m_ClothingTagMap = map; else m_HairTagMap = map;
			foreach (KeyValuePair<string, string> pair in map)
			{
				string[] splits = pair.Value.Split(',');
				for (int i = 0; i < splits.Length; i++)
				{
					string t = splits[i].Trim();
					if (string.IsNullOrEmpty(t)) continue;
					if (clothing)
					{
						TagRegistry.RegisterClothing(t);
						if (!TagFilter.AllClothingTags.Contains(t)) TagFilter.ClothingUnknownTags.Add(t);
					}
					else
					{
						TagRegistry.RegisterHair(t);
						if (!TagFilter.AllHairTags.Contains(t)) TagFilter.HairUnknownTags.Add(t);
					}
				}
			}
		}
		public List<VarFileEntry> ClothingFileEntries
		{
			get;
			protected set;
		}
		public List<VarFileEntry> HairFileEntries
		{
			get;
			protected set;
		}
		public string Description
		{
			get;
			protected set;
		}

		public string Credits
		{
			get { return null; }
		}

		public string Instructions
		{
			get { return null; }
		}

		public string PromotionalLink
		{
			get;
			protected set;
		}
		public List<string> PackageDependencies
		{
			get;
			protected set;
		}

		//是否确认过所有的missing
		public bool MissingDependenciesChecked = false;
		public bool Scaned = false;
		public List<string> RecursivePackageDependencies;
		public List<string> ClothingFileEntryNames;
		public List<string> ClothingTags;
		public List<string> HairFileEntryNames;
		public List<string> HairTags;
		public bool HasMissingDependencies
		{
			get;
			protected set;
		}

		// v0.18.6: 冷启动扫描的阶段耗时统计，只用于日志诊断，不影响逻辑。

		public HashSet<string> PackageDependenciesMissing
		{
			get;
			protected set;
		}

		public List<VarPackage> PackageDependenciesResolved
		{
			get;
			protected set;
		}

		public bool HadReferenceIssues
		{
			get;
			protected set;
		}
		public bool IsOnHub
		{
			get
			{
				if (HubBrowse.singleton != null)
				{
					string packageHubResourceId = HubBrowse.singleton.GetPackageHubResourceId(Uid);
					if (packageHubResourceId != null)
					{
						return true;
					}
				}
				return false;
			}
		}
		public string Creator
		{
			get;
			protected set;
		}
		public VarPackage(string uid, string path, VarPackageGroup group, string creator, string name, int version)
		{
			Uid = uid;//VAM_GS.Yinping_1_3.2 这种形式
			Path = path.Replace('\\', '/');//AllPackages/ReignMocap.RM-ActiveMaleSex.1.var 这种形式

			if (Path.StartsWith("AddonPackages/"))
				RelativePath = this.Path.Substring("AddonPackages/".Length);
			else if (Path.StartsWith("AllPackages/"))
				RelativePath = this.Path.Substring("AllPackages/".Length);
			else
				LogUtil.LogError("wrong path:"+Path);

			//Debug.Log("VarPackage " + Path+" "+ Uid+ " "+ name);
			Name = name;
			Group = group;
			//GroupName = group.Name;
			Creator = creator;

			Version = version;
			HadReferenceIssues = false;

			//PackageDependencies = new List<string>();
			//PackageDependenciesMissing = new HashSet<string>();
			//PackageDependenciesResolved = new List<VarPackage>();
			if (FileManager.debug)
			{
				//Debug.Log("New package\n Uid: " + Uid + "\n Path: " + Path + "\n FullPath: " + FullPath + "\n SlashPath: " + SlashPath + "\n Name: " + Name + "\n GroupName: " + GroupName + "\n Creator: " + Creator + "\n Version: " + Version);
			}
		}

		// P0: 缓存里的文件时间统一按 FileTime(UTC) 数字字符串保存，不再依赖系统区域设置
		protected static DateTime ParseCachedFileTime(string value)
		{
			long fileTime;
			if (!string.IsNullOrEmpty(value) && long.TryParse(value, out fileTime) && fileTime > 0)
			{
				return DateTime.FromFileTimeUtc(fileTime).ToLocalTime();
			}
			DateTime parsed;
			if (!string.IsNullOrEmpty(value) && DateTime.TryParse(value, out parsed))
			{
				return parsed;
			}
			return DateTime.Now;
		}

		// P0: 旧缓存没有校验字段，补写一次并落盘，下次启动就能走正常的有效性校验
		protected void UpgradeCacheValidation(SerializableVarPackage cache, string cacheJson)
		{
			try
			{
				cache.PackageSize = Size;
				cache.PackageWriteTimeUtc = LastWriteTime.ToFileTimeUtc();
				File.WriteAllText(cacheJson, JsonUtility.ToJson(cache));
			}
			catch (Exception ex)
			{
				LogUtil.LogWarning("var_browser: failed to upgrade package cache " + cacheJson + ": " + ex.Message);
			}
		}

		protected void SyncEnabled()
		{
			// P0: 恢复 .disabled 机制（原来被注释成恒 true，导致 xxx.var.disabled 永远无法禁用）
			_enabled = !FileManager.FileExists(Path + ".disabled");
		}

		public void Delete()
		{
			CloseZipFile();
			if (File.Exists(Path))
			{
				FileManager.DeleteFile(Path);
			}
			else if (Directory.Exists(Path))
			{
				FileManager.DeleteDirectory(Path, true);
			}
			string path = Path + ".disabled";
			if (File.Exists(path))
			{
				FileManager.DeleteFile(path);
			}
			FileManager.Refresh();
		}

		public void RestoreFromOriginal()
		{
			string text = Path + ".orig";
			if (!FileManager.FileExists(text))
			{
				return;
			}
			if (FileManager.DirectoryExists(Path))
			{
				FileManager.DeleteDirectory(Path, true);
			}
			else if (FileManager.FileExists(Path))
			{
				CloseZipFile();
				FileManager.DeleteFile(Path);
			}
			FileManager.MoveFile(text, Path);
		}
		public bool HasMatchingDirectories(string dir)
		{
			return false;
		}

		public void FindFiles(string dir, string pattern, List<FileEntry> foundFiles)
		{
			string pattern2 = "^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$";
			foreach (VarFileEntry fileEntry in FileEntries)
			{
				if (fileEntry.InternalPath.StartsWith(dir) && Regex.IsMatch(fileEntry.Name, pattern2))
				{
					foundFiles.Add(fileEntry);
				}
			}
		}

		public void OpenOnHub()
		{
			if (var_browser.HubBrowse.singleton != null)
			{
				string packageHubResourceId = var_browser.HubBrowse.singleton.GetPackageHubResourceId(Uid);
				if (packageHubResourceId != null)
				{
					var_browser.HubBrowse.singleton.OpenDetail(packageHubResourceId);
				}
			}
		}

		public void Dispose()
		{
			CloseZipFile();
		}

		public void SyncJSONCache()
		{
		}
		public void Scan()
		{
			Scan(false);
		}

		/// <summary>
		/// P1: skipUncached 用于「快速启动」。缓存缺失时不去解压扫描，只把包标记成待缓存后返回，
		/// 这样启动阶段不会有任何 zip 解析；用户点一次刷新（不带这个标志）就会补全。
		/// 与 invalid 的区别：这不是坏包，只是还没扫描。
		/// </summary>
		public void Scan(bool skipUncached)
		{
			if (Scaned) return;
			FileEntries = new List<VarFileEntry>();
			m_LazyPayload = null;
			m_EntryIndex = null;
			m_EntryCache = null;
			m_LazyNameIndex = null;
			m_ClothingTagMap = null;
			m_HairTagMap = null;
			//ClothingFileEntries = new List<VarFileEntry>();
			//HairFileEntries = new List<VarFileEntry>();
			SyncEnabled();
			bool flag = false;
			if (File.Exists(Path))
			{
				ZipFile zipFile = null;
                try
                {
                    FileInfo fileInfo = new FileInfo(Path);
                    LastWriteTime = fileInfo.LastWriteTime;
					//new to old的排序按文件创建时间来排序
					CreationTime = fileInfo.CreationTime;
					Size = fileInfo.Length;

					metaEntry = null;
					bool cacheUsed = false;
					string cacheJson = CachePaths.PackageCacheJson(this.Uid);
					if (File.Exists(cacheJson))
					{
							SerializableVarPackage vp = VarPackageMgr.singleton.TryGetCache(this.Uid);
	                        if (vp == null)
	                        {
								string text = File.ReadAllText(cacheJson);
								vp = JsonUtility.FromJson<SerializableVarPackage>(text);
							}

						// P0: 命中缓存前先校验 .var 的 Size 与时间戳，文件被替换后不能继续用旧缓存
						// 0.15 及更早写出的缓存没有这两个字段，读出来是 0：先按旧行为信任一次，顺手把字段补写回去，
						// 否则升级后第一次启动会把所有包重新解压扫一遍（几千个包时非常慢）
						long actualWriteTimeUtc = LastWriteTime.ToFileTimeUtc();
						bool legacyCache = vp != null && vp.FileEntryNames != null && vp.PackageSize == 0L && vp.PackageWriteTimeUtc == 0L;
						// 0.18.27: 旧缓存写的是本地 FileTime（比 UTC 多一个时区偏移），
						// size 一致且时间差在 ±14 小时内视为旧格式，升级写回，不再每次重扫。
						bool legacyTimezoneCache = !legacyCache && vp != null && vp.FileEntryNames != null
							&& vp.PackageSize == Size
							&& Math.Abs(vp.PackageWriteTimeUtc - actualWriteTimeUtc) <= 14L * 3600L * 10000000L;
						// 0.18.27: 缓存的写入时间在不同版本/时区下不可靠（旧版存的是本地 FileTime），
						// 改用文件系统时间判断：缓存 json 比 .var 新才信任；包更新后 .var 更新，
						// 缓存自然失效、自动重扫，不需要手动删缓存。
						bool cacheFileNewer = false;
						try
						{
							FileInfo cacheInfo = new FileInfo(cacheJson);
							FileInfo varInfo = new FileInfo(Path);
							cacheFileNewer = cacheInfo.Exists && varInfo.Exists && cacheInfo.LastWriteTimeUtc >= varInfo.LastWriteTimeUtc;
						}
						catch
						{
						}
						bool cacheMatches = vp != null && vp.FileEntryNames != null && cacheFileNewer
							&& (legacyCache || legacyTimezoneCache || (Size > 0L && vp.PackageSize == Size));
						if (!cacheMatches)
						{
							LogUtil.Log("var_browser: package cache stale, rescanning " + Path);
						}
						else
						{
							if (legacyCache || legacyTimezoneCache)
							{
								UpgradeCacheValidation(vp, cacheJson);
							}
							if (vp.FileEntryNames != null)
							{
								this.ClothingFileEntryNames = vp.ClothingFileEntryNames;
								this.ClothingTags = vp.ClothingTags;
								this.HairFileEntryNames = vp.HairFileEntryNames;
								this.HairTags = vp.HairTags;
								this.RecursivePackageDependencies = vp.RecursivePackageDependencies;
								//C: 只挂原始数组，条目等真正要浏览这个包时再建
								m_LazyPayload = vp;
								bool hasMeta = false;
								for (int i = 0; i < vp.FileEntryNames.Count; i++)
								{
									if (vp.FileEntryNames[i] == "meta.json") { hasMeta = true; break; }
								}
								if (hasMeta) flag = true;
								cacheUsed = hasMeta;
							}
						}
					}
					if (!cacheUsed)
					{
						// P1: 快速启动。没有可用缓存就直接退出，不解压、不建 FileEntries。
						// 不能设 Scaned，也不能设 invalid —— 等用户刷新时再完整扫描。
						if (skipUncached)
						{
							SkippedUncached = true;
							return;
						}
						FileStream file = File.Open(Path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Write | FileShare.Delete);
						zipFile = new ZipFile(file);
						zipFile.IsStreamOwner = true;
						HashSet<string> set = new HashSet<string>();
						IEnumerator enumerator = zipFile.GetEnumerator();
						try
						{
							while (enumerator.MoveNext())
							{
								ZipEntry zipEntry = (ZipEntry)enumerator.Current;
								if (zipEntry.IsFile)
								{
									string entryName = zipEntry.Name;
									if (entryName.EndsWith(".json"))
									{
										if (zipEntry.Name == "meta.json")
										{
											VarFileEntry varFileEntry = new VarFileEntry(this, zipEntry.Name, zipEntry.DateTime, zipEntry.Size);
											FileEntries.Add(varFileEntry);
											if (zipEntry.Name == "meta.json")
											{
												metaEntry = varFileEntry;
											}
										}
										else
										{
											string entry = entryName.Substring(0, entryName.Length - 5) + ".jpg";
											if (!set.Contains(entry))
											{
												ZipEntry jpgEntry = zipFile.GetEntry(entry);
												if (jpgEntry != null)
												{
													VarFileEntry varFileEntry = new VarFileEntry(this, zipEntry.Name, zipEntry.DateTime, zipEntry.Size);
													FileEntries.Add(varFileEntry);
													VarFileEntry varFileEntry2 = new VarFileEntry(this, jpgEntry.Name, jpgEntry.DateTime, jpgEntry.Size);
													FileEntries.Add(varFileEntry2);

													set.Add(entry);

												}
											}
										}
									}
									else if (entryName.EndsWith(".vap"))
									{
										string entry = entryName.Substring(0, entryName.Length - 4) + ".jpg";
										if (!set.Contains(entry))
										{
											ZipEntry jpgEntry = zipFile.GetEntry(entry);
											if (jpgEntry != null)
											{
												VarFileEntry varFileEntry = new VarFileEntry(this, zipEntry.Name, zipEntry.DateTime, zipEntry.Size);
												FileEntries.Add(varFileEntry);
												VarFileEntry varFileEntry2 = new VarFileEntry(this, jpgEntry.Name, jpgEntry.DateTime, jpgEntry.Size);
												FileEntries.Add(varFileEntry2);
												set.Add(entry);
											}
										}
									}
									else if (entryName.EndsWith(".vam"))
									{
										string entry = entryName.Substring(0, entryName.Length - 4) + ".jpg";
										if (!set.Contains(entry))
										{
											ZipEntry jpgEntry = zipFile.GetEntry(entry);
											if (jpgEntry != null)
											{
												VarFileEntry varFileEntry = new VarFileEntry(this, zipEntry.Name, zipEntry.DateTime, zipEntry.Size);
												FileEntries.Add(varFileEntry);
												VarFileEntry varFileEntry2 = new VarFileEntry(this, jpgEntry.Name, jpgEntry.DateTime, jpgEntry.Size);
												FileEntries.Add(varFileEntry2);
												set.Add(entry);

												if(zipEntry.Name.StartsWith("Custom/Clothing/"))
                                                {
                                                    if (ClothingFileEntries == null)
                                                        ClothingFileEntries = new List<VarFileEntry>();
                                                    ClothingFileEntries.Add(varFileEntry);
												}
												if (zipEntry.Name.StartsWith("Custom/Hair/"))
												{
													if (HairFileEntries == null)
														HairFileEntries = new List<VarFileEntry>();
													HairFileEntries.Add(varFileEntry);
												}
											}
										}
									}
									//变形的数量太多了，2000多个包居然有8w多个变形
									//else if (entryName.EndsWith(".vmi"))
         //                           {
									//	VarFileEntry varFileEntry = new VarFileEntry(this, zipEntry.Name, zipEntry.DateTime, zipEntry.Size);
									//	FileEntries.Add(varFileEntry);
									//}
									else if (entryName.EndsWith(".assetbundle"))
									{
										VarFileEntry varFileEntry = new VarFileEntry(this, zipEntry.Name, zipEntry.DateTime, zipEntry.Size);
										FileEntries.Add(varFileEntry);
										//liu修改  增加资产预览图片
										string entry = entryName.Substring(0, entryName.Length - 12) + ".jpg";
										//SuperController.LogMessage("assetbundle:"+ entry);
										if (!set.Contains(entry))
										{
											ZipEntry jpgEntry = zipFile.GetEntry(entry);
											if (jpgEntry != null)
											{

												VarFileEntry varFileEntry2 = new VarFileEntry(this, jpgEntry.Name, jpgEntry.DateTime, jpgEntry.Size);
												FileEntries.Add(varFileEntry2);
												set.Add(entry);
											}
										}
									}
								}
							}
						}
						finally
						{
							IDisposable disposable;
							if ((disposable = (enumerator as IDisposable)) != null)
							{
								disposable.Dispose();
							}
						}

						if (metaEntry != null)
						{
							flag = true;
						}
						ZipFile = zipFile;
						DumpVarPackage();
					}
				}

                catch (Exception ex)
                {
                    zipFile?.Close();
					LogUtil.LogError("Exception during zip file scan of " + Path + ": " + ex);
                }
            }
			if (!flag)
			{
				invalid = true;
			}
			else
			{
				SyncJSONCache();
			}

			//C: 标签按「名字 → 标签」映射处理，不再遍历条目对象
			BuildTagMap(true);
			BuildTagMap(false);
			ApplyTagMaps();
			Scaned = true;
		}
        //void FixVarName(string createName, string packageName)
        //{
        //    string uid = createName + "." + packageName + "." + Version;
			
        //    if (this.Uid != uid)
        //    {
        //        this.Uid = uid;
        //        fixUid = true;
        //    }
        //}
        void DumpVarPackage()
		{
			SerializableVarPackage svp = new SerializableVarPackage();
			List<string> clothingFileList = null;
			List<string> clothingTags = null;
            if (ClothingFileEntries != null)
            {
				clothingFileList = new List<string>();
				clothingTags = new List<string>();
				foreach (var item in ClothingFileEntries)
				{
					try
					{
						using (VarFileEntryStreamReader varFileEntryStreamReader = new VarFileEntryStreamReader(item))
						{
							string aJSON = varFileEntryStreamReader.ReadToEnd();
							JSONClass asObject = JSON.Parse(aJSON).AsObject;
							if (asObject != null)
							{
								if (asObject["tags"] != null)
								{
									string tag = asObject["tags"];
									tag = tag.Trim();
									if (!string.IsNullOrEmpty(tag))
									{
										clothingFileList.Add(item.InternalPath);
										clothingTags.Add(tag.ToLowerInvariant());
									}
								}
							}
						}
					}
					catch (Exception ex)
					{
						LogUtil.LogError("DumpVarPackage ClothingFileEntries " + ex.ToString());
					}
				}
			}

			List<string> hairFileList = null;
			List<string> hairTags = null;
            if (HairFileEntries != null)
            {
				hairFileList = new List<string>();
				hairTags = new List<string>();
				foreach (var item in HairFileEntries)
				{
					try
					{
						using (VarFileEntryStreamReader varFileEntryStreamReader = new VarFileEntryStreamReader(item))
						{
							string aJSON = varFileEntryStreamReader.ReadToEnd();
							JSONClass asObject = JSON.Parse(aJSON).AsObject;
							if (asObject != null)
							{
								if (asObject["tags"] != null)
								{
									string tag = asObject["tags"];
									tag = tag.Trim();
									if (!string.IsNullOrEmpty(tag))
									{
										hairFileList.Add(item.InternalPath);
										hairTags.Add(tag.ToLowerInvariant());
									}
								}
							}
						}
					}
					catch (Exception ex)
					{
						LogUtil.LogError("DumpVarPackage HairFileEntries " + ex.ToString());
					}
				}
			}


			if (metaEntry != null)
			{
				try
				{
					using (VarFileEntryStreamReader varFileEntryStreamReader = new VarFileEntryStreamReader(metaEntry))
					{
						string aJSON = varFileEntryStreamReader.ReadToEnd();
						JSONClass asObject = JSON.Parse(aJSON).AsObject;
						if (asObject != null)
						{
                            HashSet<string> depends = new HashSet<string>();
							//查找依赖
							GetDependenciesRecursive(asObject, depends);
							HashSet<string> scripts = new HashSet<string>();

							svp.RecursivePackageDependencies = depends.ToList();
						}
					}
				}
				catch (Exception ex3)
				{
					LogUtil.LogError("DumpVarPackage " + ex3.ToString());
				}
			}

			List<string> list1 = new List<string>();
			List<string> list2 = new List<string>();
			List<long> list3 = new List<long>();
			foreach (var item in FileEntries)
			{
				list1.Add(item.InternalPath);
				// P0: 用 FileTime(UTC) 存时间戳，避免 ToString()/Parse 受系统区域设置影响
				list2.Add(item.LastWriteTime.ToFileTimeUtc().ToString());
				list3.Add(item.Size);
			}
			svp.FileEntryNames = list1;//.ToArray();
			svp.FileEntryLastWriteTimes = list2;//.ToArray();
			svp.FileEntrySizes = list3;//.ToArray();
			// P0: 记录 .var 本身的大小与时间戳，供下次命中缓存时校验
			svp.PackageSize = Size;
			svp.PackageWriteTimeUtc = LastWriteTime.ToFileTimeUtc();
			if (clothingFileList != null && clothingFileList.Count > 0)
                svp.ClothingFileEntryNames = clothingFileList;//.ToArray();
			if (clothingTags != null && clothingTags.Count > 0)
                svp.ClothingTags = clothingTags;//.ToArray();
			if (hairFileList != null && hairFileList.Count > 0)
                svp.HairFileEntryNames = hairFileList;//.ToArray();
			if (hairTags != null && hairTags.Count > 0)
                svp.HairTags = hairTags;//.ToArray();

			this.RecursivePackageDependencies = svp.RecursivePackageDependencies;
			this.ClothingFileEntryNames = svp.ClothingFileEntryNames;
			this.ClothingTags = svp.ClothingTags;
			this.HairFileEntryNames = svp.HairFileEntryNames;
			this.HairTags = svp.HairTags;

			string json = JsonUtility.ToJson(svp);

			string folder = CachePaths.PackageCacheDir;
			if (!Directory.Exists(folder))
				Directory.CreateDirectory(folder);

			QueueCacheWrite(folder + "/" + this.Uid + ".json", json);
		}

		protected void FindMissingDependenciesRecursive(JSONClass jc)
		{
			JSONClass asObject = jc["dependencies"].AsObject;
			if (asObject != null)
			{
				foreach (string key in asObject.Keys)
				{
					VarPackage package = FileManager.GetPackage(key);
					if (package == null)
					{
						HasMissingDependencies = true;
						PackageDependenciesMissing.Add(key);
					}
					JSONClass asObject2 = asObject[key].AsObject;
					if (asObject2 != null)
					{
						FindMissingDependenciesRecursive(asObject2);
					}
				}
			}
		}
		void GetDependenciesRecursive(JSONClass jc, HashSet<string> depends)
		{
			JSONClass asObject = jc["dependencies"].AsObject;
			if (asObject != null)
			{
				foreach (string key in asObject.Keys)
				{
					depends.Add(key);
					JSONClass asObject2 = asObject[key].AsObject;
					if (asObject2 != null)
					{
						GetDependenciesRecursive(asObject2, depends);
					}
				}
			}
		}
		public bool InstallRecursive()
		{
			bool flag = false;
			bool dirty= InstallSelf();
			if (dirty) flag = true;
			
			//string linkvar = "AddonPackages/" + this.Uid + ".var";
            if (this.RecursivePackageDependencies != null)
            {
				foreach (var key in this.RecursivePackageDependencies)
				{
					VarPackage package = FileManager.GetPackage(key);
					if (package != null)
					{
						bool dirty2= package.InstallSelf();
						if (dirty2) flag = true;
					}
				}
			}
			if(flag)
				return true;
			return false;
		}
		public bool InstallSelf()
		{
			lock (FileManager.IndexLock) { return InstallSelfLocked(); }
		}
		bool InstallSelfLocked()
		{
			if (!this.Path.StartsWith("AllPackages/")) return false;

			string linkvar ="AddonPackages"+ this.Path.Substring("AllPackages".Length);
			if (File.Exists(linkvar)) return false;
			if (Directory.Exists(linkvar))//有可能存在同名文件夹
            {
				LogUtil.LogError("InstallSelf " + this.Path+" exist directory with same name");
				return false;
			}

			//移动文件
			string dir = System.IO.Path.GetDirectoryName(linkvar);
			if (!Directory.Exists(dir))
				Directory.CreateDirectory(dir);

			//Fix 1: 移动前先关掉我们自己持有的 zip 句柄。
			//否则旧对象还挂着这个文件的流，后续扫描/卸载可能读到移动前的旧路径状态。
			CloseZipFile();
			string oldPath = this.Path;
			try
			{
				File.Move(this.Path, linkvar);
			}
			catch (Exception ex)
			{
				LogUtil.LogWarning("[var browser] install move failed: " + this.Path + " -> " + linkvar + " : " + ex.Message);
				return false;
			}
			// 0.18.27: 立刻更新 Path/RelativePath，IsInstalled() 不再看旧路径（按钮点一次就变蓝）
			this.Path = linkvar.Replace('\\', '/');
			if (this.Path.StartsWith("AddonPackages/"))
			{
				this.RelativePath = this.Path.Substring("AddonPackages/".Length);
			}
			// 0.18.28: 同步 packagesByPath 索引，GetPackage(path) 不会查不到新路径
			FileManager.ReindexPackagePath(oldPath, this);
			FileInfo info = new FileInfo(linkvar);
			if (info != null)
				info.Refresh();
			return true;
		}
		public bool UninstallSelf()
        {
			lock (FileManager.IndexLock) { return UninstallSelfLocked(); }
        }
		bool UninstallSelfLocked()
        {
			if (!this.Path.StartsWith("AddonPackages/"))
            {
				LogUtil.LogError("Uninstall From AddonPackages "+this.Path);
				return false;
            }
			string linkvar = "AllPackages" + this.Path.Substring("AddonPackages".Length);
			if (File.Exists(linkvar))
            {
				LogUtil.LogError("Uninstall From AddonPackages Exists "+this.Path);
				return false;
			}
			//移动文件
			string dir = System.IO.Path.GetDirectoryName(linkvar);
			if (!Directory.Exists(dir))
				Directory.CreateDirectory(dir);
			//Fix 1: 同 InstallSelf，移动前释放文件句柄
			CloseZipFile();
			string oldPath = this.Path;
			try
			{
				File.Move(this.Path, linkvar);
			}
			catch (Exception ex)
			{
				LogUtil.LogWarning("[var browser] uninstall move failed: " + this.Path + " -> " + linkvar + " : " + ex.Message);
				return false;
			}
			// 0.18.27: 同步更新路径，卸载后 IsInstalled() 立即变 false
			this.Path = linkvar.Replace('\\', '/');
			if (this.Path.StartsWith("AllPackages/"))
			{
				this.RelativePath = this.Path.Substring("AllPackages/".Length);
			}
			// 0.18.28: 同步 packagesByPath 索引
			FileManager.ReindexPackagePath(oldPath, this);
			FileInfo info = new FileInfo(linkvar);
            if (info != null)
                info.Refresh();
            return true;
		}
	}

}
