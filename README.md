# Scrunch

Arcade-idle mobile game (portrait, Unity 6000.0.74f1, URP). Gobb, an upright box robot, opens its front mouth to
swallow trash, shuts it to press a block, tosses the block onto its head, sells the blocks (each one a bale of what was pressed: iron, plastic or sludge) at its base, upgrades itself and drives over zombies. Earth, then the Moon, then Mars.

Open `Assets/Game/Scenes/Scrunch.unity` and press Play. Drag (or WASD / gamepad) to move; everything else is automatic.

## Sorting (branch `feature/trash-sorting`)

Trash lies in three stacked layers, and each needs its own tool: **iron** (magnet), then **plastic and paper** (vacuum),
then **gunk** (scrubber). Gobb wears one tool at a time and swaps it at the base, on the pad of the matching machine:
shredder (magnet), plastic cleaner (vacuum), gunk cleaner (scrubber). Each machine also buys its own kind of block. A layer unlocks when 97% of the one above is gone (`Clean Goal` on the Game object). The ground
turns green only where gunk has been removed. Layer contents are in `TrashField.Build`, tool models in `Tools` (`Depot.cs`).

Only the trash that the current tool can collect is in colour; the rest is grey and lies still. **Prototype:** this branch
plays levels 1 to 3 only, adding one tool per level (gunk, then plastic, then iron). Set `Levels.Prototype` to 0 in
`LevelDef.cs` for all ten levels and the endless ones.

## Where things are

| What | Where |
|---|---|
| Levels 1-10 | `Assets/Game/Resources/Levels` (edit in the Inspector; add `Level 11` to extend the designed set) |
| Endless levels | `LevelGenerator` in `Scripts/LevelDef.cs` (same number, same level) |
| Upgrade prices and strength | `Upgrades` in `Scripts/Save.cs` |
| Pay per level | `Levels.Pay` in `Scripts/LevelDef.cs` |
| The base, its machines and tool pads | `Scripts/Depot.cs` |
| How junk piles up (friction, mound height) | `Grip`, `PileTop` in `Scripts/TrashField.cs` |
| How junk is pushed, and how much the mound and the stack slow Gobb | `TrashField.Step`, `PlayerBot.Pace` |
| How much junk every level gets | `TrashField.Junk` (multiplies each level's Small Trash) |
| Pressed blocks (iron, plastic, sludge) | `Scripts/Blocks.cs`; what the press squeezes out (iron dust, dust, water) is `PlayerBot.Squish` |
| Colours and planets | `Scripts/Palette.cs` |
| Zombies, hordes and the boss | `Scripts/Raids.cs` |
| Ads, analytics, IAP (ZKit) | `Scripts/Services.cs`, the only file that calls ZKit |
| Rebuild the scene and materials | menu `Scrunch > Rebuild Scene` (never overwrites levels) |

Meshes, sounds, icons and effects are generated in code, so there are no third-party art or audio files.

## Turning on ads and analytics

ZKit 1.2.0 is a package, but its SDKs and keys are not set up. Until then ads are skipped on devices and the Editor
grants rewarded ads for free.

1. Switch the build target to Android or iOS.
2. `BlackCandy > ZKit > Install Packages`
3. `BlackCandy > ZKit > Settings`: enter the keys, then `Setup Credentials`.

Ad placements: `WinDouble` (rewarded), `LevelEnd` (interstitial, from level 4).

## Building

Switch to the platform first (`File > Build Profiles > Switch Platform`), then build. Building Android while the Editor
is on Mac (or the reverse), for example from the command line, can pack the wrong render resources: the build reports
success but the game shows a pink screen. Builds go in `Builds/`, which git ignores.
