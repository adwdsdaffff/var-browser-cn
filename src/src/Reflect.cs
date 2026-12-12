using System;
using System.Collections.Generic;
using System.Reflection;

namespace var_browser
{
    /// <summary>
    /// 反射结果缓存 + 失败降级。
    ///
    /// 原代码到处 `Traverse.Create(x).Field("名字")`：每次调用都走一遍反射查找，
    /// 而且字段名一旦被 VaM 升级改掉，就抛 NullReference/FieldNotFound 直接打断游戏本体逻辑。
    /// 这里把解析结果按「类型+字段名」缓存起来，解析失败只记一条警告并返回 null，
    /// 调用方拿到 null 就安静地跳过该功能——插件少一个特性，好过游戏崩一次。
    /// </summary>
    static class Reflect
    {
        static readonly Dictionary<string, FieldInfo> s_Fields = new Dictionary<string, FieldInfo>();
        static readonly Dictionary<string, MethodInfo> s_Methods = new Dictionary<string, MethodInfo>();
        static readonly HashSet<string> s_Warned = new HashSet<string>();

        static string Key(Type type, string name)
        {
            return (type == null ? "?" : type.FullName) + "::" + name;
        }

        static void Warn(string key, string message)
        {
            if (s_Warned.Add(key))
            {
                LogUtil.LogWarning("[var browser] reflection degraded: " + message);
            }
        }

        public static FieldInfo Field(Type type, string name)
        {
            if (type == null || string.IsNullOrEmpty(name))
            {
                return null;
            }
            string key = Key(type, name);
            FieldInfo info;
            if (s_Fields.TryGetValue(key, out info))
            {
                return info;
            }
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            info = type.GetField(name, flags);
            s_Fields[key] = info;
            if (info == null)
            {
                Warn(key, "field " + key + " not found");
            }
            return info;
        }

        public static object GetField(object instance, Type declaredType, string name)
        {
            if (instance == null)
            {
                return null;
            }
            // 先按运行时类型找（子类可能遮蔽字段），找不到再退回声明类型
            FieldInfo info = Field(instance.GetType(), name);
            if (info == null && declaredType != null && declaredType != instance.GetType())
            {
                info = Field(declaredType, name);
            }
            if (info == null)
            {
                return null;
            }
            try
            {
                return info.GetValue(instance);
            }
            catch (Exception ex)
            {
                Warn(Key(instance.GetType(), name) + ":get", name + " read failed: " + ex.Message);
                return null;
            }
        }

        public static bool SetField(object instance, Type declaredType, string name, object value)
        {
            if (instance == null)
            {
                return false;
            }
            FieldInfo info = Field(instance.GetType(), name);
            if (info == null && declaredType != null && declaredType != instance.GetType())
            {
                info = Field(declaredType, name);
            }
            if (info == null)
            {
                return false;
            }
            try
            {
                info.SetValue(instance, value);
                return true;
            }
            catch (Exception ex)
            {
                Warn(Key(instance.GetType(), name) + ":set", name + " write failed: " + ex.Message);
                return false;
            }
        }

        public static MethodInfo Method(Type type, string name, params Type[] parameterTypes)
        {
            if (type == null || string.IsNullOrEmpty(name))
            {
                return null;
            }
            string key = Key(type, name) + "(" + (parameterTypes == null ? 0 : parameterTypes.Length) + ")";
            MethodInfo info;
            if (s_Methods.TryGetValue(key, out info))
            {
                return info;
            }
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            if (parameterTypes != null && parameterTypes.Length > 0)
            {
                info = type.GetMethod(name, flags, null, parameterTypes, null);
            }
            else
            {
                info = type.GetMethod(name, flags);
            }
            s_Methods[key] = info;
            if (info == null)
            {
                Warn(key, "method " + key + " not found");
            }
            return info;
        }

        public static object Invoke(object instance, Type type, string name, params object[] args)
        {
            Type[] parameterTypes = null;
            if (args != null && args.Length > 0)
            {
                parameterTypes = new Type[args.Length];
                for (int i = 0; i < args.Length; i++)
                {
                    parameterTypes[i] = args[i] == null ? typeof(object) : args[i].GetType();
                }
            }
            MethodInfo info = Method(type, name, parameterTypes);
            if (info == null)
            {
                return null;
            }
            try
            {
                return info.Invoke(instance, args);
            }
            catch (Exception ex)
            {
                Warn(Key(type, name) + ":invoke", name + " invoke failed: " + ex.Message);
                return null;
            }
        }

        /// <summary>整型字段的增量调整，结果被夹在 >= 0，字段缺失时静默跳过。</summary>
        public static void AdjustInt(object instance, Type declaredType, string name, int delta)
        {
            object raw = GetField(instance, declaredType, name);
            if (raw == null)
            {
                return;
            }
            int value;
            try
            {
                value = Convert.ToInt32(raw);
            }
            catch
            {
                return;
            }
            int next = value + delta;
            if (next < 0)
            {
                next = 0;
            }
            SetField(instance, declaredType, name, next);
        }
    }
}
