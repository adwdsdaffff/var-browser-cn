using System;
using System.IO;
using ICSharpCode.SharpZipLib.Zip;

namespace var_browser
{
	public class VarFileEntryStream : FileEntryStream
	{
		//B2: 流打开期间给 zip 加 pin，避免 LRU 淘汰把它关掉。
		//正常路径依靠 Dispose 释放；构造失败的路径要在这里显式释放，否则 pin 会泄漏。
		VarPackage m_PinHolder;

		public VarFileEntryStream(VarFileEntry entry)
			: base(entry)
		{
			entry.Package.PinZipFile();
			m_PinHolder = entry.Package;
			ZipFile zipFile = entry.Package.ZipFile;
			if (zipFile == null)
			{
				ReleasePin();
				throw new Exception("Could not get ZipFile for package " + entry.Package.Uid);
			}
			ZipEntry entry2 = zipFile.GetEntry(entry.InternalPath);
			if (entry2 == null)
			{
				Dispose();
				throw new Exception("Could not find entry " + entry.InternalPath + " in zip file " + entry.Package.Path);
			}
			base.Stream = zipFile.GetInputStream(entry2);
		}

		void ReleasePin()
		{
			if (m_PinHolder != null)
			{
				m_PinHolder.UnpinZipFile();
				m_PinHolder = null;
			}
		}

		public override void Dispose()
		{
			base.Dispose();
			ReleasePin();
		}
	}

}
