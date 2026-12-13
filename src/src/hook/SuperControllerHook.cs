using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using HarmonyLib;
using ICSharpCode.SharpZipLib.Zip;
using Prime31.MessageKit;
using UnityEngine;

namespace var_browser
{
    /// <summary>
    /// 对 VaM 游戏本体的补丁集合。
    ///
    /// 设计原则（P2 兼容性）：
    /// 1. 每个补丁体都包 try/catch —— Harmony 补丁里抛出的异常会直接中断被补丁的原方法，
    ///    游戏可能因此卡在半个状态里。宁可插件少做一步，也不能让游戏本体崩。
    /// 2. 反射字段统一走 Reflect.*，解析失败返回 null 并降级，不再裸抛。
    /// 3. hub 来源的图片统一用 ShouldBypass 判定，避免四处各写一套条件慢慢漂移。
    /// </summary>
    class SuperControllerHook
    {
        // ====================== 公共守卫 ======================

        static bool ReduceEnabled
        {
            get { return Settings.Instance != null && Settings.Instance.ReduceTextureSize.Value; }
        }

        static bool IsSupportedFormat(TextureFormat format)
        {
            return format == TextureFormat.DXT1
                || format == TextureFormat.DXT5
                || format == TextureFormat.RGB24
                || format == TextureFormat.RGBA32;
        }

        /// <summary>
        /// 该图片是否应该完全绕过本插件的纹理缓存。
        /// hub 浏览的图来自网络，由 ZFBrowser 与下载缓存维护；再塞进本地纹理缓存
        /// 只会双层缓存、内存翻倍，而且 url 里带时间戳会让缓存 key 永不命中。
        /// </summary>
        static bool ShouldBypass(ImageLoaderThreaded.QueuedImage qi)
        {
            if (qi == null)
            {
                return true;
            }
            if (string.IsNullOrEmpty(qi.imgPath))
            {
                return true;
            }
            if (qi.webRequest != null)
            {
                return true;
            }
            if (qi.useWebCache)
            {
                return true;
            }
            if (qi.imgPath.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            return false;
        }

        /// <summary>扩展名比 textureFormat 更可信：.jpg/.png 一定是这两种未压缩格式。</summary>
        static void NormalizeFormatByExtension(ImageLoaderThreaded.QueuedImage qi)
        {
            if (qi.imgPath.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))
            {
                qi.textureFormat = TextureFormat.RGB24;
            }
            else if (qi.imgPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            {
                qi.textureFormat = TextureFormat.RGBA32;
            }
        }

        /// <summary>
        /// 从 ImageLoaderThreaded.queuedImages 里摘掉一个同 imgPath 的排队项。
        /// 原代码在三个补丁里各抄了一遍遍历逻辑，只是"取第一个/取最后一个"不同。
        /// </summary>
        static bool RemoveQueuedEntry(ImageLoaderThreaded instance, ImageLoaderThreaded.QueuedImage qi, bool takeLast)
        {
            LinkedList<ImageLoaderThreaded.QueuedImage> queue =
                Reflect.GetField(instance, typeof(ImageLoaderThreaded), "queuedImages") as LinkedList<ImageLoaderThreaded.QueuedImage>;
            if (queue == null)
            {
                return false;
            }
            ImageLoaderThreaded.QueuedImage target = null;
            foreach (ImageLoaderThreaded.QueuedImage item in queue)
            {
                if (item != null && item.imgPath == qi.imgPath)
                {
                    target = item;
                    if (!takeLast)
                    {
                        break;
                    }
                }
            }
            if (target == null)
            {
                return false;
            }
            queue.Remove(target);
            return true;
        }

        // ====================== 补丁 ======================

        [HarmonyPrefix]
        [HarmonyPatch(typeof(MVR.FileManagement.FileManager), "Refresh")]
        public static void PreRefresh()
        {
            try
            {
                LogUtil.LogVerbose("FileManager PreRefresh");
                ZipConstants.DefaultCodePage = Settings.Instance.CodePage.Value;
            }
            catch (Exception ex)
            {
                LogUtil.LogError("[var browser] PreRefresh failed: " + ex);
            }
        }

        //点击“Return To Scene View"
        [HarmonyPostfix]
        [HarmonyPatch(typeof(SuperController), "DeactivateWorldUI")]
        public static void PostDeactivateWorldUI(SuperController __instance)
        {
            try
            {
                LogUtil.LogVerbose("PostDeactivateWorldUI");
                MessageKit.post(MessageDef.DeactivateWorldUI);
            }
            catch (Exception ex)
            {
                LogUtil.LogError("[var browser] PostDeactivateWorldUI failed: " + ex);
            }
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(SuperController), "LoadInternal", new Type[] {
            typeof(string),typeof(bool),typeof(bool)
        })]
        public static void PreLoadInternal(SuperController __instance,
            string saveName, bool loadMerge, bool editMode)
        {
            try
            {
                LogUtil.LogVerbose("PreLoadInternal " + saveName + " " + loadMerge + " " + editMode);
                // 0.18.25: 记录每个加载的场景，场景列表据此判断“要卸载的包是否正在使用”
                FileButton.s_LastLoadedScenePath = saveName;
                if (saveName == "Saves\\scene\\MeshedVR\\default.json")
                {
                    if (File.Exists(saveName))
                    {
                        string text = File.ReadAllText(saveName);
                        FileButton.EnsureInstalledInternal(text);
                    }
                }
            }
            catch (Exception ex)
            {
                LogUtil.LogError("[var browser] PreLoadInternal failed: " + ex);
            }
        }

        /// <summary>
        /// 始终设置 Allow Always
        /// </summary>
        [HarmonyPostfix]
        [HarmonyPatch(typeof(MVR.FileManagement.VarPackage), "LoadUserPrefs")]
        public static void PostLoadUserPrefs(MVR.FileManagement.VarPackage __instance)
        {
            try
            {
                if (Settings.Instance == null || !Settings.Instance.PluginsAlwaysEnabled.Value)
                {
                    return;
                }
                // P2: 原代码 Traverse 每次都要重新解析字段；字段改名时直接抛异常。
                Reflect.SetField(__instance, typeof(MVR.FileManagement.VarPackage), "_pluginsAlwaysEnabled", true);
            }
            catch (Exception ex)
            {
                LogUtil.LogError("[var browser] PostLoadUserPrefs failed: " + ex);
            }
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(ImageLoaderThreaded), "ProcessImageImmediate", new Type[] { typeof(ImageLoaderThreaded.QueuedImage) })]
        public static void PreProcessImageImmediate(ImageLoaderThreaded __instance, ImageLoaderThreaded.QueuedImage qi)
        {
            try
            {
                if (!ReduceEnabled)
                {
                    return;
                }
                if (ShouldBypass(qi) || !IsSupportedFormat(qi.textureFormat))
                {
                    return;
                }
                if (ImageLoadingMgr.singleton.Request(qi))
                {
                    //跳过原有的逻辑
                    qi.skipCache = true;
                    qi.processed = true;
                    qi.finished = true;
                }
            }
            catch (Exception ex)
            {
                LogUtil.LogError("[var browser] PreProcessImageImmediate failed: " + ex);
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(ImageLoaderThreaded), "QueueThumbnail", new Type[] { typeof(ImageLoaderThreaded.QueuedImage) })]
        public static void PostQueueThumbnail(ImageLoaderThreaded __instance, ImageLoaderThreaded.QueuedImage qi)
        {
            try
            {
                if (!ReduceEnabled)
                {
                    return;
                }
                if (ShouldBypass(qi))
                {
                    return;
                }
                NormalizeFormatByExtension(qi);
                if (!IsSupportedFormat(qi.textureFormat))
                {
                    return;
                }
                qi.isThumbnail = true;
                if (!ImageLoadingMgr.singleton.Request(qi))
                {
                    return;
                }
                qi.skipCache = true;
                // 队列里同一个 imgPath 可能已经被排了多次，摘掉最后一条
                RemoveQueuedEntry(__instance, qi, true);
            }
            catch (Exception ex)
            {
                LogUtil.LogError("[var browser] PostQueueThumbnail failed: " + ex);
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(ImageLoaderThreaded), "QueueThumbnailImmediate", new Type[] { typeof(ImageLoaderThreaded.QueuedImage) })]
        public static void PostQueueThumbnailImmediate(ImageLoaderThreaded __instance, ImageLoaderThreaded.QueuedImage qi)
        {
            try
            {
                if (!ReduceEnabled)
                {
                    return;
                }
                if (ShouldBypass(qi) || !IsSupportedFormat(qi.textureFormat))
                {
                    return;
                }
                if (!ImageLoadingMgr.singleton.Request(qi))
                {
                    return;
                }
                qi.skipCache = true;
                RemoveQueuedEntry(__instance, qi, false);
            }
            catch (Exception ex)
            {
                LogUtil.LogError("[var browser] PostQueueThumbnailImmediate failed: " + ex);
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(ImageLoaderThreaded), "QueueImage", new Type[] { typeof(ImageLoaderThreaded.QueuedImage) })]
        public static void PostQueueImage(ImageLoaderThreaded __instance, ImageLoaderThreaded.QueuedImage qi)
        {
            try
            {
                if (!ReduceEnabled)
                {
                    return;
                }
                if (ShouldBypass(qi))
                {
                    return;
                }
                NormalizeFormatByExtension(qi);
                if (!IsSupportedFormat(qi.textureFormat))
                {
                    return;
                }
                if (!ImageLoadingMgr.singleton.Request(qi))
                {
                    return;
                }
                qi.skipCache = true;
                if (!RemoveQueuedEntry(__instance, qi, false))
                {
                    return;
                }
                // P2: 原来是无条件 -1，取到 0 以下就会让进度条算成负数（表现为进度条卡住/倒退）。
                // 这里只做"减一且不小于 0"，字段缺失时静默跳过。
                Reflect.AdjustInt(__instance, typeof(ImageLoaderThreaded), "numRealQueuedImages", -1);
                Reflect.AdjustInt(__instance, typeof(ImageLoaderThreaded), "progressMax", -1);
            }
            catch (Exception ex)
            {
                LogUtil.LogError("[var browser] PostQueueImage failed: " + ex);
            }
        }

        //在callback之前就会放入cache，所以需要提前一步设置skipCache
        [HarmonyPostfix]
        [HarmonyPatch(typeof(ImageLoaderThreaded.QueuedImage), "Finish")]
        public static void PostFinish_QueuedImage(ImageLoaderThreaded.QueuedImage __instance)
        {
            try
            {
                if (!ReduceEnabled)
                {
                    return;
                }
                if (ShouldBypass(__instance))
                {
                    return;
                }
                if (__instance.tex == null)
                {
                    return;
                }
                if (!IsSupportedFormat(__instance.tex.format))
                {
                    return;
                }
                Texture2D tex = ImageLoadingMgr.singleton.GetResizedTextureFromBytes(__instance);
                if (tex != null)
                {
                    __instance.skipCache = true;
                }
            }
            catch (Exception ex)
            {
                LogUtil.LogError("[var browser] PostFinish_QueuedImage failed: " + ex);
            }
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(DAZMorph), "LoadDeltas")]
        public static void PostLoadDeltasFromBinaryFile(DAZMorph __instance)
        {
            try
            {
                if (__instance == null)
                {
                    return;
                }
                string path = __instance.deltasLoadPath;
                if (string.IsNullOrEmpty(path))
                {
                    return;
                }
                if (__instance.deltasLoaded)
                {
                    return;
                }
                if (DAZMorphMgr.singleton.cache.ContainsKey(path))
                {
                    LogUtil.LogVerbose("LoadDeltas use cache:" + path);
                    __instance.deltas = DAZMorphMgr.singleton.cache[path];
                    __instance.deltasLoaded = true;
                    return;
                }

                // 只有真的读到数据才置 deltasLoaded，否则中途失败会留下一个"已加载但没有 morph"的坏状态
                DAZMorphVertex[] deltas;
                using (var fileEntryStream = MVR.FileManagement.FileManager.OpenStream(path, true))
                {
                    using (BinaryReader binaryReader = new BinaryReader(fileEntryStream.Stream))
                    {
                        int numDeltas = binaryReader.ReadInt32();
                        if (numDeltas < 0 || numDeltas > 10000000)
                        {
                            LogUtil.LogError("[var browser] LoadDeltas got absurd vertex count " + numDeltas + " for " + path);
                            return;
                        }
                        deltas = new DAZMorphVertex[numDeltas];
                        Vector3 delta = default(Vector3);
                        for (int i = 0; i < numDeltas; i++)
                        {
                            DAZMorphVertex vertex = new DAZMorphVertex();
                            vertex.vertex = binaryReader.ReadInt32();
                            delta.x = binaryReader.ReadSingle();
                            delta.y = binaryReader.ReadSingle();
                            delta.z = binaryReader.ReadSingle();
                            vertex.delta = delta;
                            deltas[i] = vertex;
                        }
                    }
                }
                __instance.deltas = deltas;
                __instance.deltasLoaded = true;
                DAZMorphMgr.singleton.cache[path] = deltas;
            }
            catch (Exception ex)
            {
                LogUtil.LogError("[var browser] LoadDeltas cache failed, falling back to game loader: " + ex);
            }
        }
    }

    /// <summary>
    /// 资产包加载拦截：命中缓存就直接给，避免重复解包。
    ///
    /// 这里全是 Prefix 且返回 false 来阻止游戏原方法执行，所以一旦自身抛异常，
    /// 资产就永远加载不出来（表现为场景/衣服卡住不出现）。因此 catch 里必须回退到
    /// 游戏自己的加载路径（return true），而不是让异常冒出去。
    /// </summary>
    class PatchAssetLoader
    {
        [HarmonyPrefix]
        [HarmonyPatch(typeof(MeshVR.AssetLoader), "QueueLoadAssetBundleFromFile")]
        static bool QueueLoadAssetBundleFromFile(MeshVR.AssetLoader.AssetBundleFromFileRequest abffr)
        {
            try
            {
                if (!Settings.Instance.CacheAssetBundle.Value)
                {
                    return true;
                }
                var_browser.CustomAssetLoader.QueueLoadAssetBundleFromFile(abffr);
                return false; // 阻止原始方法执行
            }
            catch (Exception ex)
            {
                LogUtil.LogError("[var browser] QueueLoadAssetBundleFromFile failed, falling back to game loader: " + ex);
                return true;
            }
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(MeshVR.AssetLoader), "QueueLoadSceneIntoTransform")]
        static bool QueueLoadSceneIntoTransform(MeshVR.AssetLoader.SceneLoadIntoTransformRequest slr)
        {
            try
            {
                if (!Settings.Instance.CacheAssetBundle.Value)
                {
                    return true;
                }
                var_browser.CustomAssetLoader.QueueLoadSceneIntoTransform(slr);
                return false; // 阻止原始方法执行
            }
            catch (Exception ex)
            {
                LogUtil.LogError("[var browser] QueueLoadSceneIntoTransform failed, falling back to game loader: " + ex);
                return true;
            }
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(MeshVR.AssetLoader), "DoneWithAssetBundleFromFile")]
        static bool DoneWithAssetBundleFromFile(string path)
        {
            try
            {
                if (Settings.Instance.CacheAssetBundle.Value)
                {
                    var_browser.CustomAssetLoader.DoneWithAssetBundleFromFile(path);
                    return false; // 阻止原始方法执行
                }
                return false;
            }
            catch (Exception ex)
            {
                LogUtil.LogError("[var browser] DoneWithAssetBundleFromFile failed: " + ex);
                // 保持与原逻辑一致的返回值：不执行游戏原方法
                return false;
            }
        }
    }

}
