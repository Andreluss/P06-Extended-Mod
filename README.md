# P-06 Extended Mod (plugin version)

A gameplay mod for Sonic P-06, the Unity fan remake of Sonic the Hedgehog (2006). It adds new moves for Sonic, Shadow and Knuckles, moves that work for every character, and an in-game mod menu with cheats, speed tuning and saved settings.

This is the plugin version. It loads through MelonLoader and changes the game only at runtime with Harmony patches, so the game's files stay untouched and the mod can run alongside other mods. The first version of the mod was made by editing the game's decompiled assembly directly; this repo ports it to a plugin.

## Demo

**[Watch the demo video on YouTube](https://www.youtube.com/watch?v=bUYLfmtYh9E)**

<a href="https://www.youtube.com/watch?v=bUYLfmtYh9E">
  <img src="https://img.youtube.com/vi/bUYLfmtYh9E/maxresdefault.jpg" alt="Watch the demo on YouTube" width="480">
</a>

## Features

### All characters

- Wall jump. Falling against a steep wall makes the character cling to it, and A jumps off away from the wall. Knuckles and Rouge keep their own climbing, and Mach Speed Sonic and the snowboard are excluded. Omega gets a longer wall check because of his size.
- Side dodge. LB and RB do a quick sidestep, with the direction worked out from the camera.
- Water running. Coming down onto water fast enough keeps the character running across it instead of sinking.
- Waterslides and waterslide boosters work for every character, not only Sonic.
- Chain jumps, ropes, vines and orcas work for every character except the snowboard. Characters without an animation for them use the closest one they have.
- Spin dash for Tails, Knuckles, Rouge, Silver, Amy, Blaze, Omega and Elise. Hold the button to charge and let go to roll, like Sonic. Everyone rolls at 1.8 times their own running speed, so the differences between the characters stay. Mach Speed Sonic and the snowboard are always moving and don't have it.

### Sonic, Shadow and the snowboard

- Boost. Hold LT to accelerate to the boost speed, breaking objects and hitting enemies on the way. Boosting again goes up a speed level if you are still fast enough. Pressing LT and RT together resets the camera, which LT alone does in the original game. Sonic sweeps his arms back, banks into turns and dives forward in the air. Sonic can boost only with no gem selected; with a gem, LT resets the camera as usual.
- The boost has three speeds, 38, 46 and 54 m/s (Sonic runs at 25), and pressing again and again stops at the last one. The speeds and the limit can be changed in the menu.

### Sonic

- Drift. Hold B while steering at speed to slide around the corner without losing speed, and let go to run on at the speed you had. The sparks turn from blue to orange to pink the longer and tighter the drift is. Steering hard the other way swings the drift over. "Drift exit burst" in the menu adds a burst of speed on letting go, which grows with the sparks' colour; it is off by default. Tapping B still kicks, and holding it while running straight still slides. The pose can be changed by hand while the game runs: "Edit drift pose" in the menu creates `Plugins\P06X\drift_pose.txt`.
- Stomp. Press B in the air, or after a spring, jump panel, rainbow ring, pole or rope, to slam down. If you hold the stick when you land, the impact turns into a spin dash. Landing on an enemy bounces you back up, and otherwise Sonic does a short get-up.
- After-homing movement. The game normally stops Sonic in mid-air after a homing attack; with this on he can move during the short hop, up to a configurable cap.
- Keep speed in the air. A jump dash no longer slows you down when you are already faster than it, and speed above the normal maximum fades slowly instead of at once. After a homing attack Sonic gets back the speed he had when he pressed the button: walking stays walking, running stays running. Shadow has it too. It can be turned off in the menu.
- A new effect for the side dodge.

### Mach Speed Sonic

- Stomp on B, which lands back into normal running.
- A second jump: press A again in the air, once per jump.

### Shadow

- Stomp, with the same landing rules as Sonic's.
- After-homing movement.

### Knuckles

- Climb All Walls lets him climb any wall, not only the ones the level marks as climbable.

### Mod menu

Press F12 in game to open the menu. Click a heading to open or close its section, and point at an option to see what it does:

- Moves: a switch for each move.
- Boost and Drift: speeds, levels, the speed limit and steering.
- Speed: separate multipliers for ground, air, spin dash, flying, climbing, jump dash and homing attack, or one for all of them.
- Cheats: invincibility, infinite gauge, rings and lives, maxed-out gems, buttons that give each gem and story item, water immunity, faster chain jumps, and teleporting to a level section by name.
- Display and Controls: a speedometer, ultra smooth FPS, custom music, a switch that leaves LB and RB to the camera and moves the side dodge to LT + LB/RB, an experimental fixed-timestep fix for Mach Speed Sonic's steering, and a warning if your P-06 version doesn't match the one the mod was built for.
- Settings: save and load every setting above, by hand or automatically, or reset them all to their defaults.

## How it works

MelonLoader loads `P06Extended.dll` from the game's `Plugins` folder and applies every `[HarmonyPatch]` class in it. The patches are prefixes and postfixes on the game's own methods, so the game's code is never rewritten, on disk or in memory. A few prefixes return `false` to skip the original method for that call (the waterslide triggers and Knuckles' `CanClimb`); that is how the mod replaces a behaviour without copying the whole method.

Each character gets a companion component. A postfix on the character's `Awake` or `Start` adds it to the player's GameObject:

| Game class   | Mod component | Adds |
|--------------|---------------|------|
| `PlayerBase` | `XPlayerBase` | Moves shared by every character |
| `SonicNew`   | `XSonicNew`   | Stomp, after-homing movement |
| `SonicFast`  | `XSonicFast`  | Stomp, second jump |
| `Shadow`     | `XShadow`     | Stomp, after-homing movement |
| `Knuckles`   | `XKnuckles`   | Climb all walls |

The new moves run inside the game's own state machine. `StateMachine.ChangeState` takes a method delegate and calls `<StateName>Start` and `<StateName>End` on the GameObject through `SendMessage`. The companion component sits on the same GameObject, so `XSonicNew.StateStomp` with its `StateStompStart` and `StateStompEnd` behaves like a built-in state, even though the game's `State` enum can't be extended. A postfix on each character's `Update` checks the input and conditions and switches into the new state.

Most of the fields the mod needs, such as the current speed, the ground raycast and the player state, are private. `Helpers.cs` wraps reflection so the code can read and write them by name, for example `I.Flt["CurSpeed"]` or `I.Boo["LockControls"]`. Because patches and reflection only add code around the game's, the mod can share a class with other mods that patch it. Two mods that both skip the same method would still conflict.

## Project layout

```
P06Extended/
  Main.cs                     MelonLoader entry point
  Properties/AssemblyInfo.cs  MelonInfo and MelonGame attributes
  XCommon.cs                  Version, data folder path, section teleport
  Helpers.cs                  Typed reflection wrappers, XInput (Rewired) button names
  Extensions.cs               Reflection extension methods (Get, Set, InvokeFunc...)
  PlayerBase/                 XPlayerBase and its patches
    States/                   WallJump, VDodge (side dodge), WaterRun, WaterSlide, Boost, SpinDash, AirSpeed
  SonicNew/                   XSonicNew, patches, Drift, Stomp and GetUpX states
  SonicFast/                  XSonicFast, patches, Stomp and SecondJump states
  Shadow/                     XShadow, patches, Stomp and GetUpX states
  XKnuckles.cs                Knuckles patches
  XSplashScreens.cs           Debug only: skips the splash screens to a set area
  Legacy/                     Carried over from the assembly version (see below)
    Core/XDebug*.cs           The main manager, one partial class split by topic:
                              Settings, Hotkeys, Cheats, SpeedMultiplier, DebugTools...
    Core/XFiles.cs            Loads the data files in Plugins\P06X, checks the game version
    Core/XSingleton.cs        Lazy singleton base: finds or creates the manager object
    Core/XValue.cs            A setting value that runs a callback when it changes
    Core/XUtility.cs          XML save/load and small extension helpers
    Effects/XEffects.cs       Particle and sound effects for the new moves
    UI/                       The F12 mod menu: XModMenu, XUIMenu, XUISection, XUI* controls
```

### The Legacy folder

Before it became a plugin, P-06X was made by editing the game's decompiled assembly in dnSpy. The menu, settings, cheats and effects in `Legacy/` come from that version and were ported almost unchanged, so they still read like decompiler output, with `this.` on every member and very long methods. They are kept because they work; they don't reflect how the rest of the project is written.

The code written for the plugin is in `PlayerBase/`, the character folders and `Helpers.cs`: one small partial class per character and per move, the Harmony patches next to the state they drive, and typed wrappers around reflection.

## Building

You need Visual Studio 2022 or the Build Tools with the .NET Framework 4.7.2 targeting pack, and a copy of Sonic P-06 with the mod loader installed. The project compiles against the game's own DLLs, which are not in this repo.

1. Copy `Directory.Build.props.user.example` to `Directory.Build.props.user` and set `P06GameDir` to your game folder. A `P06GameDir` environment variable or `-p:P06GameDir=...` on the msbuild command line also works.
2. Open `P06X.sln` and build, or run:

   ```
   msbuild P06X.sln -p:Configuration=Release
   ```

The build closes the game if it is running, copies `P06Extended.dll` into the game's `Plugins` folder and starts the game again. To build without touching the game, add `-p:PreBuildEvent= -p:PostBuildEvent=`.

### Making a release

`tools/release.ps1` builds Release and prepares everything for publishing:

```
powershell -ExecutionPolicy Bypass -File tools\release.ps1 2.1
```

Set `P06LastPackage` in `Directory.Build.props.user` to the previous release (folder or zip) first, or pass `-LastPackage`. The install PDF and the data files are copied from it. The results go to `release\<version>\`, which git ignores:

- `P-06X Plugin <version>.zip`, checked to contain every file the previous package had. Only the files listed in the script are packaged, so `user_settings.xml` never is. If the mod needs a new data file, add it to `$dataFiles` in the script.
- `CHANGELOG-draft.md`, the commits since the last `v*` tag (or since `-Since <ref>`), sorted into groups.
- `youtube-draft.txt`, the plugin download section for the video description, with a placeholder for the link.

If the version differs from the one in the source, the script updates `XCommon.cs` and `AssemblyInfo.cs`; commit that change. Running it again rebuilds the zip but keeps your edited drafts unless you add `-Force`.

The script doesn't upload, tag or push anything. After publishing, tag the released commit (`git tag v2.1`) so the next changelog starts there.

Don't upload a package if the script warns about soundtrack music: Mediafire blocked the first 2.0beta link because of it.

Publishing is described step by step in `.claude/skills/release-p06x/SKILL.md`. Claude Code follows it when you ask it to release a version, and asks you before it uploads or saves anything. It uses two more scripts, which only read from the web:

- `tools/youtube-description.ps1 <version>` shows the new video description as a diff against the live one.
- `tools/check-links.ps1` checks, signed out, that Mediafire links open and serve the right file.

### Development notes

- To read the game methods the mod patches, decompile `Sonic the Hedgehog_Data\Managed\Assembly-CSharp.dll` with ILSpy, for example `ilspycmd -p -o <output folder> Assembly-CSharp.dll`. Keep the output out of this repo.
- Features that haven't been ported yet still exist in the last assembly-edit release, P-06X 1.8.0d for P-06 5.0, linked in the demo video's description. Its decompiled `Assembly-CSharp.dll` is the reference for porting them.
- Some names are looked up at runtime, so renaming them changes behaviour: the game's state machine finds `State*Start` and `State*End` methods by name, Harmony matches patch parameters by name (`__instance` and the original method's parameter names), and saved settings are keyed by menu item names.

## Installing

The mod targets P-06 version 1.45 and runs on MelonLoader v0.5.5, which comes with the Project '06 Mod Loader.

1. Install the Project '06 Mod Loader by extracting it into the game folder.
2. Download the P-06X Plugin zip linked in the demo video's description and copy everything inside its `copy my contents into the game folder` folder into the game folder. That puts:
   - `P06Extended.dll` in `Plugins\` and the mod's data files (`Particle.png`, `custom_music.ogg`, `stomp_land.ogg`, `ring.ogg` and a few others) in `Plugins\P06X\`. The mod shows an error on start if one of them is missing.
   - the bonus levels in `Mods\`: `P06XLevels.dll` and the `P06X-Levels` folder (Hidden Palace and Emerald Isles, about 500 MB unpacked).
3. To run a build from this repo, replace `Plugins\P06Extended.dll` with your own. A normal build does this for you.
4. Start the game. A message confirms the install, and F12 opens the menu. Your settings are saved when you close the menu.
5. Hidden Palace is the last entry in Sonic's ACT Trial list on the start menu.

## Controls

Press F12 in the game. The mod menu lists every move with who can do it and which buttons it uses, including your own keyboard keys, and explains each option while the mouse is on it. Every move can be switched off there, one by one or all at once with "All Moves Off".

The texts are in `Legacy/UI/XModMenu.cs`, next to the options they belong to. That is the only place where the controls are written down, so a new move needs its `HowTo` there and nothing here.

## Status

The mod works, and the port from the assembly version is still going. Next on the list are bug fixes and porting the remaining features.

## License

This project is licensed under GPL-3.0-with-Autoconf-exception. See LICENSE for details.
