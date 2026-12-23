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
        private void InitializeXValues()
        {
            for (int i = 0; i < this.dbg_toggles.Length; i++)
            {
                this.dbg_toggles[i] = new XValue<bool>(delegate (bool on)
                {
                }, false);
            }
            for (int j = 0; j < this.dbg_floats.Length; j++)
            {
                this.dbg_floats[j] = new XValue<float>(delegate (float x)
                {
                }, 1f);
            }
            this.tmp0 = new XValue<float>(delegate (float x)
            {
            }, 0.6f);
            this.tmp1 = new XValue<float>(delegate (float x)
            {
            }, -0.25f);
            this.tmp2 = new XValue<float>(delegate (float x)
            {
            }, -0.1f);
            this.Saving_AutoLoad = new XValue<bool>(delegate (bool on)
            {
            }, true);
            this.Saving_AutoSave = new XValue<bool>(delegate (bool on)
            {
            }, true);
            this.UltraSmoothFPS = new XValue<bool>(delegate (bool on)
            {
                XSingleton<XDebug>.Instance.UltraFPS = on;
            }, false);
            this.Extra_DisplaySpeedo = new XValue<bool>(delegate (bool on)
            {
                if (on)
                {
                    this.Log("Speed is now <color=#00ee00>displayed</color>", 1.5f, 18f);
                    return;
                }
                this.Log("Speed is <color=#ee0000>not displayed</color>", 1.5f, 18f);
            }, true);
            this.Invincible = new XValue<bool>(delegate (bool on)
            {
                XDebug.Cfg.Cheats.Immune = on;
                if (XDebug.Cfg.Cheats.Immune)
                {
                    this.Log("Infinite immunity <color=#00ee00>enabled</color>", 1.5f, 18f);
                    return;
                }
                this.Log("Infinite immunity <color=#ee0000>disabled</color>", 1.5f, 18f);
                if (XDebug.Finder<PlayerBase>.Instance)
                {
                    // If there was a immune player then disable its immunity
                    XDebug.Finder<PlayerBase>.Instance.Set("ImmunityTime", Time.time);
                }
            }, false);
            this.InfiniteGauge = new XValue<bool>(delegate (bool on)
            {
                XDebug.Cfg.Cheats.InfiniteGauge = on;
                if (XDebug.Cfg.Cheats.InfiniteGauge)
                {
                    this.Log("Action gauge is now <color=#8f07f0>infinite</color>", 1.5f, 16f);
                    return;
                }
                this.Log("Action gauge is now normal", 1.5f, 16f);
            }, false);
            this.PlayCustomMusic = new XValue<bool>(delegate (bool playcustom)
            {
                if (playcustom)
                {
                    XSingleton<XDebug>.Instance.StartCustomMusic();
                    this.Log("Playing <color=#ffb536>custom</color> music...", 1.5f, 18f);
                    return;
                }
                XSingleton<XDebug>.Instance.StartNormalMusic();
                this.Log("Playing <color=#3dcfff>original</color> music...", 1.5f, 18f);
            }, false);
            this.MaxedOutGems = new XValue<bool>(delegate (bool on)
            {
                if (!on)
                {
                    if (XDebug.Finder<UI>.Instance && XDebug.Finder<UI>.Instance.Get<int[]>("ActiveGemLevel") != null)
                    {
                        if (this.MaxedOutGems_Data != null)
                        {
                            int[] agl = XDebug.Finder<UI>.Instance.Get<int[]>("ActiveGemLevel");
                            this.MaxedOutGems_Data.CopyTo(agl, 0);
                            // TODO: check whether the copy above is needed
                        }
                        else
                        {
                            var agl = XDebug.Finder<UI>.Instance.Get<int[]>("ActiveGemLevel");
                            for (int i = 0; i < agl.Length; i++)
                            {
                                agl[i] = 0;
                            }
                        }
                    }
                }
                else
                {
                    if (XDebug.Finder<UI>.Instance == null || XDebug.Finder<UI>.Instance.Get<int[]>("ActiveGemLevel") == null)
                    {
                        this.Log("Error: unable to set gem levels currently", 3f, 14f);
                        XSingleton<XDebug>.Instance.MaxedOutGems.Value = false;
                        return;
                    }
                    if (!XDebug.Cfg.Cheats.MaxedOutGems)
                    {
                        // make a copy
                        this.MaxedOutGems_Data = XDebug.Finder<UI>.Instance.Get<int[]>("ActiveGemLevel").Clone() as int[];
                    }
                    for (int k = 0; k < 9; k++)
                    {
                        XDebug.Finder<UI>.Instance.Get<int[]>("ActiveGemLevel")[k] = 2;
                    }
                    XSingleton<XDebug>.Instance.Log("All gems <color=#de921f>maxed out</color>", 1.5f, 18f);
                }
                XDebug.Cfg.Cheats.MaxedOutGems = on;
            }, false);
            this.InfiniteLives = new XValue<bool>(delegate (bool on)
            {
                int num = 9999999;
                if (on)
                {
                    XDebug.Cheats.Lives += num;
                    return;
                }
                XDebug.Cheats.Lives = Math.Max(XDebug.Cheats.Lives - num, 3);
            }, false);
            this.InfiniteRings = new XValue<bool>(delegate (bool on)
            {
                XDebug.Cfg.Cheats.InfiniteRings = on;
                if (!on)
                {
                    XDebug.Cheats.Rings = 50;
                }
            }, false);
            this.Cheat_ChainJumpZeroDelay = new XValue<bool>(delegate (bool on)
            {
                this.Log("Zero delay for chain jump " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, false);
            this.Cheat_IgnoreWaterDeath = new XValue<bool>(delegate (bool on)
            {
                this.Log("Water immunity " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, false);
            this.Moveset_FreeWaterSliding = new XValue<bool>(delegate (bool on)
            {
                this.Log("Free Water Sliding " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Moveset_WallJumping = new XValue<bool>(delegate (bool on)
            {
                this.Log("Wall Jump " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Moveset_WallJumpTallWalls = new XValue<bool>(delegate (bool on)
            {
                this.Log("Wall jump only on tall walls " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Moveset_DriftShoesHideBehindWalls = new XValue<bool>(delegate (bool on) { }, false);
            // Gold Runes by default (author 23 Dec 17:40: "make the gold sole the default"), with 2 Sole Echoes at Tight spacing (author 23 Dec,
            // after playing it: "2, tight can be the default sure"); both rows are saved under new keys ("Drift Shoes (Gold first)",
            // "Sole Echoes (2 first)"; author 23 Dec evening: "2"), so files that hold Off (menuRC3p) or other echo counts start from these defaults
            this.Moveset_DriftShoes = new XValue<int>(delegate (int style)
            {
            }, 1);
            this.Moveset_DriftShoeEchoes = new XValue<int>(delegate (int n) { }, 2); // index 2 of Off / 1 / 2 / 4 / 6: two copies
            this.Moveset_DriftShoeEchoSpacing = new XValue<int>(delegate (int n) { }, 0);
            this.Moveset_WallJumpStyle = new XValue<int>(delegate (int style)
            {
            }, 0);
            this.Moveset_ClimbAll = new XValue<bool>(delegate (bool on)
            {
                this.Log("Climb All (for K&R) " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Moveset_SlipperyWalls = new XValue<bool>(delegate (bool on)
            {
                this.Log("Slippery Walls " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Levels_LightDashReach = new XValue<bool>(delegate (bool on)
            {
                this.Log("Light Dash from farther " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Levels_FastRespawn = new XValue<bool>(delegate (bool on)
            {
                this.Log("Fast Respawn in the Hidden Palace " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Levels_CompressTextures = new XValue<bool>(delegate (bool on)
            {
                this.Log("Compressed pictures in the Hidden Palace " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>") + " (when the level loads again)", 1.5f, 16f);
            }, true);
            this.Levels_SmoothLoading = new XValue<bool>(delegate (bool on)
            {
                this.Log("Smooth Loading in the Hidden Palace " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Effects_PreloadBoost = new XValue<bool>(delegate (bool on)
            {
                this.Log("Preload Boost Effect " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Levels_SafeBlocks = new XValue<bool>(delegate (bool on)
            {
                this.Log("Safe stone blocks " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Levels_ConsistentCrystals = new XValue<bool>(delegate (bool on)
            {
                this.Log("Consistent crystals " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Levels_Unstick = new XValue<bool>(delegate (bool on)
            {
                this.Log("Unstick from stone " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Levels_Unpin = new XValue<bool>(delegate (bool on) { }, true);
            this.Levels_VoidNet = new XValue<bool>(delegate (bool on)
            {
                this.Log("Void Net " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>") + " (when the level loads again)", 1.5f, 16f);
            }, false);
            this.Levels_FloorGuard = new XValue<bool>(delegate (bool on)
            {
                this.Log("Floor guard " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Levels_VoidNetCost = new XValue<bool>(delegate (bool on)
            {
                this.Log("Void Net fade and ring cost " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Levels_FloorRescue = new XValue<bool>(delegate (bool on)
            {
                this.Log("Floor rescue " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Levels_WallRescue = new XValue<bool>(delegate (bool on)
            {
                this.Log("Wall rescue " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Levels_FallSlabs = new XValue<bool>(delegate (bool on)
            {
                this.Log("Falling floor slabs " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Levels_AggressiveShadows = new XValue<bool>(delegate (bool on)
            {
                this.Log("Aggressive shadows " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Levels_CameraHints = new XValue<bool>(delegate (bool on)
            {
                this.Log("Camera hints " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Levels_GuidedCamera = new XValue<bool>(delegate (bool on)
            {
                this.Log("Guided camera " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Levels_GuidedCameraLock = new XValue<bool>(delegate (bool on)
            {
                this.Log("Guided camera stick lock " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, false);
            this.Levels_WaterfallSplash = new XValue<bool>(delegate (bool on)
            {
                this.Log("Waterfall splash " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Levels_WaterTint = new XValue<bool>(delegate (bool on)
            {
                this.Log("Water tint " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Levels_BookPiles = new XValue<bool>(delegate (bool on)
            {
                this.Log("Book piles " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            // Mephiles Ending: 2 None (default, author 23 Dec ~03:58), 1 Cliffhanger; the tunnel fight (0) is not released.
            // The row stores 0 / 1 = None / Cliffhanger under a new saved name, so an older stored Cliffhanger is not loaded.
            this.Levels_MephilesEnding = new XValue<int>(delegate (int n) { }, 2);
            this.Levels_MephilesEndingChoice = new XValue<int>(delegate (int i) { this.Levels_MephilesEnding.Value = i == 1 ? 1 : 2; }, 0);
            // Far Lamps Simplified: default 4 nearest at full quality off: the look check failed (walls change at ways 100 and 293); 2 = four nearest at full quality
            int lampDefaultIndex = 0; this.Levels_LampVertex = new XValue<int>(delegate (int n) { }, LampVertexCounts[lampDefaultIndex]);
            this.Levels_LampVertexChoice = new XValue<int>(delegate (int i) { this.Levels_LampVertex.Value = LampVertexCounts[Mathf.Clamp(i, 0, LampVertexCounts.Length - 1)]; }, lampDefaultIndex);
            // Hidden Palace performance (rc9+). Outline Distance's default may become 0 (the game's own): change OutlineFarDefault.
            const int OutlineFarDefault = 120;
            this.Levels_MirrorMainOnly = new XValue<bool>(delegate (bool on) { }, true);
            this.Levels_MirrorRange = new XValue<int>(delegate (int n) { }, 40);
            this.Levels_MirrorRangeF = new XValue<float>(delegate (float f) { this.Levels_MirrorRange.Value = Mathf.Clamp(Mathf.RoundToInt(f), 0, 200); }, 40f);
            this.Levels_MirrorThrottle = new XValue<bool>(delegate (bool on) { }, true);
            this.Levels_OutlineFar = new XValue<int>(delegate (int n) { }, OutlineFarDefault);
            this.Levels_OutlineFarF = new XValue<float>(delegate (float f) { this.Levels_OutlineFar.Value = Mathf.Clamp(Mathf.RoundToInt(f), 0, 1000); }, OutlineFarDefault);
            this.Levels_ShadowResleep = new XValue<bool>(delegate (bool on) { }, true);
            this.Levels_LateShadows = new XValue<int>(delegate (int n) { }, 1);
            this.Levels_FarEnemyHide = new XValue<int>(delegate (int n) { }, 45); // "all together" defaults (pair B)
            // Hide Far Enemies: 0 or FarEnemyHideMin and up; nothing between (the levels DLL counts anything under wake distance + 10 as that).
            // A step into the gap goes to the other side: up from 0 lands on the minimum, down from the minimum lands on 0.
            const int FarEnemyHideMin = 40;
            this.Levels_FarEnemyHideF = new XValue<float>(delegate (float f)
            {
                int n = Mathf.Clamp(Mathf.RoundToInt(f), 0, 500), was = this.Levels_FarEnemyHide.Value;
                if (n > 0 && n < FarEnemyHideMin) { this.Levels_FarEnemyHideF.Value = was == 0 || was > FarEnemyHideMin ? FarEnemyHideMin : 0; return; }
                this.Levels_FarEnemyHide.Value = n;
            }, 45f);
            this.Levels_LateFoes = new XValue<int>(delegate (int n) { }, 0);
            this.Levels_LateFoesOn = new XValue<bool>(delegate (bool on) { this.Levels_LateFoes.Value = on ? 1 : 0; }, false);
            this.Levels_ShadowWakeSeen = new XValue<int>(delegate (int n) { }, 35);
            this.Levels_ShadowWakeSeenF = new XValue<float>(delegate (float f) { this.Levels_ShadowWakeSeen.Value = Mathf.Clamp(Mathf.RoundToInt(f), 16, 50); }, 35f);
            this.Levels_MirrorNearHidden = new XValue<bool>(delegate (bool on) { }, true);
            const int FlowMirrorRateDefault = 5; // River Reflection Rate (levels DLL rc9f; its own fallback is 30, today's behaviour)
            this.Levels_FlowRiverMirror = new XValue<bool>(delegate (bool on) { }, true);
            this.Levels_OpeningDialogue = new XValue<bool>(delegate (bool on) { }, false);
            this.Levels_StartRunIn = new XValue<bool>(delegate (bool on) { }, true);
            this.Camera_SkipMoveCinematic = new XValue<bool>(delegate (bool on) { }, false);
            this.Levels_FlowMirrorRate = new XValue<int>(delegate (int n) { }, FlowMirrorRateDefault);
            this.Levels_FlowMirrorRateF = new XValue<float>(delegate (float f) { this.Levels_FlowMirrorRate.Value = Mathf.Clamp(Mathf.RoundToInt(f), 0, 30); }, FlowMirrorRateDefault);
            this.Levels_MirrorFarRate = new XValue<int>(delegate (int n) { }, 10);
            this.Levels_MirrorFarRateF = new XValue<float>(delegate (float f) { this.Levels_MirrorFarRate.Value = Mathf.Clamp(Mathf.RoundToInt(f), 2, 30); }, 10f);
            this.Levels_MirrorLean = new XValue<bool>(delegate (bool on) { }, false);
            this.Levels_MirrorFar = new XValue<int>(delegate (int n) { }, 0);
            this.Levels_MirrorFarF = new XValue<float>(delegate (float f) { this.Levels_MirrorFar.Value = Mathf.Max(0, Mathf.RoundToInt(f)); }, 0f);
            this.Levels_MirrorSkip = new XValue<int>(delegate (int n) { }, 0);
            this.Levels_OutlineOff = new XValue<bool>(delegate (bool on) { }, false);
            this.Levels_LateLampShadows = new XValue<bool>(delegate (bool on) { }, false);
            this.Levels_LateReflections = new XValue<bool>(delegate (bool on) { }, false);
            this.Levels_LateLampKeep = new XValue<int>(delegate (int n) { }, 0);
            this.Levels_LateLampKeepF = new XValue<float>(delegate (float f) { this.Levels_LateLampKeep.Value = Mathf.Max(0, Mathf.RoundToInt(f)); }, 0f);
            this.Levels_LatePixelLights = new XValue<int>(delegate (int n) { }, 0);
            this.Levels_LatePixelLightsF = new XValue<float>(delegate (float f) { this.Levels_LatePixelLights.Value = Mathf.Max(0, Mathf.RoundToInt(f)); }, 0f);
            this.Levels_OutlineLights = new XValue<bool>(delegate (bool on) { }, false);
            this.Levels_ParticleBudget = new XValue<bool>(delegate (bool on) { }, true);
            this.Levels_ReflectionTrim = new XValue<bool>(delegate (bool on) { }, true);
            this.Levels_ZoneGateActors = new XValue<bool>(delegate (bool on) { }, false); // off: the look check failed (fallen pillar at way 268 removed)
            this.Levels_ShadowStuckFix = new XValue<bool>(delegate (bool on) { }, true);
            this.Levels_FlowBuildAtLoad = new XValue<bool>(delegate (bool on) { }, true);
            this.Levels_DarkLampsOff = new XValue<bool>(delegate (bool on) { }, false);
            this.Levels_SettleHold = new XValue<bool>(delegate (bool on)
            {
                this.Log("Finish loading before play " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>") + " (next load)", 1.5f, 16f);
            }, false);
            this.Levels_FallingBooks = new XValue<bool>(delegate (bool on)
            {
                this.Log("Falling books " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Levels_StartGrace = new XValue<bool>(delegate (bool on)
            {
                this.Log("Start grace " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Levels_ChaseCheckpoints = new XValue<bool>(delegate (bool on)
            {
                this.Log("Chase Checkpoints " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Levels_ChaseIntroSkip = new XValue<bool>(delegate (bool on)
            {
                this.Log("Skip Chase Cutscenes " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Levels_ChaseQuickCamera = new XValue<bool>(delegate (bool on)
            {
                this.Log("Quick Chase Camera " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Levels_ChaseMoreAttacks = new XValue<bool>(delegate (bool on)
            {
                this.Log("More Mephiles Attacks " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Levels_ChaseFallCostsRings = new XValue<bool>(delegate (bool on)
            {
                this.Log("Falls Cost Rings in the Chase " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Levels_FastGates = new XValue<bool>(delegate (bool on)
            {
                this.Log("Fast Closing Gates " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Levels_PressShadows = new XValue<bool>(delegate (bool on)
            {
                this.Log("Press Shadows " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Levels_RailHoming = new XValue<bool>(delegate (bool on)
            {
                this.Log("Homing onto Rails " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Levels_PalaceMusic = new XValue<int>(delegate (int song)
            {
            }, 0);
            // a saved choice past the songs that ship (or no row at all) falls back to the stage's own music
            this.Levels_PalaceMusicChoice = new XValue<int>(delegate (int i)
            {
                int[] ids = this.PalaceMusicIds;
                this.Levels_PalaceMusic.Value = ids != null && i >= 0 && i < ids.Length ? ids[i] : 0;
            }, 0);
            this.Moveset_Boost = new XValue<bool>(delegate (bool on)
            {
                this.Log("Boost " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Moveset_SpinDash = new XValue<bool>(delegate (bool on)
            {
                this.Log("Spin Dash for everyone " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Moveset_SpeedPanels = new XValue<bool>(delegate (bool on)
            {
                this.Log("Faster Speed Panels " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Moveset_Dodge = new XValue<bool>(delegate (bool on)
            {
                this.Log("Side Dodge " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Moveset_BoundKeepSpeed = new XValue<bool>(delegate (bool on)
            {
                this.Log("Bound Keeps Speed " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, false);
            this.Moveset_Stomp = new XValue<bool>(delegate (bool on)
            {
                this.Log("Stomp " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Moveset_MachSecondJump = new XValue<bool>(delegate (bool on)
            {
                this.Log("Mach Speed Second Jump " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Moveset_SharedObjects = new XValue<bool>(delegate (bool on)
            {
                this.Log("Vines and Ropes for Everyone " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Extra_MoveEffects = new XValue<bool>(delegate (bool on)
            {
                this.Log("Move Effects " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Other_CharacterSwitch = new XValue<bool>(delegate (bool on)
            {
                this.Log("Character Switch " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Other_Hotkeys = new XValue<bool>(delegate (bool on)
            {
                this.Log("Hotkeys " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Other_PadMenu = new XValue<bool>(delegate (bool on)
            {
                this.Log("Menu on Controller " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Other_FocusOnly = new XValue<bool>(delegate (bool on)
            {
                SetFocusOnly(on);
                this.Log("Input in the background " + (on ? "<color=#ee0000>disabled</color>" : "<color=#00ee00>enabled</color>"), 1.5f, 16f);
            }, true);
            this.Moveset_DoubleJumpStyle = new XValue<int>(delegate (int n) { }, 1);
            this.Moveset_DoubleJump = new XValue<bool>(delegate (bool on)
            {
                this.Log("Double Jump " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Camera_NormalSmooth = new XValue<bool>(delegate (bool on) { }, false);
            this.Camera_SoftHeight = new XValue<bool>(delegate (bool on) { }, false);
            this.Camera_CollisionEase = new XValue<bool>(delegate (bool on) { }, true);
            this.Moveset_AfterHomingUnstick = new XValue<bool>(delegate (bool on) { }, true);
            this.Moveset_DoubleJumpAfterHoming = new XValue<bool>(delegate (bool on)
            {
            }, true);
            this.Moveset_DoubleJumpButton = new XValue<int>(delegate (int button)
            {
            }, 0);
            this.Moveset_EdgeTeeter = new XValue<bool>(delegate (bool on)
            {
                this.Log("Edge Teeter " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Moveset_AirDodgeHop = new XValue<bool>(delegate (bool on)
            {
                this.Log("Air Dodge Hop " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Moveset_Drift = new XValue<bool>(delegate (bool on)
            {
                this.Log("Drift " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Moveset_DriftGripAtSpeed = new XValue<bool>(delegate (bool on)
            {
                this.Log("Drift Grip Holds at Speed " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Moveset_StayDownOverBumps = new XValue<bool>(delegate (bool on)
            {
                this.Log("Boost and Drift Stay Down Over Bumps " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Moveset_WallRun = new XValue<bool>(delegate (bool on)
            {
                this.Log("Wall Run " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, false);
            this.Moveset_WallRunAnyWall = new XValue<bool>(delegate (bool on)
            {
                this.Log("Wall Run on any tall wall " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, false);
            this.Moveset_WallRunMode = new XValue<int>(delegate (int mode)
            {
                // "Any Tall Wall" left the Wall Run row for Developer (23 Dec, untested): a saved 2 becomes Marked Walls + that switch
                if (mode > 1) { this.Moveset_WallRunAnyWall.Value = true; this.Moveset_WallRunMode.Value = 1; return; }
                this.Moveset_WallRun.Value = mode > 0;
            }, 1); // Marked Walls by default (author 23 Dec: "leave it switched on"), saved as "Wall Run (Marked first)"
            this.Moveset_WallRunMinSpeed = new XValue<float>(delegate (float value)
            {
                this.Log("Wall Run Min Speed: " + value.ToString("0"), 1.5f, 16f);
            }, 28f);
            this.Moveset_WallRunEasy = new XValue<bool>(delegate (bool on)
            {
                this.Log("Easy Wall Run " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Perf_ReflectionCache = new XValue<bool>(delegate (bool on)
            {
                P06X.Helpers.ReflectionExtensions.CacheLookups = on;
            }, true);
            this.Perf_StateNameCache = new XValue<bool>(delegate (bool on)
            {
                XStateNames.On = on;
            }, true);
            this.Moveset_LightDashExit = new XValue<bool>(delegate (bool on)
            {
            }, true);
            this.Other_RailJumpFix = new XValue<bool>(delegate (bool on)
            {
            }, true);
            this.Perf_QuietDebug = new XValue<bool>(delegate (bool on)
            {
                this._speedoShown = -1f;
            }, true);
            this.Debug_PosTrace = new XValue<bool>(delegate (bool on)
            {
            }, false);
            this.Debug_BoostTrace = new XValue<bool>(delegate (bool on)
            {
                this.Log("Boost Trace Log " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, false);
            this.Moveset_BoostCurveStick = new XValue<bool>(delegate (bool on)
            {
                this.Log("Boost Hugs Curved Ground " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Moveset_HardDrift = new XValue<bool>(delegate (bool on)
            {
                this.Log("Hard Drift " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Drift_TurnSpeed = new XValue<float>(delegate (float value)
            {
                this.Log("Drift turns up to " + value.ToString("0") + " degrees per second", 1.5f, 14f);
            }, 180f);
            this.Drift_BurstPower = new XValue<float>(delegate (float value)
            {
                this.Log("Drift exit burst: " + value.ToString("0.0"), 1.5f, 16f);
            }, 0f);
            this.Moveset_KeepAirSpeed = new XValue<bool>(delegate (bool on)
            {
                this.Log("Keep Speed in the Air " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Moveset_KeepObjectSpeed = new XValue<bool>(delegate (bool on)
            {
                this.Log("Keep Speed on Objects " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Moveset_AHMovement = new XValue<bool>(delegate (bool on)
            {
                this.Log("After Homing Movement " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Moveset_AHMovementMaxSpeed = new XValue<float>(delegate (float value)
            {
                this.Log("Max After Hom. Speed: " + value.ToString("0.00"), 1.5f, 16f);
            }, 10f);
            this.TeleportLocation = new XValue<string>(delegate (string s)
            {
            }, "test_b_sn");
            this.ASCSpinClamp = new XValue<bool>(delegate (bool on)
            {
                XDebug.IMMEDIATE_SPINDASH_CLAMP = on;
                this.Log(string.Format("<color=#fc9b14>Immediate_Spindash_Clamp</color> = {0} (default: true)", XDebug.IMMEDIATE_SPINDASH_CLAMP), 1.5f, 16f);
                this.LogExtra("It's useful if you wanna increase ground spd, but leave spindash on normal\ncause on deafult spindash spd is clamped to 2 * MaxSpeed...", 5f, 0f);
            }, true);
            this.ASCLuaRecalc = new XValue<bool>(delegate (bool on)
            {
                this.Log(string.Format("<color=#fc9b14>Lua_recalc</color> = {0} (default: true)", XDebug.IMMEDIATE_SPINDASH_CLAMP), 1.5f, 16f);
                this.LogExtra("If enabled, then other speed realated values will be updated (e.g. acceleration)", 3.14f, 0f);
            }, true);
            this.Other_OgCameraControls = new XValue<bool>(delegate (bool on)
            {
                if (on)
                {
                    this.Log("Using LB/RB as <color=#fc9b14>camera controls</color>.\nTo dodge, hold LT and press LB/RB.", 3f, 12.5f);
                    return;
                }
                this.Log("Using LB/RB as <color=#fc9b14>dodge controls</color> (default).", 2f, 12.5f);
            }, false);
            this.Other_UltraFPSFix = new XValue<bool>(delegate (bool on)
            {
                this.Log("Physics Rate Corrections " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);
            this.Other_CheckP06Version = new XValue<bool>(delegate (bool on)
            {
                this.Log("Check P-06 Version " + (on ? "<color=#00ee00>enabled</color>" : "<color=#ee0000>disabled</color>"), 1.5f, 16f);
            }, true);

            foreach (var speedType in EnumUtil.GetValues<CustomSpeedMultiplier.LUASpeedType>())
            {
                SM[speedType] = new XValue<float>(delegate (float x)
                {
                    CustomSpeedMultiplier.ByType[speedType] = x;
                    USING_CUSTOM_SPEEDS = true;
                    CustomSpeedMultiplier.UpdateLUA(ASCLuaRecalc.Value);
                    this.Log(string.Format("<color=#d214fc>cstm_spd_{0}</color> = {1}", speedType.ToString().ToLower(), x), 1.25f, 16f);
                }, 1f);
            }

            this.SMHomingAttackFasterBy = new XValue<float>(delegate (float x)
            {
                XDebug.CustomSpeedMultiplier.HomingAttackTimeShortener = 1f / x;
                XDebug.USING_CUSTOM_SPEEDS = true;
                this.Log(string.Format("<color=#d214fc>homing_attack_faster_by</color> = {0}", x), 1.25f, 16f);
            }, 1f);
            this.SMAfterHomingRotation = new XValue<float>(delegate (float x)
            {
                XDebug.CustomSpeedMultiplier.AfterHomingRotationSpeed = x * 0.75f * ReflectionExtensions.GetLuaStruct("Sonic_New_Lua").Get<float>("c_rotation_speed");
                XDebug.USING_CUSTOM_SPEEDS = true;
                this.Log(string.Format("<color=#d214fc>after_homing_rotation</color> = {0}", x), 1.25f, 16f);
            }, 1f);
            this.EverySpeedMultiplier = new XValue<float>(delegate (float mul)
            {
                this.SpeedMultiplier = mul;
                foreach (var speedType in EnumUtil.GetValues<CustomSpeedMultiplier.LUASpeedType>())
                {
                    SM[speedType].Value = mul;
                }
                this.SMHomingAttackFasterBy.Value = mul;
                this.SMAfterHomingRotation.Value = mul;
                this.Log(string.Format("<color=#ff9500>Speed Multiplier</color>: {0}", this.SpeedMultiplier.ToString("0.000")), 1.5f, 18f);
                CustomSpeedMultiplier.UpdateLUA(ASCLuaRecalc.Value);
                XDebug.USING_CUSTOM_SPEEDS = false;
            }, 1f);
            this.Boost_BaseSpeed = new XValue<float>(delegate (float spd)
            {
                this.Log(string.Format("<color=#ff9500>Base Boost Speed</color>: {0}", spd.ToString("0.00")), 1.5f, 16f);
            }, 38f);
            this.Boost_MaxSpeed = new XValue<float>(delegate (float spd)
            {
                this.Log(spd > 0f ? string.Format("<color=#ff9500>Boost speed limit</color>: {0}", spd.ToString("0")) : "Boost speed limit <color=#ee0000>off</color>", 1.5f, 16f);
            }, 54f);
            this.Boost_NextLevelDeltaSpeed = new XValue<float>(delegate (float spd)
            {
                this.Log(string.Format("Boost levels will increase speed by: {0}", spd.ToString("0.00")), 1.5f, 14f);
            }, 8f);
            this.Boost_RotSpeed = new XValue<float>(delegate (float spd)
            {
                this.Log(string.Format("Rotation speed when boosting: {0}", spd.ToString("0.00")), 1.5f, 14f);
            }, 3f);
            this.Boost_AccelTime = new XValue<float>(delegate (float spd)
            {
                this.Log(string.Format("Boost will accelerate to target speed in {0}s", spd.ToString("0.00")), 1.5f, 14f);
            }, 0.5f);
            this.Boost_NextLevelThreshold = new XValue<float>(delegate (float spd)
            {
                this.Log(string.Format("Faster boost when speed it at most {0} less than current level target", spd.ToString("0.00")), 1.5f, 14f);
            }, 5f);
            // presets for the five numbers above; after them, since picking one writes them
            this.Boost_Style = new XValue<int>(delegate (int style) { BoostStyle.Picked(this, style); }, 0);
            BoostStyle.Wire(this);
            this.BoxExtra.GameObject.SetActive(false);
        }

        public void TeleportToSection(string section)
        {
            if (section == null || section.Length <= 0)
            {
                this.Log("Couldn't teleport to: <color=#8f0000>" + section + "</color>", 5f, 18f);
                return;
            }
            section = section.Trim();
            if (SceneUtility.GetBuildIndexByScenePath(section) != -1)
            {
                this.Log("Switching to: <color=#8f07f0>" + section + "</color>", 3.5f, 18f);
                Game.ChangeArea(section, "");
                return;
            }
            this.Log("<color=#ee0000>Section</color> \"" + section + "\" <color=#ee0000>doesn't exist</color>!", 3f, 16f);
        }



        // The input system starts after the mod, so this is set again with every scene
        private static void SetFocusOnly(bool on)
        {
            if (Rewired.ReInput.isReady) Rewired.ReInput.configuration.ignoreInputWhenAppNotInFocus = on;
        }

        private static readonly int[] LampVertexCounts = { 0, 2, 4, 8 };

        public void LoadSettings()
        {
            Dictionary<string, object> settingsDict = this.GetSettingsDict();
            if (settingsDict == null)
            {
                this.Log("user_settings.xml file <color=#ee0000>not found</color>!", 1.5f, 18f);
                return;
            }
            this.Dump(settingsDict);
            // 2.x called "LB/RB Camera" "Old Camera Controls"
            if (!settingsDict.ContainsKey("LB/RB Camera") && settingsDict.ContainsKey("Old Camera Controls")) settingsDict["LB/RB Camera"] = settingsDict["Old Camera Controls"];
            // 23 Dec: "Any Tall Wall" (Wall Run = 2) moved to the Developer switch "Wall Run on Any Tall Wall"; the row would read 2 as Off
            if (settingsDict.ContainsKey("Wall Run") && settingsDict["Wall Run"] is int wr && wr > 1)
            {
                settingsDict["Wall Run"] = 1;
                if (!settingsDict.ContainsKey("Wall Run on Any Tall Wall")) settingsDict["Wall Run on Any Tall Wall"] = true;
            }
            foreach (XUISection xuisection in Singleton<XModMenu>.Instance.Menu.Sections)
            {
                if (settingsDict.ContainsKey("[is_collapsed]" + xuisection.gameObject.name))
                {
                    xuisection.Toggle(!(bool)settingsDict["[is_collapsed]" + xuisection.gameObject.name]);
                }
                foreach (XUIItem xuiitem in xuisection.Items)
                {
                    if (settingsDict.ContainsKey(xuiitem.Name))
                    {
                        XUIToggleButton xuitoggleButton;
                        XUIFloatAdjuster xuifloatAdjuster;
                        XUIStringInput xuistringInput;
                        if ((xuitoggleButton = xuiitem as XUIToggleButton) != null)
                        {
                            // Switching a cheat off undoes it, so only touch what is different
                            bool on = (bool)settingsDict[xuiitem.Name];
                            if (xuitoggleButton.BindedXValue.Value != on) xuitoggleButton.BindedXValue.Value = on;
                        }
                        else if ((xuifloatAdjuster = xuiitem as XUIFloatAdjuster) != null)
                        {
                            xuifloatAdjuster.BindedXValue.Value = (float)settingsDict[xuiitem.Name];
                        }
                        else if ((xuistringInput = xuiitem as XUIStringInput) != null)
                        {
                            xuistringInput.BindedXValue.Value = (string)settingsDict[xuiitem.Name];
                        }
                        else if (xuiitem is XUIChoice choice && settingsDict[xuiitem.Name] is int picked)
                        {
                            choice.Set(picked);
                        }
                    }
                }
            }
            this.Log("Settings <color=#00ee00>loaded</color>", 1.5f, 18f);
        }

        public void SaveSettings()
        {
            XUIMenu menu = Singleton<XModMenu>.Instance.Menu;
            List<ValueTuple<string, object>> list = new List<ValueTuple<string, object>>();
            foreach (XUISection xuisection in menu.Sections)
            {
                list.Add(new ValueTuple<string, object>("[is_collapsed]" + xuisection.gameObject.name, xuisection.IsCollapsed));
                foreach (XUIItem xuiitem in xuisection.Items)
                {
                    // Menu items are told apart by type here; the XUI classes were left as they were
                    XUIToggleButton xuitoggleButton;
                    XUIFloatAdjuster xuifloatAdjuster;
                    XUIStringInput xuistringInput;
                    if ((xuitoggleButton = xuiitem as XUIToggleButton) != null)
                    {
                        list.Add(new ValueTuple<string, object>(xuiitem.Name, xuitoggleButton.State));
                    }
                    else if ((xuifloatAdjuster = xuiitem as XUIFloatAdjuster) != null)
                    {
                        list.Add(new ValueTuple<string, object>(xuiitem.Name, xuifloatAdjuster.Value));
                    }
                    else if ((xuistringInput = xuiitem as XUIStringInput) != null)
                    {
                        list.Add(new ValueTuple<string, object>(xuiitem.Name, xuistringInput.Value));
                    }
                    else if (xuiitem is XUIChoice choice)
                    {
                        list.Add(new ValueTuple<string, object>(xuiitem.Name, choice.Value));
                    }
                }
            }
            XUtility.SerializeObjectToXml<List<ValueTuple<string, object>>>(list, XCommon.ModFilesPath + "user_settings.xml");
            this.Dump(list);
            this.Log("Settings <color=#00ee00>saved</color>", 1.5f, 18f);
        }
    }
}
