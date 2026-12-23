namespace P06X
{
    using UnityEngine;

    /// <summary>
    /// F12 "Boost Style" (Boost_Style, saved as "Boost Style", default 0): presets for the five boost numbers in Advanced.
    /// 0 Adventure (the defaults, what the Hidden Palace was tested with), 1 Unleashed (one flat fast boost), 2 Turbo (no speed
    /// limit, like the older versions of the mod), 3 Custom. Picking 0 to 2 writes the numbers into the Advanced rows, so they show
    /// and save as usual; Custom writes nothing. Whenever a number changes the row is set to the preset it matches, or Custom, so it
    /// always tells the truth (a settings file with changed numbers loads as Custom, one without the key as whatever it matches).
    /// Boost Turn Speed is not part of a preset.
    /// </summary>
    internal static class BoostStyle
    {
        public const int Custom = 3;

        // base, per level, limit (0 = off), level-up threshold, acceleration time
        private static readonly float[][] Presets =
        {
            new[] { 38f, 8f, 54f, 5f, 0.5f },   // Adventure (default)
            new[] { 60f, 0f, 60f, 5f, 0.25f },  // Unleashed: no levels, so the threshold does nothing
            new[] { 38f, 8f, 0f, 5f, 0.5f },    // Turbo
        };

        private static bool busy;

        private static XValue<float>[] Values(XDebug x) => new[] { x.Boost_BaseSpeed, x.Boost_NextLevelDeltaSpeed, x.Boost_MaxSpeed, x.Boost_NextLevelThreshold, x.Boost_AccelTime };

        /// <summary>The Boost Style row changed: a preset writes its numbers.</summary>
        public static void Picked(XDebug x, int style)
        {
            if (busy || style < 0 || style >= Presets.Length) return;
            var v = Values(x);
            foreach (var xv in v) if (xv == null) return;
            busy = true;
            try { for (int i = 0; i < v.Length; i++) if (Mathf.Abs(v[i].Value - Presets[style][i]) > 0.001f) v[i].Value = Presets[style][i]; }
            finally { busy = false; }
        }

        /// <summary>A boost number changed: the row shows the preset it matches, or Custom.</summary>
        public static void Sync(XDebug x)
        {
            if (busy || x.Boost_Style == null) return;
            var v = Values(x);
            foreach (var xv in v) if (xv == null) return;
            int match = Custom;
            for (int p = 0; p < Presets.Length && match == Custom; p++)
            {
                bool same = true;
                for (int i = 0; i < v.Length; i++) if (Mathf.Abs(v[i].Value - Presets[p][i]) > 0.001f) { same = false; break; }
                if (same) match = p;
            }
            if (x.Boost_Style.Value == match) return;
            busy = true;
            try { x.Boost_Style.Value = match; }
            finally { busy = false; }
        }

        /// <summary>Called once the five numbers and the row exist.</summary>
        public static void Wire(XDebug x)
        {
            foreach (var xv in Values(x)) if (xv != null) xv.OnChangeValue += _ => Sync(x);
            Sync(x);
        }
    }
}
