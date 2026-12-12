using System;
using System.Collections.Generic;
using UnityEngine;

namespace var_browser
{
    class LogUtil
    {
        // P1: 热路径日志默认关闭。Debug.Log 每次都会抓调用栈并写 BepInEx 日志文件，
        // 在缩略图/贴图队列这种每帧几十次的地方开销很明显。
        // 需要排查问题时把 Config 里的 VerboseLog 打开即可，不用重新编译。
        public static bool Verbose = false;

        static string Stamp()
        {
            return DateTime.Now.ToString("HH:mm:ss.fff") + "\u3010var browser\u3011";
        }

        public static void Log(string log)
        {
            Debug.Log(Stamp() + log);
        }

        public static void LogVerbose(string log)
        {
            if (!Verbose) return;
            Debug.Log(Stamp() + log);
        }

        public static void LogError(string log)
        {
            Debug.LogError(Stamp() + log);
        }

        public static void LogWarning(string log)
        {
            Debug.LogWarning(Stamp() + log);
        }
    }
}
