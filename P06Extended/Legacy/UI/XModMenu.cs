using UnityEngine;

namespace P06X
{
    using SpeedType = XDebug.CustomSpeedMultiplier.LUASpeedType;

    /// <summary>
    /// What is in the mod menu. The names are also the names in user_settings.xml; use Title to show another one.
    /// </summary>
    public class XModMenu : Singleton<XModMenu>
    {
        private const float NoLimit = float.PositiveInfinity;

        private void Awake()
        {
            this.Menu = new XUIMenu("P-06<color=#4DA8FF>X</color>  " + XDebug.P06X_VERSION, KeyCode.F12);
            this.Canvas = this.Menu.gameObject.transform.parent.GetComponent<Canvas>();
            XDebug x = XSingleton<XDebug>.Instance;

            this.Menu.AddSection(new XUISection("Moves", true))
                .AddItem(new XUIToggleButton("Boost", x.Moveset_Boost)
                    .Describe("Hold LT to boost. LT and RT together reset the camera."))
                .AddItem(new XUIToggleButton("Drift", x.Moveset_Drift)
                    .Describe("Hold B while steering at speed to slide around the corner."))
                .AddItem(new XUIToggleButton("Spin Dash for Everyone", x.Moveset_SpinDash)
                    .Describe("Hold Y on the ground, then let go. Blaze and Omega use RT, Elise uses X."))
                .AddItem(new XUIToggleButton("Double Jump", x.Moveset_DoubleJump)
                    .Describe("Sonic: in the air, let go of the stick and press A for a second hop. With the stick it is a jump dash."))
                .AddItem(new XUIToggleButton("Wall Jump", x.Moveset_WallJumping)
                    .Describe("Jump at a wall to hold on to it, then press A to jump off."))
                .AddItem(new XUIToggleButton("Free Water Sliding", x.Moveset_FreeWaterSliding)
                    .Describe("Run across water as long as you are fast enough."))
                .AddItem(new XUIToggleButton("Climb All Walls", x.Moveset_ClimbAll)
                    .Describe("Knuckles can climb every wall, not only the marked ones."))
                .AddItem(new XUIToggleButton("Keep Speed in the Air", x.Moveset_KeepAirSpeed)
                    .Describe("Jumps and dashes keep your speed, and after a homing attack you get back the speed you had before it."))
                .AddItem(new XUIToggleButton("After Homing Movement", x.Moveset_AHMovement)
                    .Describe("Lets you move right after a homing attack. The game normally stops you there."))
                .AddItem(new XUIFloatAdjuster("AHM Max Speed", x.Moveset_AHMovementMaxSpeed, -1f, 1f, 1, 0f, NoLimit)
                    .Title("After Homing Speed").Describe("The fastest you can move during the short hop after a homing attack."));

            this.Menu.AddSection(new XUISection("Boost"))
                .AddItem(new XUIFloatAdjuster("Base Speed", x.Boost_BaseSpeed, -2f, 2f, 0, 0f, NoLimit)
                    .Describe("The speed of the first boost, in metres per second."))
                .AddItem(new XUIFloatAdjuster("Speed Limit", x.Boost_MaxSpeed, -2f, 2f, 0, 0f, NoLimit)
                    .Describe("Boosting again and again stops at this speed. 0 turns the limit off."))
                .AddItem(new XUIFloatAdjuster("Delta Speed", x.Boost_NextLevelDeltaSpeed, -1f, 1f, 0, 0f, NoLimit)
                    .Title("Speed per Level").Describe("How much faster each further boost is than the one before."))
                .AddItem(new XUIFloatAdjuster("Level Up Threshold", x.Boost_NextLevelThreshold, -1f, 1f, 1, 0f, NoLimit)
                    .Describe("How close to the current level's speed you must be for the next boost to be faster."))
                .AddItem(new XUIFloatAdjuster("Turn speed", x.Boost_RotSpeed, -0.5f, 0.5f, 1, 0f, NoLimit)
                    .Title("Turn Speed").Describe("How quickly you can steer while boosting."))
                .AddItem(new XUIFloatAdjuster("Acceleration time", x.Boost_AccelTime, -0.05f, 0.05f, 2, 0.01f, NoLimit)
                    .Title("Acceleration Time").Describe("Seconds until the boost reaches its full speed."));

            this.Menu.AddSection(new XUISection("Drift"))
                .AddItem(new XUIFloatAdjuster("Drift turn speed", x.Drift_TurnSpeed, -10f, 10f, 0, 30f, NoLimit)
                    .Title("Turn Speed").Describe("The sharpest turn while drifting, in degrees per second."))
                .AddItem(new XUIFloatAdjuster("Drift exit burst", x.Drift_BurstPower, -0.1f, 0.1f, 1, 0f, NoLimit)
                    .Title("Exit Burst").Describe("Extra speed when you let go of the drift. 0 keeps the speed you have."))
                .AddItem(new XUIFunctionButton("Edit drift pose", delegate
                {
                    XSonicPose.CreateFile();
                    x.Log("Edit Plugins\\P06X\\drift_pose.txt, changes show while drifting", 5f, 14f);
                }).Title("Edit Drift Pose").Describe("Creates drift_pose.txt in Plugins\\P06X. Changes in it show while you drift."));

            // The global multiplier has to stay above the others: it sets all of them, also while the settings are loaded
            this.Menu.AddSection(new XUISection("Speed"))
                .AddItem(Multiplier("Global Speed Multiplier", x.EverySpeedMultiplier).Title("Everything")
                    .Describe("Sets all the multipliers below at once. 1 is the normal speed."))
                .AddItem(Multiplier("Ground", x.SM[SpeedType.Ground]).Describe("Running speed."))
                .AddItem(Multiplier("Air", x.SM[SpeedType.Air]).Describe("Speed while jumping and falling."))
                .AddItem(Multiplier("Spindash", x.SM[SpeedType.Spindash]).Title("Spin Dash").Describe("Spin dash speed."))
                .AddItem(Multiplier("Flying", x.SM[SpeedType.Flying]).Describe("Flying and gliding speed."))
                .AddItem(Multiplier("Climbing", x.SM[SpeedType.Climb]).Describe("Climbing speed."))
                .AddItem(Multiplier("Homing", x.SM[SpeedType.Homing]).Title("Jump Dash").Describe("Speed of the dash in the air."))
                .AddItem(Multiplier("H. Attack", x.SMHomingAttackFasterBy).Title("Homing Attack").Describe("How fast the homing attack reaches its target."))
                .AddItem(Multiplier("After H. Rotation", x.SMAfterHomingRotation).Title("Turning After Homing").Describe("How quickly you can turn after a homing attack."));

            this.Menu.AddSection(new XUISection("Cheats"))
                .AddItem(new XUIToggleButton("Always Invincible", x.Invincible).Describe("Nothing hurts you."))
                .AddItem(new XUIToggleButton("Infinite Gauge", x.InfiniteGauge).Describe("The action gauge never runs out."))
                .AddItem(new XUIToggleButton("Infinite Rings", x.InfiniteRings).Describe("You never run out of rings."))
                .AddItem(new XUIToggleButton("Infinite Lives", x.InfiniteLives).Describe("You never run out of lives."))
                .AddItem(new XUIToggleButton("Water immunity", x.Cheat_IgnoreWaterDeath).Title("Water Immunity").Describe("Deep water doesn't kill you."))
                .AddItem(new XUIToggleButton("Faster Chain Jump", x.Cheat_ChainJumpZeroDelay).Describe("Jump from a chain jump pad at any time, without waiting."))
                .AddItem(new XUIToggleButton("Maxed Out Gems", x.MaxedOutGems).Describe("All of Sonic's gems are at their highest level. Switch it on inside a stage."))
                .AddItem(new XUIFunctionButton("Get All Gems", () => XDebug.Cheats.GetAllGems()).Describe("Gives Sonic every gem."))
                .AddItem(new XUIFunctionButton("Get Light Memory Shard", () => XDebug.Cheats.GetLightMemoryShard()).Describe("Gives you the Light Memory Shard."))
                .AddItem(new XUIFunctionButton("Get Lotus of Resilience", () => XDebug.Cheats.GetLotus()).Describe("Gives you the Lotus of Resilience."))
                .AddItem(new XUIFunctionButton("Get Flame of Control", () => XDebug.Cheats.GetFlame()).Describe("Gives you the Flame of Control."))
                .AddItem(new XUIFunctionButton("Get Sigil of Awakening", () => XDebug.Cheats.GetSigil()).Describe("Gives you the Sigil of Awakening."))
                .AddItem(new XUIStringInput("Teleport location", x.TeleportLocation).Title("Teleport To").Describe("The name of a level section, for example wvo_a_sn. Press Enter, then Teleport."))
                .AddItem(new XUIFunctionButton("TELEPORT", () => x.TeleportToSection(x.TeleportLocation.Value)).Title("Teleport").Describe("Loads the section above."));

            this.Menu.AddSection(new XUISection("Display and Controls"))
                .AddItem(new XUIToggleButton("Speedometer", x.Extra_DisplaySpeedo).Describe("Shows your speed in the bottom right corner."))
                .AddItem(new XUIToggleButton("Ultra Smooth FPS", x.UltraSmoothFPS).Describe("Runs the game at the refresh rate of your monitor."))
                .AddItem(new XUIToggleButton("FDT Fix (Beta)", x.Other_UltraFPSFix).Title("Mach Speed Fix (Beta)").Describe("Corrects Mach Speed Sonic's steering with Ultra Smooth FPS."))
                .AddItem(new XUIToggleButton("LB/RB Camera", x.Other_OgCameraControls).Describe("LB and RB turn the camera. The side dodge moves to LT + LB or RB."))
                .AddItem(new XUIToggleButton("Custom Music", x.PlayCustomMusic).Describe("Plays the music files in Plugins\\P06X instead of the stage music."))
                .AddItem(new XUIToggleButton("Version check", x.Other_CheckP06Version).Title("Version Check").Describe("Warns you when this P-06 version is not the one the mod was made for."));

            this.Menu.AddSection(new XUISection("Settings"))
                .AddItem(new XUIToggleButton("Load automatically", x.Saving_AutoLoad).Title("Load Automatically").Describe("Loads your settings when the game starts."))
                .AddItem(new XUIToggleButton("Save automatically", x.Saving_AutoSave).Title("Save Automatically").Describe("Saves your settings when you close this menu."))
                .AddItem(new XUIFunctionButton("Save Settings", () => x.SaveSettings()).Describe("Saves everything in this menu now."))
                .AddItem(new XUIFunctionButton("Load Settings", () => x.LoadSettings()).Describe("Goes back to the last saved settings."))
                .AddItem(new XUIFunctionButton("Reset to Defaults", delegate
                {
                    this.Menu.ResetToDefault();
                    x.Log("All options are back to <color=#00ee00>default</color>", 2f, 16f);
                }).Describe("Puts every option back to how it is in a fresh install."));
        }

        private static XUIItem Multiplier(string name, XValue<float> value) => new XUIFloatAdjuster(name, value, -0.05f, 0.05f, 2, 0f, NoLimit);

        public Canvas Canvas;

        public XUIMenu Menu;
    }
}
