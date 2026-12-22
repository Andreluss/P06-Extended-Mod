using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace P06X.Helpers
{
    public static class ReflectionExtensions
    {
        // Thanks to Beatz for the base code (^^)!
        // "Reflection Lookups Cached" (Perf_ReflectionCache, code only, on when missing): each field, property and method
        // is looked up by name once per type and kept. Looking one up again every call made a new array every time,
        // and the patches do it many times a frame (about a quarter of the garbage made while playing).
        public static bool CacheLookups = true;
        private const BindingFlags AnyMember = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly object _lookLock = new object();
        private static readonly Dictionary<Type, Dictionary<string, FieldInfo>> _fields = new Dictionary<Type, Dictionary<string, FieldInfo>>();
        private static readonly Dictionary<Type, Dictionary<string, PropertyInfo>> _props = new Dictionary<Type, Dictionary<string, PropertyInfo>>();
        private static readonly Dictionary<Type, Dictionary<string, MethodInfo>> _methods = new Dictionary<Type, Dictionary<string, MethodInfo>>();
        private static readonly Dictionary<Type, Dictionary<string, List<MethodInfo>>> _calls = new Dictionary<Type, Dictionary<string, List<MethodInfo>>>();

        private static FieldInfo FieldOf(Type t, string name)
        {
            if (!CacheLookups) return t.GetField(name, AnyMember);
            lock (_lookLock)
            {
                Dictionary<string, FieldInfo> d;
                if (!_fields.TryGetValue(t, out d)) { d = new Dictionary<string, FieldInfo>(); _fields[t] = d; }
                FieldInfo f;
                if (!d.TryGetValue(name, out f)) { f = t.GetField(name, AnyMember); d[name] = f; }
                return f;
            }
        }

        private static PropertyInfo PropOf(Type t, string name)
        {
            if (!CacheLookups) return t.GetProperty(name, AnyMember);
            lock (_lookLock)
            {
                Dictionary<string, PropertyInfo> d;
                if (!_props.TryGetValue(t, out d)) { d = new Dictionary<string, PropertyInfo>(); _props[t] = d; }
                PropertyInfo p;
                if (!d.TryGetValue(name, out p)) { p = t.GetProperty(name, AnyMember); d[name] = p; }
                return p;
            }
        }

        private static MethodInfo MethodOf(Type t, string name)
        {
            if (!CacheLookups) return t.GetMethod(name, AnyMember);
            lock (_lookLock)
            {
                Dictionary<string, MethodInfo> d;
                if (!_methods.TryGetValue(t, out d)) { d = new Dictionary<string, MethodInfo>(); _methods[t] = d; }
                MethodInfo m;
                if (!d.TryGetValue(name, out m)) { m = t.GetMethod(name, AnyMember); d[name] = m; }
                return m;
            }
        }

        // A method found for these arguments: a kept one whose parameters fit them, else the full lookup (then kept).
        private static MethodInfo CallOf(Type t, string name, BindingFlags flags, object[] args)
        {
            if (!CacheLookups) return t.GetMethod(name, flags, null, args.Select(a => a.GetType()).ToArray(), null);
            lock (_lookLock)
            {
                Dictionary<string, List<MethodInfo>> d;
                if (!_calls.TryGetValue(t, out d)) { d = new Dictionary<string, List<MethodInfo>>(); _calls[t] = d; }
                List<MethodInfo> list;
                if (!d.TryGetValue(name, out list)) { list = new List<MethodInfo>(); d[name] = list; }
                for (int i = 0; i < list.Count; i++)
                {
                    ParameterInfo[] ps = list[i].GetParameters();
                    if (ps.Length != args.Length) continue;
                    bool fits = true;
                    for (int k = 0; k < ps.Length && fits; k++) fits = args[k] != null && ps[k].ParameterType == args[k].GetType();
                    if (fits) return list[i];
                }
                MethodInfo m = t.GetMethod(name, flags, null, args.Select(a => a.GetType()).ToArray(), null);
                if (m != null) list.Add(m);
                return m;
            }
        }

        public static T Get<T>(this object obj, string name)
        {
            return (T)(FieldOf(obj.GetType(), name)?.GetValue(obj));
        }
        public static T Get<T>(this Type obj, string name)
        {
            return (T)(FieldOf(obj, name)?.GetValue(obj));
        }

        /// <summary>
        /// Get e.g. STHLua.Sonic_New_Lua type
        /// </summary>
        /// <param name="name"></param>
        /// <returns></returns>
        public static Type GetLuaStruct(string name)
        {
            Assembly ass = Assembly.GetAssembly(typeof(SonicNew));
            return ass.GetType("STHLua." + name);
        }

        /// <summary>
        /// Get e.g. STHLua.Sonic_New_Lua.c_boundattack_collision type
        /// </summary>
        /// <param name="luaStructName"></param>
        /// <param name="nestedStructName"></param>
        /// <returns></returns>
        public static Type GetLuaStruct(string luaStructName, string nestedStructName)
        {
            Assembly ass = Assembly.GetAssembly(typeof(SonicNew));
            return ass.GetType("STHLua." + luaStructName).GetNestedType(nestedStructName);
        }

        public static T Set<T>(this Type typeObj, string name, T value)
        {
            FieldOf(typeObj, name)?.SetValue(typeObj, value);
            return typeObj.Get<T>(name);
        }

        public static T Set<T>(this object obj, string name, T value)
        {
            FieldOf(obj.GetType(), name)?.SetValue(obj, value);
            return obj.Get<T>(name);
        }
        public static T GetPropValue<T>(this object src, string propName)
        {
            return (T)PropOf(src.GetType(), propName).GetValue(src, null);
        }

        public static MethodInfo GetMethod(this object obj, string methodName)
        {
            return MethodOf(obj.GetType(), methodName);
        }

        public static StateMachine.PlayerState GetState(this PlayerBase playerBase, string stateName)
        {
            MethodInfo mi = playerBase.GetMethod(stateName);
            Delegate state = Delegate.CreateDelegate(typeof(StateMachine.PlayerState), playerBase, mi);
            return state as StateMachine.PlayerState;
        }

        public static void InvokeFuncVoid(this object obj, string methodName, params object[] args)
        {
            MethodInfo method = CallOf(obj.GetType(), methodName, AnyMember, args);

            if (method == null)
                throw new Exception($"Method '{methodName}' not found on type '{obj.GetType().FullName}'");

            method.Invoke(obj, args);
        }

        public static T InvokeFunc<T>(this object obj, string methodName, params object[] args)
        {
            MethodInfo method = CallOf(obj.GetType(), methodName, AnyMember, args);

            if (method == null)
                throw new Exception($"Method '{methodName}' not found on type '{obj.GetType().FullName}'");

            return (T)method.Invoke(obj, args);
        }

        public static T InvokeStaticMethod<T>(this Type type, string methodName, params object[] args)
        {
            var argTypes = args.Select(a => a.GetType()).ToArray();

            var method = type.GetMethod(
                methodName,
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                null,
                argTypes,
                null) ?? throw new Exception($"Method '{methodName}' not found on type '{type.FullName}'");

            return (T)method.Invoke(null, args); // null for static method
        }

        public static bool IsInList<T>(this T obj, params T[] values)
        {
            return values.Contains(obj);
        }

        public static async Task<T> Invoke<T>(this object obj, string methodName, TimeSpan time, params object[] args)
        {
            await Task.Delay(time);
            return obj.InvokeFunc<T>(methodName, args);
        }
    }
}
