# LLASO_Manifest: the manifest on the player's tablet

M used to open see-through text on the screen. Now it lifts the player's own tablet, and the manifest is on the tablet.

## Install
1. Put the whole `LLASO_Manifest` folder inside `Assets`. `LLASO_Orders` has to be in the project too.
2. Open **GameTest** and run **LLASO > Build Manifest Tablet**.
3. Save the scene, press Play, press M.

The menu can be run again at any time, and Ctrl+Z undoes it. None of the team's files are changed. The old manifest is only
switched off: the `ManifestManager` component and `Canvas/ManifestPanel`. Tick both on again (and switch `LLASO_Manifest` off)
to get it back.

## Buttons
The keys are the same as before, plus up and down.

| Key | Controller | What |
|---|---|---|
| M | + | Lift the tablet, put it away |
| [ and ] | L and R | Previous, next day |
| Up, Down or mouse wheel | D-pad | Pick an item. While a box is held, the arrows and the D-pad turn the box instead. |
| F | Y | Make the picked item glow through walls: the nearest one that isn't loaded yet |
| Tab | - | Switch between the checklist and the stored items (the old tracker) |

Key 2 still opens the tablet's own home screen.

## The mission days
The checklist has one page for every mission day. Order, pack and load from day 14 down, so that day 1 ends
up closest to the door. The tablet opens on the day to work on, and tells which day goes in the container next. It only tells:
loading in another order still counts.

Which items belong to which day is in the `Days` column of the shop's `LunarItemCatalog.csv`: `1:4 8:4` means 4 for day 1 and
4 for day 8. The numbers should add up to `Qty`; whatever is missing goes to day 1. The shop, the tablet and the CTB screen all
follow that column.

Two of the same item are the same thing. What is ordered or arrives goes to the first day, from day 14 down, that still misses one, until it is
packed in a CTB, which has a day of its own. Water, gas, suits and cold lockers have no CTB: once loaded they count from day 14 down too.

## What the columns count
| Column | Counts |
|---|---|
| Needed | For this day: `Days` in the shop's `LunarItemCatalog.csv` |
| Ordered | Ordered in the shop |
| Arrived | Off the truck |
| Packed | In a CTB for this day. "-" for things that don't go in one, and while `LLASO_Packing` isn't in the scene |
| Loaded | Put down inside the cargo container (`CargoGrid`). What belongs in a CTB only counts in a closed one |

A number gets a green block once it reaches the needed amount. Spares never count towards the total of 379.
Only shop supplies are listed. The 70 boxes that were already packed belong to the old plan, so they aren't on the checklist,
but they still show up under stored items after they are stored with T.

## Good to know
- The AI helper still describes the old manifest, because that text is inside `AIHelper.cs` (`gameRules`).
- The cargo screens keep showing day 14. Players can't change the day any more.
- If the tablet is rebuilt with `TabletBuilder`, nothing has to be done here. The manifest is put on it when the game runs.
- `ManifestTablet` on the `LLASO_Manifest` object has the settings: reading position, tilt, speed and hand movement.

## Checked, and not checked
Checked outside Unity: the scripts compile against Unity 2021 libraries (with small stand-ins for UI, text and input), and they
ran together with the team's real tablet scripts through simulated key presses, orders and deliveries.
Not checked: Play mode in Unity 6.
