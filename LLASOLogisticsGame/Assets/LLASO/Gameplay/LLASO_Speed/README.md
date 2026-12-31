# LLASO_Speed v1 (December 31, 2026)

Less lag, without changing how the game plays. Built on the repo with Bravo's Research Tree (6ddaecd).

## Install
1. Stop Play. Drag `LLASO_Speed_v1.unitypackage` into Unity's Project window and click **Import**. The scene doesn't change.
2. Press Play in GameTest. The Console says `Speed: version 1 is running` and how many old leftovers are off.

## What it does
| What | Before | Now |
|---|---|---|
| Old leftovers far outside of the town (first office, first warehouse, its forest and courtyard, rows of test props) | 3.75 of the scene's 4.36 million triangles and 84 lamps, drawn whenever the camera looked that way | Off in Play |
| The script that switches far lamps off | Switched every lamp on again every 5 seconds, for up to 0.2 seconds | Only changes the lamps that need it |
| Soft shadows in corners (ambient occlusion) | Full size, and needed the map drawn an extra time | Half size, from what is already drawn |
| Sun shadows | 4 steps, highest softness | 3 steps, medium softness |
| The cargo screens | Redrawn twice a second | Redrawn when a number changes |
| Supplies in racks, carts, CTBs and storage | Moved a tiny bit in every frame, for ever | Left alone once they lie still |
| Prompts (E) and item counting | Extra work and memory in every frame | Less of both |

Nothing is deleted. Whatever you move out of those groups to within 25 metres of the building stays on by itself.
`LLASO > Transform to Play Mode` hides the leftovers too.

## If you don't like the shadows
In Assets/Settings: PC_RPAsset > Shadows > Cascade Count 4, Soft Shadows Quality High. PC_Renderer > Screen Space Ambient Occlusion:
Downsample off, After Opaque off, Source Depth Normals.

## Checked, and not checked
Checked outside Unity: nothing the player can reach has a view of the leftovers (990 places, rays against the town and the building),
no other object uses them, the scripts compile, a test of the lamps, and the older tests for sorting, packing, carts, loading, robots, storage and saving.
Not checked: anything in Unity itself, so the frame rate has not been measured.
The triangle counts come from the scene file.
