namespace P06X
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using HarmonyLib;
    using UnityEngine;

    /// <summary>
    /// Playtest aid (Debug_PosTrace, code only, off by default and when missing; F12 Developer > Position Trace Log): once per second of stage time
    /// one line goes to pos_trace.log in the game folder: the stage timer as the HUD shows it, the player's position and,
    /// in a P06X level, the nearest route way. A new stage starts a new file; the one before is kept as pos_trace_prev.log.
    /// So a bug screenshot that only shows the timer can be found in the level.
    /// </summary>
    internal static class XPosTrace
    {
        private static string file, prev;
        private static int lastSecond = -1;
        private static PlayerBase player;
        private static readonly System.Reflection.FieldInfo fFollowed = AccessTools.Field(typeof(PlayerCamera), "PlayerBase");
        private static readonly System.Reflection.FieldInfo fTarget = AccessTools.Field(typeof(PlayerCamera), "Target");
        private static List<Vector3> way; private static bool lookedForWay;

        private static bool On => XDebug.Instance != null && XDebug.Instance.Debug_PosTrace != null && XDebug.Instance.Debug_PosTrace.Value;

        private static void Paths()
        {
            if (file != null) return;
            string dir = Path.GetDirectoryName(Application.dataPath);
            file = Path.Combine(dir, "pos_trace.log"); prev = Path.Combine(dir, "pos_trace_prev.log");
        }

        [HarmonyPatch(typeof(StageManager), "Awake")]
        private static class NewStage
        {
            private static void Postfix(StageManager __instance)
            {
                if (!On) return;
                try
                {
                    Paths();
                    if (File.Exists(file)) { if (File.Exists(prev)) File.Delete(prev); File.Move(file, prev); }
                    File.WriteAllText(file, "stage " + __instance._Stage + " " + __instance.StageSection + " started " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\n");
                }
                catch (Exception e) { MelonLoader.MelonLogger.Warning("pos trace: " + e.Message); }
                lastSecond = -1; player = null; lookedForWay = false; way = null;
            }
        }

        [HarmonyPatch(typeof(UI), "Update")]
        private static class Tick
        {
            private static void Postfix()
            {
                if (!On || file == null) return;
                GameManager gm = Singleton<GameManager>.Instance; if (gm == null) return;
                float t = gm._PlayerData.time; int s = Mathf.FloorToInt(t);
                if (s == lastSecond) return;
                lastSecond = s;
                try
                {
                    // the player the camera follows (a level can hold more than one PlayerBase, and the first one found stood still at the start)
                    // (the camera's target is the surest: a partner, e.g. Knuckles, is a PlayerBase too and can be far behind)
                    Camera cam = Camera.main;
                    PlayerCamera rig = cam ? cam.GetComponentInParent<PlayerCamera>() : null;
                    if (!rig) rig = UnityEngine.Object.FindObjectOfType<PlayerCamera>();
                    PlayerBase seen = null;
                    if (rig)
                    {
                        Transform tgt = fTarget.GetValue(rig) as Transform;
                        if (tgt) seen = tgt.GetComponentInParent<PlayerBase>();
                        if (!seen) seen = fFollowed.GetValue(rig) as PlayerBase;
                    }
                    if (seen) player = seen;
                    if (!player) player = UnityEngine.Object.FindObjectOfType<PlayerBase>();
                    if (!player) return;
                    if (!lookedForWay)
                    {
                        lookedForWay = true;
                        Type lv = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("P06XLevels.Levels")).FirstOrDefault(x => x != null);
                        way = lv == null ? null : AccessTools.Field(lv, "Way")?.GetValue(null) as List<Vector3>;
                    }
                    Vector3 p = player.transform.position;
                    string near = "";
                    if (way != null && way.Count > 0)
                    {
                        int best = 0; float bd = float.MaxValue;
                        for (int i = 0; i < way.Count; i++) { float d = (way[i] - p).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
                        near = " way " + best + " (" + Mathf.Sqrt(bd).ToString("0") + " m)";
                    }
                    int m = Mathf.FloorToInt(t / 60f), sec = Mathf.FloorToInt(t - m * 60f), ms = Mathf.FloorToInt(t * 1000f % 1000f);
                    File.AppendAllText(file, m.ToString("00") + ":" + sec.ToString("00") + "." + ms.ToString("000") + " pos (" + p.x.ToString("0.0") + ", " + p.y.ToString("0.0") + ", " + p.z.ToString("0.0") + ")" + near + " " + player.GetState() + "\n");
                }
                catch (Exception e) { MelonLoader.MelonLogger.Warning("pos trace: " + e.Message); file = null; }
            }
        }
    }
}
