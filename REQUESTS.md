# Bug reports and feature requests

One list, collected from the [bug and feature doc](https://docs.google.com/document/d/1FRqxqchiMvc3OYKqkXy7ZNG2Yf_BPyF7xXboIC_0OoA/edit) and the comments under the [demo video](https://www.youtube.com/watch?v=bUYLfmtYh9E).

Last updated 2026-12-19, from the whole doc and all 801 YouTube comments and replies. Many comments are about the old assembly version, so check that a bug still happens in the plugin before working on it.

## Bugs

| Report | Source | Status |
|---|---|---|
| Shadow can't stomp-dash: B in the air does nothing | Doc, Jan 2026 | Open |
| Speed control only takes effect after a character change | Doc | Open |
| Free Water Sliding doesn't work for other characters, who sink in Sonic's Wave Ocean | Doc, Nov 2025 | Open |
| Wall jump stays on when it's turned off in the menu | Doc, Jul 2025; YouTube (2) | The code now checks the setting; not retested |
| Mach speed sections break, for example Kingdom Valley, where Sonic slowly rises off the ground | YouTube (2), 2.0 beta | Open, possibly the water sliding bug below |
| Sonic slides off when running over shallow water at mach speed | Doc, Jun 2025 | Marked "fixed, coming soon" in the doc |
| Dodge doesn't work for Shadow | Doc | Marked "fixed, coming soon" in the doc |
| LB/RB tilts the character in place and kills momentum | Doc, Jun 2025 | Marked "fixed, coming soon" in the doc |
| Infinite jumping after a wall jump, then leaving the stage or switching character | Doc, Jul 2025 (2) | Marked "fixed, coming soon" in the doc |
| After Homing Movement and the boost don't work | YouTube | Boost ported, not released yet; After Homing Movement needs a retest |
| Characters other than Sonic can't move or home after the Tropical Jungle vines | YouTube | Every character can swing and jump off now; moving and homing right after still needs a check |
| Characters other than Sonic can't chain jump or grab vines; they could in the assembly version | YouTube (2 on the plugin, 3 earlier) | Fixed, not released yet |
| Infinite Gauge doesn't fill Silver's red gauge | YouTube (6) | Fixed, not released yet |
| Mach Speed Sonic can't grind rails, for example after a Tropical Jungle vine | Testing, 2026-12-19 | Open; the game gives him no grinding state |
| Amy and Blaze ignore the speed multipliers | YouTube (3) | Fixed in 1.8.0c; check whether it was ported |
| Blaze can't wall jump after her double jump | YouTube | Needs a check in the plugin |
| Crash on launch or when loading a stage | YouTube (several) | Needs details: game version, loader version, log |
| Download links don't work | YouTube (2), 2026 | Primary 2.0 beta link dead on 2026-12-19, also in the pinned comment; the alternative works |
| Dodging is broken in mach speed sections | YouTube, 2.0 beta | Open, possibly the mach speed bug above |
| F12 doesn't open the mod menu | YouTube (2) | Needs details; on some laptops it's Fn + F12 |
| Pressing 5 for Knuckles teleports to the second test stage | YouTube (5), assembly version | Needs a check in the plugin |
| Ultra FPS makes spin dashes and slopes lose speed too fast | YouTube, assembly version | Needs a check in the plugin |
| Infinite Gauge carries other characters' gauge over to Shadow | YouTube, assembly version | Needs a check in the plugin |
| Max gems is lost when a new level starts | YouTube, assembly version | Open |

## Feature requests

| Request | Source | Status |
|---|---|---|
| Dodge and boost for every character, Blaze above all | Doc; YouTube (2) | Boost works for Sonic, Shadow and the snowboard |
| Choose which characters follow you, and spawn one or two companions in any stage | Doc (2); YouTube | Open |
| Option to turn off the dodge and the other new moves | Doc; YouTube (2) | Partly: the LB/RB Camera option moves the dodge to LT + LB/RB |
| Option to turn off camera pans for moves like Chaos Blast and the Super Sonic transformation | Doc | Open |
| More than one custom music track, and a play order | Doc | Open |
| Separate speed multipliers per character | YouTube | Open |
| Boost that uses the gauge | YouTube | Open |
| Change the character switch buttons on a controller | YouTube | Open |
| Turn the HUD off | YouTube | Open |
| Spin dash, or something like it, for every character | YouTube (2, 25 likes) | Done for eight characters, not released yet |
| Shorter homing attack cooldown | YouTube | Open |
| Speed setting for Shadow's vehicles | YouTube | Open |
| Short hop | YouTube | Open |
| Red gem slows time without slowing Sonic | YouTube | Open |
| Amy's invisibility from the Silver beta | YouTube | Open |
| Burning Blaze | YouTube | Open |
| Full list of stage names for `next_area.txt` | YouTube | Open |
| Camera that follows the player through loops | Doc | Open |
| Compatibility with P-06 R | Doc; YouTube | Open |

## Questions that keep coming up

How to open the menu (F12), how to boost (LT + RT), how to dodge (LB/RB), how to switch characters, and which game version the mod needs. These belong in the video description and the install guide.
