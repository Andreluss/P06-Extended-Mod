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

            this.moveSections = new System.Collections.Generic.List<XUISection>();
            this.moveSections.Add(this.Menu.AddSection(new XUISection("Boost & Drift", true))
                .AddItem(new XUIToggleButton("Boost", x.Moveset_Boost)
                    .HowTo("Sonic, Shadow, snowboard", "Hold {LT}. Let go and press again for the next, faster level.")
                    .Describe("A burst of speed that breaks through enemies. It also works in the air, on rails and on speed panels.")
                    .Hint("Sonic can only boost with no gem selected. {LT} and {RT} together reset the camera."))
                .AddItem(new XUIChoice("Boost Style", x.Boost_Style, "Default", "Unleashed", "Turbo", "Custom")
                    .SkipWhenCycling(BoostStyle.Custom)
                    .Describe("How fast the boost is. Default is the Adventure style boost the Hidden Palace was tested with. Unleashed is one flat fast boost. Turbo has no speed limit, like the older versions of the mod. Custom means you changed the numbers yourself in Advanced.")
                    .Under(x.Moveset_Boost, v => v))
                .AddItem(new XUIToggleButton("Boost Hugs Curved Ground", x.Moveset_BoostCurveStick)
                    .Describe("While boosting, ground that curves up into you (a loop, a half-pipe, a banked wall) holds you on it, harder the faster you go. Flat ground, ramp tops and crests are not changed, so you still launch off them.")
                    .Under(x.Moveset_Boost, v => v))
                .AddItem(new XUIToggleButton("Drift", x.Moveset_Drift)
                    .HowTo("Sonic", "Hold {B} while running fast and steer into the corner.")
                    .Describe("Slides around sharp corners without losing speed. The sparks change colour as the drift charges.")
                    .Hint("Press {A} to jump out of a drift."))
                .AddItem(new XUIToggleButton("Hard Drift", x.Moveset_HardDrift)
                    .HowTo("Sonic", "While drifting: keyboard, hold only the side arrow. Stick: push fully sideways.")
                    .Describe("The drift turns much tighter, about 300 degrees a second, and sheds speed for it, down to about 60% at the tightest, so right-angle corners can be taken. Up and a side arrow together, or the stick only partly sideways, is the normal drift. Off: the drift never turns tighter than the Drift Turn Speed setting.")
                    .Under(x.Moveset_Drift, v => v))
                .AddItem(new XUIToggleButton("Drift Grip Holds at Speed", x.Moveset_DriftGripAtSpeed)
                    .Describe("Above 35 m/s the drift turns faster in step with the speed (up to twice), so the same stick angle makes the same arc at boost speed instead of a wider one.")
                    .Under(x.Moveset_Drift, v => v))
                .AddItem(new XUIChoice("Drift Shoes (Gold first)", x.Moveset_DriftShoes, "Off", "Gold Runes", "Energy Sole").Title("Drift Shoes")
                    .Describe("Sonic's shoes get an upgrade with the drift: a gold band and rune lines round the sole and an emerald gem on the buckle; or a glowing see-through blue sole, with a ring of light under each shoe and short blue streaks while drifting. Only while the drift is on.")
                    .Under(x.Moveset_Drift, v => v))
                .AddItem(new XUIChoice("Sole Echoes (2 first)", x.Moveset_DriftShoeEchoes, "Off", "1", "2", "4", "6").Title("Sole Echoes")
                    .Describe("While drifting, faint copies of the shoes' glowing sole outline trail behind each shoe, each one further back, fainter and a little smaller. Off: only the one outline.")
                    .Under(x.Moveset_Drift, v => v).Under(x.Moveset_DriftShoes, v => v != 0))
                .AddItem(new XUIChoice("Sole Echo Spacing", x.Moveset_DriftShoeEchoSpacing, "Tight", "Medium", "Wide")
                    .Describe("How far apart the sole echoes trail behind the shoe: Tight 7 cm, Medium 12 cm, Wide 20 cm between copies, the same at any speed.")
                    .Under(x.Moveset_Drift, v => v).Under(x.Moveset_DriftShoes, v => v != 0).Under(x.Moveset_DriftShoeEchoes, v => v != 0)));

            this.moveSections.Add(this.Menu.AddSection(new XUISection("Moves"))
                .AddItem(new XUIToggleButton("Side Dodge", x.Moveset_Dodge)
                    .HowTo("Everyone except the snowboard", "{LB} or {RB}")
                    .Describe("A quick step to the side that keeps your speed.")
                    .Hint("With LB/RB Turn the Camera switched on, hold {LT} and press {LB} or {RB}."))
                .AddItem(new XUIToggleButton("Air Dodge Hop", x.Moveset_AirDodgeHop)
                    .HowTo("Everyone except the snowboard", "{LB} or {RB} in the air")
                    .Describe("A side dodge in the air gives a slight hop with a trick, once until you land, hit something with a homing attack or touch a spring. Off: air dodges as often as you like, without the hop.")
                    .Under(x.Moveset_Dodge, v => v))
                .AddItem(new XUIToggleButton("Stomp", x.Moveset_Stomp)
                    .HowTo("Sonic, Shadow, Mach Speed Sonic", "{B} in the air")
                    .Describe("Dives straight down. Hold a direction while landing to go on rolling.")
                    .Hint("Sonic's bounce of the normal game is still on {X}."))
                .AddItem(new XUIToggleButton("Bound Keeps Speed", x.Moveset_BoundKeepSpeed)
                    .HowTo("Sonic", "{X} in the air")
                    .Describe("Sonic's bound attack keeps the speed he goes in with, through every bounce and the landing, so you can chain bounces at running speed. The bounce height is the normal game's. Pull the stick back to slow down.")
                    .Hint("Off: each bounce costs 4 m/s, as in the normal game."))
                .AddItem(new XUIToggleButton("Double Jump", x.Moveset_DoubleJump)
                    .HowTo("Sonic", "In the air, let go of the stick and press {A}.")
                    .Describe("A second, lower hop with a flip.")
                    .Hint("With the stick pushed, or with a target in front of you, {A} is still the jump dash and the homing attack. Letting go of the stick is the price of the second jump."))
                .AddItem(new XUIChoice("Double Jump Style", x.Moveset_DoubleJumpStyle, "Back Flip", "Twist", "Grind Trick", "Rainbow Pose", "Spring Pose")
                    .Describe("The animation of the second jump. Only the look changes: the height, the timing and the control are the same, and you can still attack out of it.")
                    .Under(x.Moveset_DoubleJump, v => v))
                .AddItem(new XUIToggleButton("Mach Speed Second Jump", x.Moveset_MachSecondJump)
                    .HowTo("Mach Speed Sonic", "{A} in the air")
                    .Describe("A second jump in the mach speed sections."))
                .AddItem(new XUIToggleButton("Edge Teeter", x.Moveset_EdgeTeeter)
                    .HowTo("Everyone on foot", "Stop or walk slowly at a ledge")
                    .Describe("Stopping at a ledge, or walking slowly into one, plays the balancing animation instead of only after a brake. Hold the stick toward the ledge to walk off. Running at speed goes over as before."))
                .AddItem(new XUIToggleButton("Spin Dash for Everyone", x.Moveset_SpinDash)
                    .HowTo("Tails, Knuckles, Rouge, Silver, Amy; Blaze, Omega; Elise", "Hold {Y} on the ground and let go. Blaze and Omega use {RT}, Elise uses {X}.")
                    .Describe("Charges up and rolls off at high speed, like Sonic's own spin dash.")
                    .Hint("{A} jumps out of it, the same button again stops it."))
                .AddItem(new XUIToggleButton("Free Water Sliding", x.Moveset_FreeWaterSliding)
                    .HowTo("Everyone", "Jump or drop onto the water while running fast.")
                    .Describe("Run across water as long as you are fast enough.")
                    .Title("Run on Water"))
                .AddItem(new XUIToggleButton("Vines and Ropes for Everyone", x.Moveset_SharedObjects)
                    .Describe("Every character can use the ropes, the vines and the orca, which the normal game keeps for some of them.")));

            this.moveSections.Add(this.Menu.AddSection(new XUISection("Walls"))
                .AddItem(new XUIToggleButton("Wall Jump", x.Moveset_WallJumping)
                    .HowTo("Everyone except Knuckles and Rouge", "Jump at a wall, then press {A}.")
                    .Describe("Holds on to a wall for a moment and jumps off it. A moving wall carries you along; a very fast one throws you off.")
                    .Hint("With the Realistic style you climb between two facing walls, not up a single one."))
                .AddItem(new XUIChoice("Wall Jump Style", x.Moveset_WallJumpStyle, "Realistic", "Classic")
                    .Describe("Realistic: you jump clearly away from the wall, a little higher than a normal jump, and less with each wall jump in a row; after three, or on the same wall twice, you have to land first. You slide down a wall after a short grip. Classic: the wall jump of P-06X 2.x, which climbs any wall.")
                    .Under(x.Moveset_WallJumping, v => v))
                .AddItem(new XUIToggleButton("Wall Jump Only on Tall Walls", x.Moveset_WallJumpTallWalls)
                    .Describe("Realistic style: you only hold on to a wall that goes on at least 1.5 m above your hands, so the side of a walkway, a low ledge or the edge of the floor you just ran off at speed doesn't catch you. Dropping off an edge slowly, you can still grab its face for a moment. Off: any wall catches you.")
                    .Title("Only on Tall Walls")
                    .Under(x.Moveset_WallJumping, v => v).Under(x.Moveset_WallJumpStyle, v => v == 0))
                .AddItem(new XUIChoice("Wall Run (Marked first)", x.Moveset_WallRunMode, "Off", "Marked Walls")
                    .HowTo("Sonic", "Jump along a tall wall at high speed, grazing it at a shallow angle.")
                    .Describe("At the Wall Run Min Speed (28 m/s by default) or more, grazing a near-vertical wall holds Sonic on it for up to 1.6 s, leaning toward the wall with the run animation; he lets go when he slows down or where the wall ends. Marked Walls: only walls a level marks for it. It can let go of a wall early or hold on at an odd angle.")
                    .Hint("Press {A} to jump off, away from the wall. Running head-on into a wall still bonks or wall jumps.")
                    .Title("Wall Run"))
                .AddItem(new XUIFloatAdjuster("Wall Run Min Speed", x.Moveset_WallRunMinSpeed, -2f, 2f, 0, 12f, 40f)
                    .HowTo("Sonic, with Wall Run on", "Jump along a tall wall at this speed or more.")
                    .Describe("The speed a wall run starts at, 12 to 40 m/s (28 by default, about boost speed). He lets go at two thirds of it (at most 18 m/s). Below 28 the speed fades slower on the wall, so a slow run still lasts about a second.")
                    .Hint("Below 28 m/s the stick has to point along the way you fly, so walls don't grab you on a slow jump past them.")
                    .Title("Min Speed (m/s)")
                    .Under(x.Moveset_WallRunMode, v => v > 0))
                .AddItem(new XUIToggleButton("Easy Wall Run", x.Moveset_WallRunEasy)
                    .HowTo("Sonic, with Wall Run on", "Boost along a wall, or along the library's book walls.")
                    .Describe("On: the wall run is smooth and forgiving. Sonic follows bends in the wall without snapping, passes things sticking out of it, and keeps running when the wall has a short gap. On the library's book walls there is no time limit: boost along them, even from the ground, and he runs on the books until you jump, steer away or slow down. Off: the wall run as before.")
                    .Hint("On a book wall, hold the stick away from the wall to drop back to the floor.")
                    .Under(x.Moveset_WallRunMode, v => v > 0))
                .AddItem(new XUIToggleButton("Climb All Walls", x.Moveset_ClimbAll)
                    .HowTo("Knuckles", "Jump or glide at any wall.")
                    .Describe("Knuckles can climb every wall, not only the marked ones.")
                    .Title("Climb All Walls (Knuckles)"))
                .AddItem(new XUIToggleButton("Slippery Walls", x.Moveset_SlipperyWalls)
                    .HowTo("Everyone", "Jump at a crystal or glass wall in the Hidden Palace.")
                    .Describe("Smooth walls in the Hidden Palace can't be wall jumped or climbed. Off: every wall can.")));

            this.moveSections.Add(this.Menu.AddSection(new XUISection("Speed & Objects"))
                .AddItem(new XUIToggleButton("Keep Speed in the Air", x.Moveset_KeepAirSpeed)
                    .Describe("Jumps and dashes keep your speed. A homing attack flies at least as fast as you came in, and after the hit you go on at that speed, also through a chain. Off: the game's normal air speeds."))
                .AddItem(new XUIToggleButton("Keep Speed on Objects", x.Moveset_KeepObjectSpeed)
                    .Describe("Springs, jump panels, rainbow rings, dash panels, rails and light dash rows never slow you down: they send you on at their own speed or yours, whichever is higher. Springs that point straight up launch as normal."))
                .AddItem(new XUIToggleButton("Faster Speed Panels", x.Moveset_SpeedPanels)
                    .Describe("Speed panels always add speed. In the normal game they slow you down when you are already faster."))
                .AddItem(new XUIToggleButton("After Homing Movement", x.Moveset_AHMovement)
                    .Describe("Lets you move right after a homing attack. The game normally stops you there."))
                .AddItem(new XUIFloatAdjuster("AHM Max Speed", x.Moveset_AHMovementMaxSpeed, -1f, 1f, 1, 0f, NoLimit)
                    .Title("After Homing Speed").Describe("The fastest you can move during the short hop after a homing attack.")
                    .Title("After Homing Speed (m/s)")
                    .Under(x.Moveset_AHMovement, v => v))
                .AddItem(new XUIToggleButton("Light Dash from Farther", x.Levels_LightDashReach)
                    .HowTo("Sonic", "Press {Y} near a ring row in the Hidden Palace.")
                    .Describe("At high speed a light dash starts from up to 14 m away from a ring row, not just 5 m. Off: the game's normal reach.")));

            this.Menu.AddSection(new XUISection("Camera"))
                .AddItem(new XUIToggleButton("LB/RB Camera", x.Other_OgCameraControls).Describe("{LB} and {RB} turn the camera, as in the normal game. The side dodge moves to {LT} with {LB} or {RB}.")
                    .Title("LB/RB Turn the Camera"))
                .AddItem(new XUIToggleButton("Guided Camera", x.Levels_GuidedCamera)
                    .Describe("In sharp turns of the Hidden Palace the camera swings smoothly round ahead of you, so you see the bend before you reach it. Moving the camera yourself pauses it for 2 seconds. Off: the normal camera.")
                    .Title("Guided Camera in Turns"))
                .AddItem(new XUIToggleButton("Guided Camera: Lock Stick Direction", x.Levels_GuidedCameraLock)
                    .Describe("While the guided camera turns, a held stick keeps pointing the same way in the world (as in Generations and Unleashed) until you let go or move it. Off: the stick follows the camera as usual.")
                    .Title("Lock Stick Direction")
                    .Under(x.Levels_GuidedCamera, v => v))
                .AddItem(new XUIToggleButton("Camera Hints", x.Levels_CameraHints)
                    .Describe("On marked descents in the Hidden Palace the camera swings up behind you and tilts down so you see what you run into. Off: the normal camera.")
                    .Title("Guided Camera on Descents"))
                .AddItem(new XUIToggleButton("Skip Special Move Camera", x.Camera_SkipMoveCinematic)
                    .Describe("Keeps the normal camera during Shadow's Chaos Blast and the Super Sonic transformation."));

            this.Menu.AddSection(new XUISection("Camera Smoothing"))
                .AddItem(new XUIToggleButton("Camera: Ease Collision Zoom", x.Camera_CollisionEase)
                    .Describe("When a wall or pillar briefly pushes the camera in, it comes back out smoothly instead of snapping in and out, and ignores a graze that lasts a single physics step. A longer push still pulls it in at once. Off: the game's instant zoom.")
                    .Title("Smooth Zoom at Walls"))
                .AddItem(new XUIToggleButton("Camera: Smooth Slope Changes", x.Camera_NormalSmooth)
                    .Describe("On stairs, kerbs, small ramps and joints in the ground the camera's aim glides over the change instead of snapping or shaking. Only on the ground; in the air the camera is the game's. On some bumpy ramps it can make the camera bob more. Off: the game's camera.")
                    .Title("Smooth Slope Camera (Experimental)"));

            XUISection palace = this.Menu.AddSection(new XUISection("Hidden Palace"));
            palace
                .AddItem(new XUIToggleButton("Fast Respawn in Bonus Levels", x.Levels_FastRespawn)
                    .Describe("After a death or retry in the Hidden Palace, the level is reused instead of being built again, so there is no long freeze. Off: it is rebuilt every time.")
                    .Title("Fast Respawn"))
                .AddItem(new XUIToggleButton("Falling Floor Slabs", x.Levels_FallSlabs)
                    .Describe("Some floor slabs in the Hidden Palace shake, crack and drop away a moment after you step on them, then come back. Off: they stay put."))
                .AddItem(new XUIToggleButton("Fast Closing Gates", x.Levels_FastGates)
                    .Describe("Stone gates in the Hidden Palace drop fast and shut fully behind you; they stop above you if you stand under them."))
                .AddItem(new XUIToggleButton("Homing onto Rails", x.Levels_RailHoming)
                    .Describe("A homing attack in the Hidden Palace can target rails when no enemy is in reach, landing you on the grind."))
                // "Press Shadows" (Levels_PressShadows) is out of the 3.0 menu: the Hidden Palace has no stone presses; the field keeps its default
                .AddItem(new XUIToggleButton("Aggressive Shadows", x.Levels_AggressiveShadows)
                    .Describe("Mephiles' shadows in the Hidden Palace come for you and attack, glowing red-white just before they lunge or shoot. Off: they only float, as in the base game's chase mode.")
                    .Title("Aggressive Shadow Enemies"))
                .AddItem(new XUIToggleButton("Opening Dialogue", x.Levels_OpeningDialogue)
                    .Describe("Plays the longer opening with Knuckles and Sonic talking. Off is the short opening. Changes when the level loads again."))
                .AddItem(new XUIToggleButton("Run In at the Start", x.Levels_StartRunIn)
                    .Describe("When you restart the Hidden Palace, Sonic runs in instead of standing at the back wall. Off: you start standing still."));
            AddPalaceMusicRow(palace, x);

            // The tunnel fight is not released: its tuning rows (Chase Checkpoints, Quick Chase Camera, More Mephiles Attacks,
            // Falls Cost Rings in the Chase) are out of the menu; their fields stay, so the levels DLL keeps their defaults.
            this.Menu.AddSection(new XUISection("Mephiles"))
                // saved as "Mephiles Ending (None first)" since 23 Dec 04:00, so a Cliffhanger stored by earlier builds is not loaded
                .AddItem(new XUIChoice("Mephiles Ending (None first)", x.Levels_MephilesEndingChoice, "None", "Cliffhanger").Title("Mephiles Ending")
                    .Describe("None: the level ends at the goal ring. Cliffhanger: Mephiles appears at the end and the screen goes to a 'TO BE CONTINUED' card."))
                .AddItem(new XUIToggleButton("Skip Chase Cutscenes", x.Levels_ChaseIntroSkip)
                    .Describe("Press {A} to skip the Mephiles cutscene. Off: it always plays in full.")
                    .Title("Skip Mephiles Cutscene").Under(x.Levels_MephilesEndingChoice, v => v == 1));

            this.Menu.AddSection(new XUISection("Levels: Safety"))
                .AddItem(new XUIToggleButton("Push Free When Stuck", x.Levels_Unpin)
                    .Describe("Nudges your character forward when the level holds them in place. Only where there is floor ahead."))
                .AddItem(new XUIToggleButton("Void Net (return from falls behind walls)", x.Levels_VoidNet)
                    .Describe("In the Hidden Palace, a fall into nothing (out behind a wall or through a gap) is undone and you are put back where you left the level; the level's designed pits still count. Changes when the level loads again or you retry. Off: such falls are only logged.")
                    .Title("Void Net"))
                .AddItem(new XUIToggleButton("Void Net: Fade and Ring Cost", x.Levels_VoidNetCost)
                    .Describe("With the void net on, being put back comes with a short dark fade and costs up to 10 rings, scattered like a hit (with no rings you lose nothing). Off: instant and free. Works with the levels update from 23 December.")
                    .Title("Fade and Ring Cost")
                    .Under(x.Levels_VoidNet, v => v))
                .AddItem(new XUIToggleButton("Floor Guard", x.Levels_FloorGuard)
                    .Describe("Master switch for the Hidden Palace's floor checks: off switches the floor and wall rescues below off as well. Off: no rescue."))
                .AddItem(new XUIToggleButton("Floor Rescue", x.Levels_FloorRescue)
                    .Describe("If you slip through a floor in the Hidden Palace, you are put back on top of it. Off: it is only logged. Works with the levels update from 23 December.")
                    .Under(x.Levels_FloorGuard, v => v))
                .AddItem(new XUIToggleButton("Wall Rescue", x.Levels_WallRescue)
                    .Describe("If you step through a wall in the Hidden Palace with nothing under you, you are put back on the floor next to it. Off: it is only logged. Works with the levels update from 23 December.")
                    .Under(x.Levels_FloorGuard, v => v));

            this.Menu.AddSection(new XUISection("Display and Controls"))
                .AddItem(new XUIToggleButton("Move Effects", x.Extra_MoveEffects).Describe("The light streaks, rings and afterimages of the mod's moves."))
                .AddItem(new XUIToggleButton("Speedometer", x.Extra_DisplaySpeedo).Describe("Shows your speed in the bottom right corner."))
                .AddItem(new XUIToggleButton("Ultra Smooth FPS", x.UltraSmoothFPS).Title("Ultra Smooth FPS (Experimental)").Describe("Runs the physics at your monitor's refresh rate for smoother motion above 60 Hz. Side effects: some moves behave a little differently (for example the Spin Dash slows down faster)."))
                .AddItem(new XUIToggleButton("FDT Fix (Beta)", x.Other_UltraFPSFix).Title("Physics Rate Corrections").Describe("With Ultra Smooth FPS, corrects moves that otherwise change with the physics rate: Mach Speed Sonic's steering and the Spin Dash roll (without it the roll stops sooner). Off: no corrections.")
                    .Under(x.UltraSmoothFPS, v => v))
                .AddItem(new XUIToggleButton("Custom Music", x.PlayCustomMusic).Describe("Plays the music files in Plugins\\P06X instead of the stage music."))
                .AddItem(new XUIToggleButton("Character Switch", x.Other_CharacterSwitch)
                    .HowTo("In any stage", "Hold {LT} and press left or right on the D-pad, or press 1 to 0, - and = on the keyboard.")
                    .Describe("Changes the character while you play."))
                .AddItem(new XUIToggleButton("Hotkeys", x.Other_Hotkeys)
                    .Describe(Hotkeys).Hint("F12 always works, also with the hotkeys switched off. Backspace works too while Menu on Controller is on."))
                .AddItem(new XUIToggleButton("Menu on Controller", x.Other_PadMenu)
                    .Describe("{Back} (View, or Backspace on the keyboard) opens and closes this menu. The d-pad or the left stick moves, {A} switches, left and right change values, {LB} and {RB} jump between sections, {B} closes. While the menu is open the game ignores the controller."))
                .AddItem(new XUIToggleButton("Ignore Input in Background", x.Other_FocusOnly)
                    .Describe("The game doesn't react to keys and buttons while you use another window."));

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
                .AddItem(new XUIFunctionButton("Get Sigil of Awakening", () => XDebug.Cheats.GetSigil()).Describe("Gives you the Sigil of Awakening."));

            this.Menu.AddSection(new XUISection("Settings"))
                .AddItem(new XUIToggleButton("Load automatically", x.Saving_AutoLoad).Title("Load Automatically").Describe("Loads your settings when the game starts."))
                .AddItem(new XUIToggleButton("Save automatically", x.Saving_AutoSave).Title("Save Automatically").Describe("Saves your settings when you close this menu."))
                .AddItem(new XUIFunctionButton("Save Settings", () => x.SaveSettings()).Describe("Saves everything in this menu now."))
                .AddItem(new XUIFunctionButton("Load Settings", () => x.LoadSettings()).Describe("Goes back to the last saved settings."))
                .AddItem(new XUIFunctionButton("All Moves Off", () => this.SwitchMoves(false))
                    .Describe("Switches off the moves in Boost & Drift, Moves, Walls and Speed & Objects, Wall Run too, so the characters move as in the normal game. Level, camera and display options are not touched."))
                .AddItem(new XUIFunctionButton("All Moves On", () => this.SwitchMoves(true))
                    .Title("All Moves to Default").Describe("Puts the moves in Boost & Drift, Moves, Walls and Speed & Objects back to how they are in a fresh install."))
                .AddItem(new XUIFunctionButton("Reset to Defaults", delegate
                {
                    this.Menu.ResetToDefault();
                    x.Log("All options are back to <color=#00ee00>default</color>", 2f, 16f);
                }).Describe("Puts every option back to how it is in a fresh install."))
                .AddItem(new XUIToggleButton("Version check", x.Other_CheckP06Version).Title("Version Check").Describe("Warns you when this P-06 version is not the one the mod was made for."));

            // Advanced: the number settings most players never need. To show them under Developer instead, pass developer to AddAdvancedRows.
            XUISection advanced = this.Menu.AddSection(new XUISection("Advanced"));
            AddAdvancedRows(advanced, x);

            // Hidden Palace performance (levels DLL rc5): each takes effect from the next level load
            this.Menu.AddSection(new XUISection("Performance (Hidden Palace)"))
                // a new saved name (the row was the Developer switch "Build Water Flow at Load", default off): a stored off does not
                // carry over, so the new default on applies everywhere once
                .AddItem(new XUIToggleButton("Build the River While Loading", x.Levels_FlowBuildAtLoad)
                    .Describe("The river is built while the loading screen plays, so the short freeze a few seconds into play is gone. Loading takes about a second longer. Off: it is built after play starts."))
                .AddItem(new XUIToggleButton("River Reflection", x.Levels_FlowRiverMirror)
                    .Describe("The mirror-like reflection on the palace river. Off is faster in the giant hall, and the water looks paler. Changes when the level loads again."))
                .AddItem(new XUIToggleButton("Particle Budget", x.Levels_ParticleBudget)
                    .Describe("Far dust, mist and sparkle effects are thinned out or paused, near ones play in full. Off: every effect plays everywhere. Changes when the level loads again."))
                .AddItem(new XUIToggleButton("Far Water Reflection Trim", x.Levels_ReflectionTrim)
                    .Describe("Water far from you skips its live reflection. Off: every pool reflects all the time. Changes when the level loads again."))
                .AddItem(new XUIToggleButton("Draw Water Reflection Once", x.Levels_MirrorMainOnly)
                    .Describe("The pool reflection is drawn once per frame instead of twice. The picture stays the same."))
                .AddItem(new XUIFloatAdjuster("Water Reflection Only Near Water", x.Levels_MirrorRangeF, -10f, 10f, 0, 0f, 200f).Title("Reflection Only Near Water")
                    .Describe("Pools within this many metres refresh their reflection every frame. Farther pools refresh less often, and hidden pools do not refresh. 0 turns this off."))
                .AddItem(new XUIToggleButton("Reflection Refresh Budget", x.Levels_MirrorThrottle)
                    .Describe("Near pools refresh their reflection 30 times a second while you move and 5 times while you stand still."))
                .AddItem(new XUIFloatAdjuster("Outline Distance", x.Levels_OutlineFarF, -20f, 20f, 0, 0f, 1000f)
                    .Describe("Glow outlines are drawn up to this many metres away. 0 uses the game's own distance."))
                .AddItem(new XUIToggleButton("Far Shadows Rest", x.Levels_ShadowResleep)
                    .Describe("Shadows you have left far behind stop hunting you until you come back."))
                .AddItem(new XUIFloatAdjuster("Hide Far Enemies", x.Levels_FarEnemyHideF, -5f, 5f, 0, 0f, 500f)
                    .Describe("Sleeping enemies farther away than this many metres are not drawn. 0 draws them all."))
                .AddItem(new XUIToggleButton("Fewer Late Enemies", x.Levels_LateFoesOn)
                    .Describe("Leaves out three enemies near the end of the palace. Takes effect after a restart or a death."))
                .AddItem(new XUIChoice("Late Halls: Shadows", x.Levels_LateShadows, "As Set in the Game", "Shorter", "Off")
                    .Describe("Shadows in the last halls: as set in the game, shorter, or off."));

            // Hidden Palace performance (advanced): expert switches, all off / 0 by default
            this.Menu.AddSection(new XUISection("Hidden Palace performance (advanced)"))
                .AddItem(new XUIFloatAdjuster("Far Water Refresh Rate", x.Levels_MirrorFarRateF, -1f, 1f, 0, 2f, 30f)
                    .Describe("How many times a second a far pool refreshes its reflection while the camera moves."))
                .AddItem(new XUIToggleButton("Simple Reflection", x.Levels_MirrorLean)
                    .Describe("The reflection is drawn without shadows and small lamps."))
                .AddItem(new XUIFloatAdjuster("Reflection Distance", x.Levels_MirrorFarF, -10f, 10f, 0, 0f, 1000f)
                    .Describe("The reflection shows nothing farther away than this many metres. 0 shows everything."))
                .AddItem(new XUIChoice("Reflection Every N Frames", x.Levels_MirrorSkip, "0", "1", "2", "3", "4")
                    .Describe("The reflection is redrawn only every N-th frame. 0 redraws it every frame."))
                .AddItem(new XUIToggleButton("Outlines Off", x.Levels_OutlineOff)
                    .Describe("Turns the glow outlines off in the Hidden Palace."))
                .AddItem(new XUIToggleButton("Late Halls: Lamp Shadows Off", x.Levels_LateLampShadows)
                    .Describe("Lamps in the last halls cast no shadows."))
                .AddItem(new XUIToggleButton("Late Halls: Reflections Off", x.Levels_LateReflections)
                    .Describe("Turns the game's reflection setting off in the last halls and back on when you leave."))
                .AddItem(new XUIFloatAdjuster("Late Halls: Lamp Limit", x.Levels_LateLampKeepF, -1f, 1f, 0, 0f, 64f)
                    .Describe("At most this many lamps shine at once in the last halls, and the nearest stay on. 0 means no limit."))
                .AddItem(new XUIFloatAdjuster("Late Halls: Bright Lamp Limit", x.Levels_LatePixelLightsF, -1f, 1f, 0, 0f, 16f)
                    .Describe("At most this many lamps light a surface in full detail in the last halls. 0 leaves the game's setting."))
                .AddItem(new XUIFloatAdjuster("Enemy Wake Distance", x.Levels_ShadowWakeSeenF, -2f, 2f, 0, 16f, 50f)
                    .Describe("A sleeping enemy in view wakes when you come within this many metres."))
                .AddItem(new XUIToggleButton("Skip Hidden Near Water", x.Levels_MirrorNearHidden)
                    .Describe("Water close by that is hidden behind floors or walls refreshes its reflection only twice a second."))
                .AddItem(new XUIFloatAdjuster("River Reflection Rate", x.Levels_FlowMirrorRateF, -5f, 5f, 0, 0f, 30f).Under(x.Levels_FlowRiverMirror, v => v, false)
                    .Describe("How often the river's reflection is redrawn while you move. Lower is faster. At 0 it holds still until you stop."));

            this.Menu.AddSection(new XUISection("Developer"))
                .AddItem(new XUIToggleButton("Wall Run on Any Tall Wall", x.Moveset_WallRunAnyWall).Title("Wall Run on Any Tall Wall (Experimental)")
                    .Describe("Lets the Wall Run hold on to any wall at least 2.5 m taller than Sonic, not only the walls a level marks. On walls no level was made for, he may stop oddly or end up behind a wall.")
                    .Under(x.Moveset_WallRunMode, v => v > 0))
                .AddItem(new XUIStringInput("Teleport location", x.TeleportLocation).Title("Teleport To").Describe("The name of a level section, for example wvo_a_sn. Press Enter, then Teleport."))
                .AddItem(new XUIFunctionButton("TELEPORT", () => x.TeleportToSection(x.TeleportLocation.Value)).Title("Teleport").Describe("Loads the section above."))
                .AddItem(new XUIFunctionButton("Edit drift pose", delegate
                {
                    XSonicPose.CreateFile();
                    x.Log("Edit Plugins\\P06X\\drift_pose.txt, changes show while drifting", 5f, 14f);
                }).Title("Edit Drift Pose").Describe("Creates drift_pose.txt in Plugins\\P06X. Changes in it show while you drift."))
                .AddItem(new XUIToggleButton("Position Trace Log", x.Debug_PosTrace)
                    .Describe("Writes pos_trace.log in Plugins\\P06X: where you are once a second of stage time, with the nearest way point in the Hidden Palace and your state. The run before is kept as pos_trace_prev.log. For bug reports."))
                .AddItem(new XUIToggleButton("Boost and Drift Stay Down Over Bumps", x.Moveset_StayDownOverBumps)
                    .Title("Stay Down Over Bumps").Describe("At boost speed a seam, slab step or gentle crest in the floor no longer shoots Sonic off for a few frames or ends the drift. Ramps, real crests and edges still launch him."))
                .AddItem(new XUIToggleButton("Light Dash Exit at Running Speed", x.Moveset_LightDashExit)
                    .Describe("A light dash row is left at running speed (at most 1.3 times top speed), along the row, not upwards. Off: the game's 43 to 50 m/s exit."))
                .AddItem(new XUIToggleButton("Rail Jump Fix", x.Other_RailJumpFix)
                    .Describe("A jump off a rail is not caught by the same rail again while rising, and an {A} press in the rail's first moment is kept. Off: the game's rail jump."))
                .AddItem(new XUIToggleButton("After Homing Unstick", x.Moveset_AfterHomingUnstick)
                    .Describe("If a character hangs in the air after a homing attack for over 1.5 s without moving, they drop into the normal fall. Off: no safety."))
                .AddItem(new XUIToggleButton("Double Jump Again After Homing", x.Moveset_DoubleJumpAfterHoming)
                    .Describe("Sonic's double jump comes back after each homing hit, and once per air stretch after a jump dash. Off: one double jump until you land."))
                .AddItem(new XUIToggleButton("Unstick from Stone", x.Levels_Unstick)
                    .Describe("If you end up inside something solid in the Hidden Palace for a quarter of a second, you are put back where you were free. Off: you can get stuck."))
                .AddItem(new XUIToggleButton("Safe Stone Blocks", x.Levels_SafeBlocks)
                    .Describe("Boosting head-on into solid stone in the Hidden Palace stops you dead with a burst of sparks; no hurt, no rings lost. Off: it hurts and scatters your rings."))
                .AddItem(new XUIToggleButton("Start Grace", x.Levels_StartGrace)
                    .Describe("For the first seconds after a level start or respawn, and while you stand at the start, the shadow enemies near the start hold their fire. Off: they can shoot the moment you appear."))
                .AddItem(new XUIToggleButton("Consistent Crystals", x.Levels_ConsistentCrystals)
                    .Describe("Teal and blue crystal never hurts (it breaks or only stops you); only the corrupted violet-black crystal with a magenta glow hurts. Off: the hurting pools look like the breakable crystal."))
                .AddItem(new XUIToggleButton("Waterfall Splash", x.Levels_WaterfallSplash)
                    .Describe("Running or jumping through a waterfall in the Hidden Palace throws a burst of spray and mist with a splash sound, and drips trail you for a moment; waterfalls also get a soft roar. Off: you pass through silently."))
                .AddItem(new XUIToggleButton("Water Tint (raised pools)", x.Levels_WaterTint)
                    .Title("Water Tint").Describe("Raised pools and basins in Hidden Palace show a calm teal water surface instead of a broken mirror that slides around as the camera turns. Off: the game's own reflection on every pool."))
                .AddItem(new XUIToggleButton("Book Piles", x.Levels_BookPiles)
                    .Describe("Stacks of books in the library burst apart when you run through them, with a puff of golden dust and a thump, and never slow you down. Off: the piles are not placed."))
                .AddItem(new XUIToggleButton("Falling Books", x.Levels_FallingBooks)
                    .Describe("Books fall out of the shelves while you run along a wall of books."))
                .AddItem(new XUIToggleButton("Compressed Pictures in Bonus Levels", x.Levels_CompressTextures)
                    .Title("Compressed Pictures").Describe("The Hidden Palace's pictures are kept compressed on the graphics card, as the base game's are, which saves about 400 MB. Off: kept uncompressed, plus a second copy in memory. Changes when the level loads again."))
                .AddItem(new XUIToggleButton("Smooth Loading in Bonus Levels", x.Levels_SmoothLoading)
                    .Title("Smooth Loading").Describe("The Hidden Palace's meshes, pictures and collision are made while the loading screen plays, so it keeps moving, and the screen shows a tip. Off: the level is made in one frozen frame when the stage starts."))
                .AddItem(new XUIToggleButton("Finish Loading Before Play", x.Levels_SettleHold)
                    .Describe("In the Hidden Palace, play starts only when the level has finished setting up (boss, partner, water, sound), so the first seconds have no freezes. The loading screen stays up a few seconds longer, and after a death the picture stays black for those seconds. Changes when the level loads again. Off: play starts as before."))
                .AddItem(new XUIChoice("Far Lamps Simplified", x.Levels_LampVertexChoice, "Off", "2", "4", "8")
                    .Describe("In the Hidden Palace, only the 2, 4 or 8 lamps nearest to you light the room at full quality, the far ones use a cheaper light. Some walls can look different. Off: every lamp at full quality. Changes when the level loads again."))
                .AddItem(new XUIToggleButton("Sleep Far Enemies", x.Levels_ZoneGateActors)
                    .Describe("In the Hidden Palace, enemies far from you sleep until you come near. It can also remove level pieces, such as a fallen pillar. Off: every enemy is awake from the start. Changes when the level loads again."))
                .AddItem(new XUIToggleButton("Shadow Stuck Fix", x.Levels_ShadowStuckFix)
                    .Describe("Hidden Palace: a light's shadow that stops updating is set going again. Off: shadows are left as they are. Changes when the level loads again."))
                .AddItem(new XUIToggleButton("Dark Lamps Off", x.Levels_DarkLampsOff)
                    .Describe("In the Hidden Palace, lamps that add almost no light are switched off. Off: every lamp stays on. Changes when the level loads again."))
                .AddItem(new XUIToggleButton("Preload Boost Effect", x.Effects_PreloadBoost)
                    .Describe("The boost's speed streaks are made and drawn once, invisibly, when the stage starts, so the first boost stutters less. Off: they are made on the first boost."))
                .AddItem(new XUIToggleButton("Boost Trace Log", x.Debug_BoostTrace)
                    .Describe("For finding boost problems: while boosting, every change between running, air and drift, and every correction of the curve hold, goes to boost_trace.log in the mod's files folder."))
                .AddItem(new XUIToggleButton("Drift Shoes: Hide Behind Walls", x.Moveset_DriftShoesHideBehindWalls)
                    .Describe("The shoes' glow, gem and drift effects fade out while a wall hides Sonic's feet from the camera. Off: they never fade."))
                .AddItem(new XUIToggleButton("Reflection Lookups Cached", x.Perf_ReflectionCache)
                    .Describe("Field and method lookups by name are kept per type. Off: looked up every time (slower)."))
                .AddItem(new XUIToggleButton("State Names Kept", x.Perf_StateNameCache)
                    .Describe("Each character state name is made once. Off: made every time (more garbage)."))
                .AddItem(new XUIToggleButton("Quiet Debug Helper", x.Perf_QuietDebug)
                    .Describe("The debug helper makes less garbage each frame. Off: it makes more, which can cause small stutters."));
        }

        // Every row of the Advanced section, in load order: the global multiplier has to stay above the others, it sets all of them, also while the settings are loaded

        // "Hidden Palace Music" lists only the songs whose file ships in Mods/P06X-Levels/palace (the open package has none of the
        // three extra songs; the stage's own music is always there). No extra song: no row, and the palace plays music.ogg.
        static readonly string[] PalaceSongFiles = { null, "music_appears.ogg", "music_hisworld.ogg", "music_shadow.ogg" };
        static readonly string[] PalaceSongNames = { "hp12 (P-06X)", "Sonic Appears", "His World", "All Hail Shadow" };
        void AddPalaceMusicRow(XUISection section, XDebug x)
        {
            var ids = new System.Collections.Generic.List<int> { 0 };
            try
            {
                string dir = System.IO.Path.Combine(System.IO.Path.Combine(MelonLoader.MelonHandler.ModsDirectory, "P06X-Levels"), "palace");
                for (int i = 1; i < PalaceSongFiles.Length; i++) if (System.IO.File.Exists(System.IO.Path.Combine(dir, PalaceSongFiles[i]))) ids.Add(i);
            }
            catch (System.Exception) { }
            x.PalaceMusicIds = ids.ToArray();
            if (ids.Count < 2) return;
            section.AddItem(new XUIChoice("Hidden Palace Music", x.Levels_PalaceMusicChoice, System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(ids, i => PalaceSongNames[i])))
                .Describe("The song in the Hidden Palace. Click the arrows, or press left and right on the pad, to pick one."));
        }
        private static void AddAdvancedRows(XUISection s, XDebug x)
        {
            s
                .AddItem(new XUIFloatAdjuster("Base Speed", x.Boost_BaseSpeed, -2f, 2f, 0, 0f, NoLimit)
                    .Describe("The speed of the first boost, in metres per second.")
                    .Title("Boost Base Speed (m/s)")
                    .Under(x.Moveset_Boost, v => v, false))
                .AddItem(new XUIFloatAdjuster("Speed Limit", x.Boost_MaxSpeed, -2f, 2f, 0, 0f, NoLimit)
                    .Describe("Boosting again and again stops at this speed. 0 turns the limit off.")
                    .Title("Boost Speed Limit (m/s)")
                    .Under(x.Moveset_Boost, v => v, false))
                .AddItem(new XUIFloatAdjuster("Delta Speed", x.Boost_NextLevelDeltaSpeed, -1f, 1f, 0, 0f, NoLimit)
                    .Describe("How much faster each further boost is than the one before.")
                    .Title("Boost Speed per Level (m/s)")
                    .Under(x.Moveset_Boost, v => v, false))
                .AddItem(new XUIFloatAdjuster("Level Up Threshold", x.Boost_NextLevelThreshold, -1f, 1f, 1, 0f, NoLimit)
                    .Describe("How close to the current level's speed you must be for the next boost to be faster.")
                    .Title("Boost Level Up Threshold (m/s)")
                    .Under(x.Moveset_Boost, v => v, false))
                .AddItem(new XUIFloatAdjuster("Turn speed", x.Boost_RotSpeed, -0.5f, 0.5f, 1, 0f, NoLimit)
                    .Describe("How quickly you can steer while boosting.")
                    .Title("Boost Turn Speed")
                    .Under(x.Moveset_Boost, v => v, false))
                .AddItem(new XUIFloatAdjuster("Acceleration time", x.Boost_AccelTime, -0.05f, 0.05f, 2, 0.01f, NoLimit)
                    .Describe("Seconds until the boost reaches its full speed.")
                    .Title("Boost Acceleration Time (s)")
                    .Under(x.Moveset_Boost, v => v, false))
                .AddItem(new XUIFloatAdjuster("Drift turn speed", x.Drift_TurnSpeed, -10f, 10f, 0, 30f, NoLimit)
                    .Describe("The sharpest turn while drifting, in degrees per second.")
                    .Title("Drift Turn Speed (deg/s)")
                    .Under(x.Moveset_Drift, v => v, false))
                .AddItem(new XUIFloatAdjuster("Drift exit burst", x.Drift_BurstPower, -0.1f, 0.1f, 1, 0f, NoLimit)
                    .Describe("Extra speed when you let go of the drift. 0 keeps the speed you have.")
                    .Title("Drift Exit Burst (x)")
                    .Under(x.Moveset_Drift, v => v, false))
                .AddItem(Multiplier("Global Speed Multiplier", x.EverySpeedMultiplier).Title("All Speeds (x)")
                    .Describe("Sets all the speed multipliers below at once. 1 is the normal speed."))
                .AddItem(Multiplier("Ground", x.SM[SpeedType.Ground]).Title("Ground Speed (x)").Describe("Running speed."))
                .AddItem(Multiplier("Air", x.SM[SpeedType.Air]).Title("Air Speed (x)").Describe("Speed while jumping and falling."))
                .AddItem(Multiplier("Spindash", x.SM[SpeedType.Spindash]).Title("Spin Dash Speed (x)").Describe("Spin dash speed."))
                .AddItem(Multiplier("Flying", x.SM[SpeedType.Flying]).Title("Flying Speed (x)").Describe("Flying and gliding speed."))
                .AddItem(Multiplier("Climbing", x.SM[SpeedType.Climb]).Title("Climbing Speed (x)").Describe("Climbing speed."))
                .AddItem(Multiplier("Homing", x.SM[SpeedType.Homing]).Title("Jump Dash Speed (x)").Describe("Speed of the dash in the air."))
                .AddItem(Multiplier("After H. Rotation", x.SMAfterHomingRotation).Title("Turning After Homing (x)").Describe("How quickly you can turn after a homing attack."));
        }

        // Everything that the keyboard does directly, see XDebug.Hotkeys.cs
        private const string Hotkeys =
            "Keys for the options of this menu:\n\n" +
            "<b>F1</b>  Ultra Smooth FPS (Experimental: some moves behave a little differently)\n" +
            "<b>F2</b> / <b>F3</b>  all speeds down / up\n" +
            "<b>F10</b> / <b>F11</b>  custom / normal music\n" +
            "<b>Ctrl + F1</b>  50 rings, hold for more\n" +
            "<b>Ctrl + F2</b>  100 lives\n" +
            "<b>Ctrl + F3</b>  invincible\n" +
            "<b>Ctrl + F4</b>  infinite gauge\n" +
            "<b>Ctrl + F5</b>  teleport to the stage in next_area.txt\n" +
            "<b>Ctrl + F6</b>  next gem level\n" +
            "<b>Ctrl + F7</b> / <b>F8</b>  max gems / get all gems\n" +
            "<b>Ctrl + F9</b> / <b>F10</b>  load / save settings\n" +
            "<b>F6</b>  frame rate and physics step\n" +
            "<b>F7</b>  mod version\n" +
            "<b>F8</b>  check that messages show\n" +
            "<b>Right Ctrl</b>  slow motion while held\n" +
            "<b>Insert</b>, <b>Delete</b>, <b>Num 0</b>, right stick click  fast forward (8x) while held\n" +
            "<b>Num 1</b> to <b>9</b>  single speed multipliers";

        // The four move sections only. Off: every switch off, Wall Run off. On: back to the defaults of a fresh install.
        private void SwitchMoves(bool on)
        {
            XDebug x = XSingleton<XDebug>.Instance;
            foreach (XUISection section in this.moveSections)
            {
                foreach (XUIItem item in section.Items)
                {
                    if (on) { item.ResetToDefault(); continue; }
                    XUIToggleButton toggle = item as XUIToggleButton;
                    if (toggle != null && toggle.State) toggle.BindedXValue.Value = false;
                    XUIChoice choice = item as XUIChoice;
                    if (choice != null && choice.BindedXValue == x.Moveset_WallRunMode && choice.BindedXValue.Value != 0) choice.BindedXValue.Value = 0;
                }
            }
            x.Log("All moves " + (on ? "back to <color=#00ee00>default</color>" : "<color=#ee0000>disabled</color>"), 2f, 16f);
        }

        private System.Collections.Generic.List<XUISection> moveSections;

        private static XUIItem Multiplier(string name, XValue<float> value) => new XUIFloatAdjuster(name, value, -0.05f, 0.05f, 2, 0f, NoLimit);

        public Canvas Canvas;

        public XUIMenu Menu;
    }
}
