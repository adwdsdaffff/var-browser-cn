using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace var_browser
{
    /// <summary>
    /// 0.20: 操作审计日志。把安装 / 卸载 / 清理 / 移动这些会改变磁盘或索引的操作追加写入
    /// Custom/PluginData/sfishere/var_browser_audit.log（TSV：时间、动作、数量、字节数、说明）。
    /// 主窗口「操作记录」可查看最近的条目；写失败/读失败只记一条警告，不影响主流程。
    /// </summary>
    static class AuditLog
    {
        const string FileName = "var_browser_audit.log";
        // 文件超过约 256KB 时裁掉一半旧记录，避免无限增长
        const int MaxLines = 2000;
        // 0.20: 启动时定期清理：只保留最近 7 天、最多 200 条
        const int StartupKeepDays = 7;
        const int StartupKeepLines = 200;

        static readonly object s_Lock = new object();

        public static string FilePath
        {
            get { return Path.Combine(GlobalInfo.PluginInfoDirectory, FileName); }
        }

        static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
        }

        /// <summary>记录一条操作。count/bytes 用于汇总（没有就传 0）。</summary>
        public static void Log(string action, int count, long bytes, string detail)
        {
            try
            {
                lock (s_Lock)
                {
                    string dir = GlobalInfo.PluginInfoDirectory;
                    if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                    string path = FilePath;
                    string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\t" + Clean(action) + "\t" + count + "\t" + bytes + "\t" + Clean(detail) + "\n";
                    try
                    {
                        if (File.Exists(path))
                        {
                            FileInfo fi = new FileInfo(path);
                            if (fi.Length > 256 * 1024)
                            {
                                string[] old = File.ReadAllLines(path, Encoding.UTF8);
                                int keep = Math.Min(old.Length, MaxLines / 2);
                                StringBuilder sb = new StringBuilder();
                                for (int i = old.Length - keep; i < old.Length; i++)
                                {
                                    if (i >= 0) sb.Append(old[i]).Append('\n');
                                }
                                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
                            }
                        }
                    }
                    catch
                    {
                    }
                    File.AppendAllText(path, line, new UTF8Encoding(false));
                }
            }
            catch (Exception ex)
            {
                LogUtil.LogWarning("[var browser] audit log write failed: " + ex.Message);
            }
        }

        /// <summary>
        /// 0.20: 插件启动时自动清理审计日志——只保留最近 StartupKeepDays 天、且最多 StartupKeepLines 条；
        /// 有删除时补记一条「清理日志」记录并写一行普通日志。失败只警告，不影响启动。
        /// </summary>
        public static void PruneOnStartup()
        {
            try
            {
                lock (s_Lock)
                {
                    string path = FilePath;
                    if (!File.Exists(path)) return;
                    string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                    if (lines.Length == 0) return;
                    DateTime cutoff = DateTime.Now.AddDays(-StartupKeepDays);
                    List<string> keep = new List<string>();
                    for (int i = lines.Length - 1; i >= 0 && keep.Count < StartupKeepLines; i--)
                    {
                        string line = lines[i];
                        if (string.IsNullOrEmpty(line)) continue;
                        string[] p = line.Split('\t');
                        DateTime t;
                        if (p.Length >= 5 && DateTime.TryParseExact(p[0], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out t) && t < cutoff)
                        {
                            // 记录按时间递增写入：遇到早于截止时间的记录，更早的也不用看了
                            break;
                        }
                        keep.Add(line);
                    }
                    int removed = lines.Length - keep.Count;
                    if (removed <= 0) return;
                    keep.Reverse();
                    StringBuilder sb = new StringBuilder();
                    for (int i = 0; i < keep.Count; i++) sb.Append(keep[i]).Append('\n');
                    File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
                    LogUtil.Log("[var browser] audit log pruned on startup: removed " + removed + " old entries, kept " + keep.Count);
                    string note = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\t清理日志\t" + removed + "\t0\t启动时自动清理：保留最近 "
                        + StartupKeepDays + " 天 / 最多 " + StartupKeepLines + " 条（删除 " + removed + " 条旧记录）\n";
                    File.AppendAllText(path, note, new UTF8Encoding(false));
                }
            }
            catch (Exception ex)
            {
                LogUtil.LogWarning("[var browser] audit log startup prune failed: " + ex.Message);
            }
        }

        /// <summary>读最近 max 条，按时间新→旧，转成「时间  动作  N 个 / X MB  说明」的显示行。</summary>
        public static List<string> RecentDisplay(int max)
        {
            List<string> result = new List<string>();
            try
            {
                if (max <= 0) max = 10;
                string path = FilePath;
                if (!File.Exists(path)) return result;
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                for (int i = lines.Length - 1; i >= 0 && result.Count < max; i--)
                {
                    string line = lines[i];
                    if (string.IsNullOrEmpty(line)) continue;
                    string[] p = line.Split('\t');
                    if (p.Length < 5) continue;
                    string time = p[0];
                    if (time.Length >= 16) time = time.Substring(5, 11); // MM-dd HH:mm
                    int count;
                    long bytes;
                    int.TryParse(p[2], out count);
                    long.TryParse(p[3], out bytes);
                    string s = time + "  " + p[1];
                    if (count > 0) s += "  " + count + " 项";
                    if (bytes > 0) s += " · " + FormatBytes(bytes);
                    if (!string.IsNullOrEmpty(p[4])) s += "  " + p[4];
                    result.Add(s);
                }
            }
            catch (Exception ex)
            {
                LogUtil.LogWarning("[var browser] audit log read failed: " + ex.Message);
            }
            return result;
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes >= 1073741824L) return (bytes / 1073741824.0).ToString("0.0") + " GB";
            if (bytes >= 1048576L) return (bytes / 1048576.0).ToString("0.0") + " MB";
            if (bytes >= 1024L) return (bytes / 1024.0).ToString("0") + " KB";
            return bytes + " B";
        }
    }
}
