# LLASO Robot Hangar

Furnishes the robot hangar: a bay with its own charger for every driving robot, plus a workshop to grow into. Nothing has a function yet.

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

## For scripts later
- `RobotSpots/Spot_Delta`, `Spot_Charlie`, `Spot_Echo`, `Spot_Hotel`, `Spot_Foxtrot`: where each robot charges. Blue arrow = the way it faces.
- `RobotSpots/Point_Repair`, `Point_Upgrade`, `Point_Paint`: where a robot stands at each station.
- Screens and battery bars are pictures for now.

## Foxtrot's size
At its GameTest scale of 2, Foxtrot is 4.34 m tall and the hangar opening is 4.00 m. At scale 1.65 or less (3.58 m) it gets out,
and through the 3.68 m warehouse door too. Its bay and the repair dock fit both sizes.

## Changing the layout
Edit `tools/build_hangar.py` and run it (Python with Pillow, numpy, scipy, matplotlib). It checks for overlaps and flicker, that each
robot fits its bay, and that it can drive to every station. `layout_preview.png` shows the result from above.
