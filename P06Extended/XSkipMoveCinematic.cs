namespace P06X
{
    using HarmonyLib;

    /// <summary>
    /// "Skip Chaos Blast and Super Camera" (Camera_SkipMoveCinematic, off): Shadow's Chaos Blast (Shadow.StateChaosBlastStart) and
    /// Sonic's Super transformation (SonicNew.StateTransformStart) swing the camera round with PlayerCamera.PlayCinematic. With the
    /// switch on only those two calls are dropped, so the camera stays in its normal state. The moves keep their own timers (3.85 s
    /// and 2.5 s), which never wait for the camera; the game itself already skips the transform pan when a wall is in front of Sonic.
    /// Level cutscenes (CutsceneArea) use other animation names and are never touched.
    /// </summary>
    internal static class SkipMoveCinematic
    {
        private static bool On => XDebug.Instance?.Camera_SkipMoveCinematic != null && XDebug.Instance.Camera_SkipMoveCinematic.Value;

        [HarmonyPatch(typeof(PlayerCamera), nameof(PlayerCamera.PlayCinematic))]
        private static class Patch
        {
            private static bool Prefix(string Animation) => !(On && (Animation == "Chaos Blast" || Animation == "Sonic Transform"));
        }
    }
}
