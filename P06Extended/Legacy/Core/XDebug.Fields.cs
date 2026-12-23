using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Xml.Serialization;
using UnityEngine;
using System.Linq;
using System.Globalization;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.Networking;
using System.Security.Cryptography;
using UnityEngine.SceneManagement;
using System.Reflection;
using P06X.Helpers;
using TMPro;
using System.Xml.Schema;
using Harmony;
using System.Linq.Expressions;

namespace P06X
{
    public partial class XDebug
    {
        private UI _HUD;

        private PlayerBase _player;

        private static XDebug _instance;

        private List<LineRenderer> LRs;

        public static bool DBG = false;

        public static bool EXP = true;

        private SonicNew _sonicNew;

        public static bool OFF = true;

        private GameObject Box_GameObject;

        private MessageBox Box_Script;

        private TextMeshProUGUI Box_Text;

        private GameObject Box_Container;

        private List<Renderer> SRs;

        private SonicFast _sonicFast;

        public static int SNF_DDG_MODE;

        public static bool COMMENT = false;

        private AudioClip _DodgeClip;

        private AudioClip _DodgeClipFull;

        private float Box_EndTime;

        private float LB_NextMoveTime;

        private bool ULTRA_FPS;

        public static bool SWITCH = true;

        public static bool FASTER_STOMPDASH = true;

        private float RealFixedDeltaTime;

        public static readonly string P06X_VERSION = XCommon.Version;

        private float SpeedMultiplier;

        private int _T2_;

        private GameObject[] _ae_;

        private int[] _ae_idxs_;

        private Vector3 _fx_offset_ = Vector3.zero;

        private Color _color_;

        private Tuple<string, int>[] Characters;

        public int CurrentCharIdx;

        private float PrevDPadY;

        public bool JustUsedLeftTrigger;

        public static bool IMMEDIATE_SPINDASH_CLAMP = true;

        public static bool USING_CUSTOM_SPEEDS = false;

        private float _ringsPrevClick;

        public XValue<bool> UltraSmoothFPS;

        public Canvas XCanvas;

        public XValue<bool> Invincible;

        public XValue<bool> InfiniteGauge;

        public XValue<bool> PlayCustomMusic;

        public XValue<float> EverySpeedMultiplier;

        public XValue<bool> MaxedOutGems;

        public XValue<bool> InfiniteRings;

        public XValue<bool> InfiniteLives;

        private int[] MaxedOutGems_Data;

        public XValue<string> TeleportLocation;

        public ArrayByEnum<CustomSpeedMultiplier.LUASpeedType, XValue<float>> SM = new ArrayByEnum<CustomSpeedMultiplier.LUASpeedType, XValue<float>>();
        public XValue<bool> ASCSpinClamp;

        public XValue<bool> ASCLuaRecalc;

        public XValue<bool> Saving_AutoLoad;

        private AudioClip backupClip;

        public XValue<float> tmp0;

        public XValue<float> tmp1;

        public XValue<float> tmp2;

        public XValue<bool>[] dbg_toggles = new XValue<bool>[5];

        public XValue<float>[] dbg_floats = new XValue<float>[5];

        public XValue<bool> Other_OgCameraControls;

        public XValue<bool> Cheat_IgnoreWaterDeath;

        public XValue<bool> Moveset_FreeWaterSliding;

        private GameObject Speedo_GameObject;

        private TextMeshProUGUI Speedo_Text;

        private RectTransform Speedo_Text_Rect;

        private RectTransform Speedo_Container_Rect;

        public XValue<bool> Extra_DisplaySpeedo;

        private RectTransform Speedo_GameObject_Rect;

        public XValue<bool> Saving_AutoSave;

        public XValue<float> SMHomingAttackFasterBy;

        public XValue<float> SMAfterHomingRotation;

        public XValue<bool> Moveset_WallJumping;

        /// <summary>0: Realistic (away from the wall, no climbing one wall). 1: Classic (as in 2.x).</summary>
        public XValue<int> Moveset_WallJumpStyle;
        /// <summary>Realistic style: only walls that go on at least 1.5 m above the grab, never a ledge or the floor just left.</summary>
        public XValue<bool> Moveset_WallJumpTallWalls;

        public XValue<bool> Moveset_Boost;

        public XValue<bool> Moveset_Drift;
        public XValue<bool> Moveset_HardDrift;
        public XValue<int> Moveset_DriftShoes; // 0 off, 1 Gold Runes, 2 Energy Sole
        public XValue<int> Moveset_DriftShoeEchoSpacing; // F12 "Sole Echo Spacing": 0 Tight (7 cm, default), 1 Medium (12 cm), 2 Wide (20 cm)
        public XValue<int> Moveset_DriftShoeEchoes; // F12 "Sole Echoes": 0 off (today's single outline), extra copies 1, 2, 4 (default), 6
        public XValue<bool> Moveset_DriftShoesHideBehindWalls; // code only: the shoes' glow, gem and drift effects fade out while a wall hides Sonic's feet from the camera (off: not proven in play, the look is final)
        public XValue<bool> Moveset_BoostCurveStick;
        public XValue<bool> Debug_BoostTrace;
        public XValue<bool> Debug_PosTrace; // code only, on for the playtests (off for the release): pos_trace.log, one line per second of stage time (XPosTrace)
        public XValue<bool> Moveset_DriftGripAtSpeed;
        public XValue<bool> Moveset_StayDownOverBumps;
        public XValue<bool> Moveset_WallRun; // experiment, code only (XPlayerBase.WallRun)
        public XValue<int> Moveset_WallRunMode; // F12 "Wall Run": 0 Off, 1 Marked Walls (a saved 2 = old "Any Tall Wall": becomes 1 + Moveset_WallRunAnyWall, now under Developer)
        public XValue<float> Moveset_WallRunMinSpeed; // F12 "Wall Run Min Speed": the speed a wall run starts at (default 28); it lets go at 0.65 of it, at most 18
        public XValue<bool> Moveset_WallRunAnyWall; // test: any tall wall, not only the walls a level marks
        public XValue<bool> Moveset_WallRunEasy; // F12 "Easy Wall Run" (default on): smooth, forgiving wall run, long runs on book walls (XPlayerBase.WallRun.Easy)
        public XValue<bool> Perf_ReflectionCache; // code only, on: field/method lookups by name are kept per type (ReflectionExtensions)
        public XValue<bool> Perf_StateNameCache; // code only, on: each character state name is made once (XStateNames)
        public XValue<bool> Moveset_LightDashExit; // code only, on: a light dash row is left at running speed (at most 1.3x top speed), along the row, not upwards (XPlayerBase.ObjectSpeed)
        public XValue<bool> Other_RailJumpFix; // code only, on: a jump off a rail is not caught by the same rail again while rising; an A press in the rail's first 0.05 s is kept (XPlayerBase.RailJump)
        public XValue<bool> Perf_QuietDebug; // code only, on: the debug helper makes no garbage each frame (speedometer text only when it changes, input player kept)

        public XValue<bool> Moveset_SpinDash;

        public XValue<bool> Moveset_DoubleJump;
        public XValue<int> Moveset_DoubleJumpStyle; // F12 "Double Jump Style": 0 Back Flip (default), 1 Twist, 2 Grind Trick (was Somersault: Sonic has no "Flip" state, it fell back to the back flip), 3 Rainbow Pose, 4 Spring Pose
        public XValue<bool> Camera_NormalSmooth; // F12 "Camera: Smooth Slope Changes", OFF (bot: more aim jolts, not fewer): the point the camera looks at no longer jumps when the ground normal changes (XCameraNormalSmooth)
        public XValue<bool> Camera_SoftHeight; // no longer read (merged into Camera_NormalSmooth 23 Dec; kept so saved settings load). Was: F12 "Camera: Soft Height Follow", off until proven: the camera height band follows a smoothed target height (XCameraSoftHeight)
        public XValue<bool> Camera_CollisionEase; // F12 "Camera: Ease Collision Zoom", on: after the camera is pulled in front of a wall it comes back out at 6 m/s, and a one-step pull-in is ignored (XCameraCollisionEase)
        public XValue<bool> Moveset_AfterHomingUnstick; // code only, on: a player held in After Homing for over 1.5 s without moving drops into the normal fall
        public XValue<bool> Moveset_DoubleJumpAfterHoming; // code only, on: the double jump comes back after each homing hit, and once per air stretch after a jump dash

        /// <summary>0: A with the stick let go. 1: RB (the air side dodge then is LB only).</summary>
        public XValue<int> Moveset_DoubleJumpButton;

        public XValue<bool> Moveset_AirDodgeHop;

        public XValue<bool> Moveset_EdgeTeeter;

        public XValue<bool> Moveset_SpeedPanels;

        public XValue<bool> Moveset_Dodge;

        public XValue<bool> Moveset_Stomp;

        public XValue<bool> Moveset_BoundKeepSpeed;

        public XValue<bool> Moveset_MachSecondJump;

        public XValue<bool> Moveset_SharedObjects;

        public XValue<bool> Extra_MoveEffects;

        public XValue<bool> Other_CharacterSwitch;

        public XValue<bool> Other_Hotkeys;

        public XValue<bool> Other_PadMenu;

        public XValue<bool> Other_FocusOnly;

        public XValue<float> Drift_TurnSpeed;

        public XValue<float> Drift_BurstPower;

        public XValue<bool> Cheat_ChainJumpZeroDelay;

        public XValue<bool> Other_UltraFPSFix;

        private float PrevDPadX;

        public XValue<float> Boost_BaseSpeed;

        public XValue<float> Boost_MaxSpeed;

        public XValue<float> Boost_NextLevelDeltaSpeed;

        public XValue<float> Boost_NextLevelThreshold;

        public XValue<float> Boost_RotSpeed;

        public XValue<float> Boost_AccelTime;

        public XValue<int> Boost_Style; // F12 "Boost Style": 0 Adventure (default), 1 Unleashed, 2 Turbo, 3 Custom (XBoostStyle.cs)

        public XValue<bool> Other_CheckP06Version;

        private XLogBox BoxExtra;

        public XValue<bool> Moveset_AHMovement;

        public XValue<bool> Moveset_KeepAirSpeed;

        public XValue<bool> Moveset_KeepObjectSpeed;

        public XValue<float> Moveset_AHMovementMaxSpeed;

        public XValue<bool> Moveset_ClimbAll;
        public XValue<bool> Moveset_SlipperyWalls;
        public XValue<bool> Levels_LightDashReach;
        public XValue<bool> Levels_FastRespawn;
        public XValue<bool> Levels_CompressTextures;
        public XValue<bool> Levels_SmoothLoading;
        public XValue<bool> Levels_SettleHold; // read by the levels DLL by field name (Switches.Get, once per level build): play starts only after the level has finished setting up (off; missing = off)
        // read by the levels DLL by field name (rc5+), Hidden Palace performance: plugin value first, the DLL's own default if missing
        public XValue<int> Levels_MephilesEnding;   // read by the levels DLL: 2 None (default: route ends at the goal ring), 1 Cliffhanger (reveal, then the TO BE CONTINUED card); never 0
        public XValue<int> Levels_MephilesEndingChoice; // the F12 row "Mephiles Ending" (0 None / 1 Cliffhanger; saved as "Mephiles Ending (None first)"); sets Levels_MephilesEnding
        public XValue<int> Levels_LampVertex;       // F12 "Far Lamps Simplified": 0 off, else lamps beyond the N nearest (2 / 4 / 8) use simple per-vertex light (0, Developer)
        public XValue<int> Levels_LampVertexChoice; // the menu row's index (Off / 2 / 4 / 8); sets Levels_LampVertex
        // Hidden Palace performance, read by the levels DLL by field name (rc9+); a missing field falls back to the same default.
        // An int shown as a number row is set from a float twin (…F), which is what the menu row edits and saves.
        public XValue<bool> Levels_MirrorMainOnly;    // "Draw Water Reflection Once" (on)
        public XValue<int> Levels_MirrorRange;        // "Water Reflection Only Near Water", metres 0-200 (40)
        public XValue<float> Levels_MirrorRangeF;
        public XValue<bool> Levels_MirrorThrottle;    // "Reflection Refresh Budget" (on)
        public XValue<int> Levels_OutlineFar;         // "Outline Distance", metres 0-1000, 0 = the game's own (120)
        public XValue<float> Levels_OutlineFarF;
        public XValue<bool> Levels_ShadowResleep;     // "Far Shadows Rest" (on)
        public XValue<int> Levels_LateShadows;        // "Late Halls: Shadows" 0 as set / 1 shorter / 2 off (1)
        public XValue<int> Levels_FarEnemyHide;       // "Hide Far Enemies", metres, 0 = draw them all (90)
        public XValue<float> Levels_FarEnemyHideF;
        public XValue<int> Levels_LateFoes;           // 0 every foe as placed / 1 fewer (0); read with Switches.Int
        public XValue<bool> Levels_LateFoesOn;        // "Fewer Late Enemies" toggle (off); sets Levels_LateFoes
        public XValue<int> Levels_ShadowWakeSeen;     // "Enemy Wake Distance", metres 16-50 (50)
        public XValue<float> Levels_ShadowWakeSeenF;
        public XValue<bool> Levels_MirrorNearHidden;  // "Skip Hidden Near Water" (on)
        public XValue<int> Levels_FlowMirrorRate;     // "River Reflection Rate", river reflection renders a second while moving, 0-30, 0 = holds still while moving (levels DLL rc9d+; its fallback 30)
        public XValue<float> Levels_FlowMirrorRateF;
        public XValue<bool> Camera_SkipMoveCinematic; // "Skip Special Move Camera" (off): XSkipMoveCinematic.cs drops those two camera pans
        public XValue<bool> Levels_StartRunIn;       // "Run In at the Start" (on); levels DLL rc9l+ reads it (Switches.Get, missing = on): Sonic runs in over the dash panel on a restart
        public XValue<bool> Levels_OpeningDialogue;   // "Opening Dialogue" (off = the short wordless opening); levels DLL rc9k+ reads it at level load
        public XValue<bool> Levels_FlowRiverMirror;   // "River Reflection" (on); levels DLL rc9f+ reads it at level load (Switches.Get, its fallback on)
        // advanced section, all off / 0
        public XValue<int> Levels_MirrorFarRate;      // "Far Water Refresh Rate", 2-30 a second (10)
        public XValue<float> Levels_MirrorFarRateF;
        public XValue<bool> Levels_MirrorLean;        // "Simple Reflection" (off)
        public XValue<int> Levels_MirrorFar;          // "Reflection Distance", metres, 0 = everything (0)
        public XValue<float> Levels_MirrorFarF;
        public XValue<int> Levels_MirrorSkip;         // "Reflection Every N Frames", 0-4 (0)
        public XValue<bool> Levels_OutlineOff;        // "Outlines Off" (off)
        public XValue<bool> Levels_LateLampShadows;   // "Late Halls: Lamp Shadows Off" (off)
        public XValue<bool> Levels_LateReflections;   // "Late Halls: Reflections Off" (off)
        public XValue<int> Levels_LateLampKeep;       // "Late Halls: Lamp Limit", 0 = no limit (0)
        public XValue<float> Levels_LateLampKeepF;
        public XValue<int> Levels_LatePixelLights;    // "Late Halls: Bright Lamp Limit", 0 = the game's setting (0)
        public XValue<float> Levels_LatePixelLightsF;
        public XValue<bool> Levels_OutlineLights;     // no row (measured, no gain); off
        public XValue<bool> Levels_ParticleBudget;  // F12 "Particle Budget" (on)
        public XValue<bool> Levels_ReflectionTrim;  // F12 "Far Water Reflection Trim" (on)
        public XValue<bool> Levels_ZoneGateActors;  // F12 Developer "Sleep Far Enemies" (off)
        public XValue<bool> Levels_ShadowStuckFix;  // F12 Developer "Shadow Stuck Fix" (on)
        public XValue<bool> Levels_FlowBuildAtLoad; // F12 "Build the River While Loading" (on; saved under that new name since 23 Dec)
        public XValue<bool> Levels_DarkLampsOff;    // F12 Developer (off)
        public XValue<bool> Effects_PreloadBoost;
        public XValue<bool> Levels_SafeBlocks;
        public XValue<bool> Levels_ConsistentCrystals;
        public XValue<bool> Levels_Unstick;
        public XValue<bool> Levels_FallSlabs;
        public XValue<bool> Levels_Unpin;           // read by the levels DLL (rc8+, Switches.Get, missing = on): F12 "Push Free When Stuck" (on if rc8's proof passes)
        public XValue<bool> Levels_VoidNet; // read by the levels DLL (by field name) when a level is built: on = the void net returns you from falls behind walls, off = it only logs (off)
        public XValue<bool> Levels_FloorGuard; // read by the levels DLL every physics step: off switches its whole floor guard off (rescue, wall rule, logs) (on)
        public XValue<bool> Levels_VoidNetCost; // read by the levels DLL (_k on): the void-net put-back has a 0.2 s dark fade and costs up to 10 rings; off = instant and free (on)
        public XValue<bool> Levels_FloorRescue; // read by the levels DLL (_j on): put back on top of the floor after slipping through it; off = only logs (on)
        public XValue<bool> Levels_WallRescue; // read by the levels DLL (_j on): put back after a step through a wall face with nothing under him; off = only logs (on)
        public XValue<bool> Levels_AggressiveShadows;
        public XValue<bool> Levels_CameraHints;
        public XValue<bool> Levels_GuidedCamera;
        public XValue<bool> Levels_GuidedCameraLock;
        public XValue<bool> Levels_WaterfallSplash;
        public XValue<bool> Levels_WaterTint;
        public XValue<bool> Levels_BookPiles;
        public XValue<bool> Levels_FallingBooks; // read by the levels DLL by field name: books fall out of the shelves during a wall run on a book wall (on; missing = on)
        public XValue<bool> Levels_StartGrace;

        // Read by the bonus-level DLL through reflection; keep the names
        public XValue<bool> Levels_ChaseCheckpoints;

        public XValue<bool> Levels_ChaseIntroSkip;

        public XValue<bool> Levels_ChaseQuickCamera;

        public XValue<bool> Levels_ChaseMoreAttacks;

        public XValue<bool> Levels_ChaseFallCostsRings;

        public XValue<bool> Levels_FastGates;

        public XValue<bool> Levels_PressShadows;

        public XValue<bool> Levels_RailHoming;

        public XValue<int> Levels_PalaceMusic;       // read by the levels DLL: 0 the stage's music, 1 Sonic Appears, 2 His World, 3 All Hail Shadow
        public XValue<int> Levels_PalaceMusicChoice; // the F12 row "Hidden Palace Music": index into PalaceMusicIds (only the songs whose file exists)
        public int[] PalaceMusicIds = { 0, 1, 2, 3 };
    }
}
