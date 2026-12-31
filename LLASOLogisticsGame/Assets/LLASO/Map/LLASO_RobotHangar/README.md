# LLASO Robot Hangar

Furnishes the robot hangar: a bay with its own charger for every driving robot, plus a workshop where the player looks after them. The stations start by themselves in Play.

## In the game
| Look at | E |
|---|---|
| Battery in the rack | Take it, then E on any robot fills its battery. The empty one charges for a minute |
| Upgrade console | The research tree: a branch for each of the nine robots. Every item in the cargo container is one point to spend |
| Paint can or body panel | Take it, then E on a robot or on the booth sends that robot to the paint booth |
| Paint booth | Give a robot its own colors back |
| Hat or bow tie | Take it, then E on a robot puts it on |
| Spare wheel, roll of cable | The one on the dock's sign repairs a broken robot there at once |
| Toolbox | Take it, then E on a robot checks it: half the breakdowns for 15 minutes |
| Control desk | Charge, check or steer every robot |

Q puts back what you carry. Foxtrot is too long for the booth, so it is painted at the repair dock. The turntable and the wall of modules are only scenery now.

## Install
1. Copy the whole `LLASO_RobotHangar` folder into `Assets` and let Unity import it.
2. Open GameTest and choose **LLASO > Build Robot Hangar**.
3. Optional: **LLASO > Hangar Tools > Park The Robots In Their Bays** moves Delta, Charlie, Echo, Hotel and Foxtrot onto their chargers. Building alone never moves a robot.
4. Save the scene. Ctrl+Z undoes either step.

## What's in it
| Area | Contents |
|---|---|
| ChargingBays | Five bays, each with a different charger: Delta's low dock, Charlie's tower with a plug arm, Echo's power bar, Hotel's tall frame with hand rests, Foxtrot's power station |
| Power | Power cabinets, cable tray to the bays, spare battery rack |
| ControlDesk | Three-seat desk under the crew, power and map screens |
| RepairDock | Drive-in gantry with hoist and hanging tools, in a straight line from Foxtrot's bay |
| Workshop | Workbenches, tool chest, spare parts, wheels, welding cart |
| Upgrades | Floor turntable, ceiling ring with tool arms, console, hologram, wall with ten upgrade modules |
| PaintAndDressUp | Paint booth, paint cans, body panels in eight colours, hats and bow ties |
| ObservationDeck | Balcony over the entrance with stairs, sofa and desk |
| Hidden | One small easter egg |

## The research tree
- All upgrades are entries in `Scripts/ResearchTree.cs`: robot, name, text, picture, cost and what they need. The columns, lines and sizes on the screen follow from that. Alpha, Bravo and Charlie have their real upgrades, the other robots have test upgrades that change nothing.
- `needs` = all of these first, `needsOne` = one of these is enough, `shuts` = locks these out, `max` = a golden Max Upgrade, `quote` = a red line above the text. `clashes` = can't work at the same time as these: whoever has both (after Charlie's "Perkaholic") switches between them. `always` = its locks stay, also with Perkaholic.
- Pictures: `Resources/Research/<picture>.png`, 16 x 16 pixels.
- An upgrade can already change speed, work, battery, power use, breakdowns, repairs, view, a headlight and an antenna for the five robots that drive. Any other script asks `RobotUpgrades.Has("id")` (LLASO_Robots).
- One point for each item, from the most items that were ever in the container together. Taking one out and loading it again gives nothing. A part that Alpha fixed gives one more.
- Also on the tablet: its last button, with 4, or the arrow keys and Enter (`HangarStations.Tablet.cs`).
- Unlimited points for this saved game: click the coin at the top and type `llaso`. The same again turns it off.
- To try it in Play: **LLASO > Give 50 Research Points (test)** and **LLASO > Reset Research (test)**.

## For scripts later
- `RobotSpots/Spot_Delta`, `Spot_Charlie`, `Spot_Echo`, `Spot_Hotel`, `Spot_Foxtrot`: where each robot charges. Blue arrow = the way it faces.
- `RobotSpots/Point_Repair`, `Point_Upgrade`, `Point_Paint`: where a robot stands at each station.
- `HangarStations` runs everything and starts by itself when `LLASO_RobotHangar` is in the scene. The partial files hold the machines, the live screens, and the desks with the saved game.
- `RobotLink` asks LLASO_Robots for batteries, visits and repairs by name. `RobotPaint` colors copies of the robots' materials, never the files.
- `Resources/HangarParts.bytes` has the models cut into parts, and the screens' pictures. After a change in `tools/props.py` or `textures.py`, run `tools/pieces.py` too.

## Foxtrot's size
At its GameTest scale of 2, Foxtrot is 4.34 m tall and the hangar opening is 4.00 m. At scale 1.65 or less (3.58 m) it gets out,
and through the 3.68 m warehouse door too. Its bay and the repair dock fit both sizes.

## Changing the layout
Edit `tools/build_hangar.py` and run it (Python with Pillow, numpy, scipy, matplotlib). It checks for overlaps and flicker, that each
robot fits its bay, and that it can drive to every station. `layout_preview.png` shows the result from above.
