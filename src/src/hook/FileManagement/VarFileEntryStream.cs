using System;
using System.IO;
using ICSharpCode.SharpZipLib.Zip;

namespace var_browser
{
	public class VarFileEntryStream : FileEntryStream
	{
		// 0.18.28: 每次打开流都用独立的 ZipFile/文件句柄，不再复用 VarPackage 的共享 ZipFile。
		// 原来后台纹理/AssetBundle 线程读流时与主线程扫描/卸载共用同一个 ZipFile，并发读写/关闭会冲突。
		ZipFile m_OwnZipFile;

		public VarFileEntryStream(VarFileEntry entry)
			: base(entry)
		{
			try
			{
				m_OwnZipFile = new ZipFile(entry.Package.Path);
				m_OwnZipFile.IsStreamOwner = true;
				ZipEntry zipEntry = m_OwnZipFile.GetEntry(entry.InternalPath);
				if (zipEntry == null)
				{
					throw new Exception("Could not find entry " + entry.InternalPath + " in zip file " + entry.Package.Path);
				}
				base.Stream = m_OwnZipFile.GetInputStream(zipEntry);
			}
			catch
			{
				CloseOwnZipFile();
				throw;
			}
		}

		void CloseOwnZipFile()
		{
			if (m_OwnZipFile != null)
			{
				try
				{
					m_OwnZipFile.Close();
				}
				catch
				{
				}
				m_OwnZipFile = null;
			}
		}

		public override void Dispose()
		{
			base.Dispose();
			CloseOwnZipFile();
		}
	}
}
