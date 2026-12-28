# LLASO open area decorations (Pixel Packers style)

Fills the main open hall of LLASO_MainFacility_v7 (the big space where the cargo container sits).
Everything is generated fresh in the Pixel Packers colors. The facility itself is never edited, and your
friend's downloaded assets are left alone.

| Hierarchy group | What's in it |
|---|---|
| WarehouseDoors | Two huge roll-up doors (11.3 m wide) in the two green frames between the hall and the warehouse. E to raise/lower. Warning beacons, bollards |
| CargoContainer | Makes the container the heart of the hall: purple portal gantry over it with 4 floodlights, spinning beacons, two "LLASO CARGO MODULE" banners, a big live load-plan screen facing the hall, painted bay frame with hazard corners, stanchion barrier, floor logo, door ramp and loading terminal at the container's door. Nothing is placed inside or under the container |
| ContainerStaging | Rolling stair, 3 staging pallets, spare rack frames and rails, yellow cable reel, scissor lift table, hand trucks |
| StagingArea | 3 staging pallets, work lights, floor scale, pallet jack, empty pallet stack, packing station, recycling bins, hand truck |
| Racking | 4 orange pallet racks along the hangar wall, shrink wrapper, packing station, pallet jack, empty pallets, orange cable reel |
| Mezzanine | Balcony above the hangar door with stairs to the floor and to the catwalks, CARGO overlook console, tool chest, beacons |
| Catwalks | Railed catwalk loop around the walls at 7 m, joined to the mezzanine |
| Conveyors | Box chute fed from above, conveyor line A from the chute, conveyor line B by the lab, large and small label/tag printers. `ConveyorStraight` is a 2 m piece made for copy/paste |
| FoodLab | Glass-walled mini lab for food checks (bench, microscope, sample trays, sink, fridge, terminal) with a sliding door (E) |
| Quarantine | Wire quarantine cage with damaged/wrong items inside |
| Inspection | Small, medium and large inspection tables, each with an inspection tablet |
| Workshop | Metal module work stand with a habitat module, tool chest, work light |
| Ventilation | Two huge ducts under the roof with drop diffusers |
| FireSafety | Sprinkler pipes and heads (`FireSprinkler` is made for copy/paste), fire extinguishers, red floor tape zones |
| SafetyGear | Eyewash station, first aid station, spill kit, hard hat + safety glasses dispensers, lit exit signs |
| Signs | Editable signs and the "Days without an incident" board |
| RobotWalkways | Yellow/black edges on the spine walkway, the spur to the container door and a new lane to the hangar door (floor markings only, no robot utilities) |

## Install

1. Copy the `LLASO_OpenArea` folder anywhere under `Assets` (for example `Assets/Prefabs/LLASO_OpenArea`).
2. Open `GameTest`, then **LLASO > Build Open Area Decorations**. Click **Rebuild** if asked.
3. Save the scene.

To redo one part only: **LLASO > Rebuild One Open Area Group > ...**.

## Editing

- **Sign text**: select a sign (Signs group) and change **Text** on its Editable Sign component. Hanging signs update both sides.
- **Days without an incident**: select `DaysWithoutIncident`, set **Days**, or right-click the component > **Reset to 0**.
  Tick **Count Up In Play Mode** to add a day every **Seconds Per Day**.
- **Copy/paste pieces**: `ConveyorStraight` (2 m), `FireSprinkler`, `SprinklerPipe` (6 m), `VentDuct` (6 m), `Catwalk_EW`/`Catwalk_NS`,
  `HandTruck`, `WorkLight`. Duplicate one in the hierarchy (Ctrl+D) and move it.
- **Doors**: roll-up doors and the lab door use the same large E prompt as the level 2 doors (`promptScale` on each door).

## Live cargo screens

The big screen at the container, the loading terminal and the two mezzanine console screens are live: only the frame
and header are baked into the picture, and `CargoScreen` draws the numbers and bars from `CargoStats`.

- `CargoStatsFeed` (added once, in the CargoContainer group) reads the team's gameplay twice a second:
  box totals per zone from `RackBuilder`'s slots, stored boxes = `ItemInfo` boxes inside a `GridContainer`,
  and the day from `ManifestManager`. It finds those classes by name, so nothing breaks if they get renamed; the screens
  just say "AWAITING MANIFEST".
- To drive the screens from your own code instead, untick **Read From Scene** on the feed and call:
  `CargoStats.SetZone("EVA GEAR", stored, total); CargoStats.boxesStored = 12; CargoStats.boxesTotal = 60;`
  `CargoStats.status = "LOADING"; CargoStats.Notify();`
- In edit mode the screens show sample numbers so the scene looks alive. Untick **Preview In Editor** on a screen to see
  the real (empty) values. Colors and layout (LoadPlan, Manifest, Overview) are on each `CargoScreen`.

## Notes

- No overhead cranes (as requested). The crane warning beacons went on the warehouse door housings, the chute and the mezzanine.
- Robot walkways are back, but no robot utilities (docking pads, charging stations) since those go somewhere else later.
- The team's `CargoGrid` racks inside the container (from `RackBuilder`) are gameplay, so the builder never touches them.
- Warehouse doors: only one door answers E at a time, the one you're looking at (closest wins a tie), and only that one shows
  the prompt. Their trigger zones are also shallower now, so they no longer overlap in the vestibule.
- Faces that sat exactly on top of each other (the flicker on signs, screens, boards and some props) are now pushed a few
  millimetres apart when the models are generated.
- Lights: work lights, beacons, exit signs and the lab have small real-time lights with shadows off. Delete any you don't want.
- Glass and glowing parts get materials in `LLASO_OpenArea/Materials`, made the first time you build.
- Built and checked outside Unity: no floor props overlap, the container and its door, the corridor doors, the hangar opening, the front
  entrance and the warehouse doorway are kept clear. The C# compiles against the Unity API, but give it a first look in the editor.
- To change the layout, edit `tools/build_open_area.py` and run `python3 tools/build_open_area.py` (needs Pillow and matplotlib).
  It regenerates models, textures, `Scripts/OpenAreaLayout.cs` and `layout_preview.png`.
- Classes live in the `LLASO.OpenArea` namespace.
