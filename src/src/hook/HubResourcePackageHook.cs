using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System;
using System.IO;
using System.Collections.Generic;
using BepInEx;
using UnityEngine;
using HarmonyLib;
namespace var_browser
{
    class HubResourcePackageHook
    {
        [HarmonyPostfix]
        [HarmonyPatch(typeof(MVR.Hub.HubResourcePackage), "DownloadComplete", 
            new Type[] { typeof(byte[]), typeof(Dictionary<string, string>) })]
        static void PostDownloadComplete(MVR.Hub.HubResourcePackage __instance, 
            byte[] data, Dictionary<string, string> responseHeaders)
        {
            try
            {
                string value;
                string str;
                if (responseHeaders != null && responseHeaders.TryGetValue("Content-Disposition", out value))
                {
                    value = Regex.Replace(value, ";$", string.Empty);
                    str = Regex.Replace(value, ".*filename=\"?([^\"]+)\"?.*", "$1");
                }
                else
                {
                    // P2: 反射失败返回 null，不再抛；名字拿不到就只按 uid 记日志
                    object resolved = Reflect.GetField(__instance, typeof(MVR.Hub.HubResourcePackage), "resolvedVarName");
                    str = resolved as string;
                }
                LogUtil.LogVerbose("Hook DownloadComplete " + str);
                //移动到仓库目录，然后再link过来
                var_browser.FileManager.Refresh();
            }
            catch (Exception ex)
            {
                LogUtil.LogError("[var browser] PostDownloadComplete failed: " + ex);
            }
        }

    }
}
