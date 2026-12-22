using System;
using System.Collections.Generic;
using HarmonyLib;

namespace P06X
{
    // "State Names Kept" (Perf_StateNameCache, code only, on when missing). Every character's GetState() turns its state into text
    // with ToString(), and that makes a new string each call. The game, the plugin and the levels ask for it many times a frame,
    // so it was one of the biggest makers of garbage while playing (and so of the GC pauses). Here each state's name is made once
    // (by the same ToString) and handed out again; a state number with no name still goes through ToString as before.
    internal static class XStateNames
    {
        public static bool On = true;

        internal sealed class Table
        {
            private readonly Type type;
            private readonly Dictionary<int, string> names = new Dictionary<int, string>();
            public Table(Type enumType)
            {
                type = enumType;
                foreach (object v in Enum.GetValues(enumType))
                {
                    int i = Convert.ToInt32(v);
                    if (!names.ContainsKey(i)) names[i] = Enum.ToObject(enumType, i).ToString();
                }
            }
            public string Name(int i)
            {
                string s;
                return names.TryGetValue(i, out s) ? s : Enum.ToObject(type, i).ToString();
            }
        }

        private static readonly Table tSonicNew = new Table(typeof(SonicNew.State));
        [HarmonyPatch(typeof(SonicNew), "GetState")]
        private static class PSonicNew
        {
            private static bool Prefix(ref string __result, SonicNew.State ___PlayerState)
            {
                if (!On) return true;
                __result = tSonicNew.Name((int)___PlayerState);
                return false;
            }
        }

        private static readonly Table tSonicFast = new Table(typeof(SonicFast.State));
        [HarmonyPatch(typeof(SonicFast), "GetState")]
        private static class PSonicFast
        {
            private static bool Prefix(ref string __result, SonicFast.State ___PlayerState)
            {
                if (!On) return true;
                __result = tSonicFast.Name((int)___PlayerState);
                return false;
            }
        }

        private static readonly Table tShadow = new Table(typeof(Shadow.State));
        [HarmonyPatch(typeof(Shadow), "GetState")]
        private static class PShadow
        {
            private static bool Prefix(ref string __result, Shadow.State ___PlayerState)
            {
                if (!On) return true;
                __result = tShadow.Name((int)___PlayerState);
                return false;
            }
        }

        private static readonly Table tSilver = new Table(typeof(Silver.State));
        [HarmonyPatch(typeof(Silver), "GetState")]
        private static class PSilver
        {
            private static bool Prefix(ref string __result, Silver.State ___PlayerState)
            {
                if (!On) return true;
                __result = tSilver.Name((int)___PlayerState);
                return false;
            }
        }

        private static readonly Table tTails = new Table(typeof(Tails.State));
        [HarmonyPatch(typeof(Tails), "GetState")]
        private static class PTails
        {
            private static bool Prefix(ref string __result, Tails.State ___PlayerState)
            {
                if (!On) return true;
                __result = tTails.Name((int)___PlayerState);
                return false;
            }
        }

        private static readonly Table tKnuckles = new Table(typeof(Knuckles.State));
        [HarmonyPatch(typeof(Knuckles), "GetState")]
        private static class PKnuckles
        {
            private static bool Prefix(ref string __result, Knuckles.State ___PlayerState)
            {
                if (!On) return true;
                __result = tKnuckles.Name((int)___PlayerState);
                return false;
            }
        }

        private static readonly Table tRouge = new Table(typeof(Rouge.State));
        [HarmonyPatch(typeof(Rouge), "GetState")]
        private static class PRouge
        {
            private static bool Prefix(ref string __result, Rouge.State ___PlayerState)
            {
                if (!On) return true;
                __result = tRouge.Name((int)___PlayerState);
                return false;
            }
        }

        private static readonly Table tOmega = new Table(typeof(Omega.State));
        [HarmonyPatch(typeof(Omega), "GetState")]
        private static class POmega
        {
            private static bool Prefix(ref string __result, Omega.State ___PlayerState)
            {
                if (!On) return true;
                __result = tOmega.Name((int)___PlayerState);
                return false;
            }
        }

        private static readonly Table tAmy = new Table(typeof(Amy.State));
        [HarmonyPatch(typeof(Amy), "GetState")]
        private static class PAmy
        {
            private static bool Prefix(ref string __result, Amy.State ___PlayerState)
            {
                if (!On) return true;
                __result = tAmy.Name((int)___PlayerState);
                return false;
            }
        }

        private static readonly Table tBlaze = new Table(typeof(Blaze.State));
        [HarmonyPatch(typeof(Blaze), "GetState")]
        private static class PBlaze
        {
            private static bool Prefix(ref string __result, Blaze.State ___PlayerState)
            {
                if (!On) return true;
                __result = tBlaze.Name((int)___PlayerState);
                return false;
            }
        }

        private static readonly Table tPrincess = new Table(typeof(Princess.State));
        [HarmonyPatch(typeof(Princess), "GetState")]
        private static class PPrincess
        {
            private static bool Prefix(ref string __result, Princess.State ___PlayerState)
            {
                if (!On) return true;
                __result = tPrincess.Name((int)___PlayerState);
                return false;
            }
        }

        private static readonly Table tMetalSonic = new Table(typeof(MetalSonic.State));
        [HarmonyPatch(typeof(MetalSonic), "GetState")]
        private static class PMetalSonic
        {
            private static bool Prefix(ref string __result, MetalSonic.State ___PlayerState)
            {
                if (!On) return true;
                __result = tMetalSonic.Name((int)___PlayerState);
                return false;
            }
        }

        private static readonly Table tSnowBoard = new Table(typeof(SnowBoard.State));
        [HarmonyPatch(typeof(SnowBoard), "GetState")]
        private static class PSnowBoard
        {
            private static bool Prefix(ref string __result, SnowBoard.State ___PlayerState)
            {
                if (!On) return true;
                __result = tSnowBoard.Name((int)___PlayerState);
                return false;
            }
        }
    }
}
