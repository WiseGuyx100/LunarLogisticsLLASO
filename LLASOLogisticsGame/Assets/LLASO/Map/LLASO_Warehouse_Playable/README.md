# LLASO warehouse remake, version 2 (Pixel Packers style)

A new inside for the warehouse, laid out for the new gameplay: **order, inspect, store, pack**. The building is the same
size, in the same place, with the same four docks, side exit and door to the main hall. The facility isn't touched.

Nothing moves yet, and nothing is lying around: the belts, racks, benches and cradles are empty. Only the CTB models stand
in their room.

- `layout_preview.png`: the plan from above, with the area the middle of Foxtrot can reach
- `warehouse_views.png`: views from inside, with your robots standing in
- `ctb_6u_fit.png`: the 6U CTB and what fits in it

## Install

1. If you have version 1, delete its `LLASO_Warehouse_Playable` folder from `Assets` first.
2. Copy the new `LLASO_Warehouse_Playable` folder anywhere under `Assets`. Keep the folder's name.
3. Open `GameTest` and run **LLASO > Build Warehouse**. Click **Rebuild** if it asks.
   - The old `LLASO_Warehouse` is switched off, not deleted. Leave it in the scene: the exterior pack uses it to line up.
   - It asks about the `CargoBoxes` on the floor. Some of them now stand inside belts and racks, so **Switch them off** is
     the tidy choice. While they're off, scripts that look for loose boxes (such as `AIHelper`) won't see them.
4. Optional: **LLASO > Warehouse Tools > Put Copies Of The Robots On Their Spots**. It copies Alpha, Bravo (`Beta`), Golf
   and Bob from the hangar at the size they have there. The originals don't move.
5. Save the scene.

Other tools in **LLASO > Warehouse Tools**: switch between the old and new warehouse, show or hide the floor boxes.
Building again replaces `LLASO_Warehouse_Playable`, so keep your own objects outside it.

## Update from December 29, 2026: Bob's bay

The storage and the cold store are smaller, so the crane has a floor of his own. In a scene that has the warehouse already,
run **LLASO > Update Warehouse Floor** once and save the scene. It only takes away, moves and adds what is different. The rest
of the scene stays the way it is, and Ctrl+Z takes it back.

## The rooms

| Section | What's there |
|---|---|
| Order | 4 truck loaders with extending booms, 4 short lanes joining one belt along the docks |
| Inspect | One belt through **Alpha** to a sorter with a red and a blue pickup station. Receiving desk, problem shelf and inspection table are against the walls |
| Store | 3 racks along the wall |
| Cold store | Small walk-in cold room with 4 freezers and one door |
| Bob's bay | The free floor under the crane, with the rescue pad for broken robots |
| Pack | 2 packing benches, CTB screen, belt through **Bravo**, rail for **Golf**, green pickup station |
| CTB supply | Your team's CTB models on shelves, plus the new 6U |
| Ready to load | Lift table for big CTBs, 2 loading cradles, seal cabinet |

## Room for the robots

`tools/route_check.py` drives a rectangle the size of each robot, plus 10 cm all round, through the whole building. From
the hall door, Charlie, Delta, Echo, Foxtrot and Hotel each get to all work places (every rack, pickup, bench, desk and
door). Foxtrot is checked at scale 1.65. It assumes robots can turn on the spot.

The pockets between the truck lanes are too closed off for robots. The player can squeeze in along the dock wall.

## The 6U CTB

Made from the team's `CTB_Box_Square` with the same stretching as `CargoBoxMaker`, at the 6.0 CTB size in `RackBuilder`
(89.7 x 81.9 x 53.3 cm). It uses the team's `CargoBody` and `Rim_*` materials, so changing the rim material changes its color.
The builder saves three prefabs in the pack's `Prefabs` folder:

| Prefab | What it is |
|---|---|
| `CTB_6U` | Closed crate |
| `CTB_6U_Open` | Hollow crate with a separate `Lid`. Empty objects inside mark where smaller CTBs go: `Fit_6x1U`, `Fit_3x2U_Flat`, `Fit_2x3U` |
| `CTB_2U_Flat` | A 2U that is two 1Us side by side (85 x 50.2 x 24.8 cm) |

Why the flat 2U: at the real sizes, six 1U or two 3U fit in a 6U, but only two of the normal, cube-shaped 2U do (with room
left for two 1U). Three flat 2U fit exactly. The 6U prefabs have no `ItemInfo` yet, so the manifest doesn't count them.

## For your scripts (all inside `LLASO_Warehouse_Playable`)

| What | Object |
|---|---|
| Belts | every object ending in `_Belt` (the frame is separate). Front (+Z) is the way it runs. The decks at the merge and the sorter are `MergeDeck` and `SorterDeck` |
| Route of a box | `BeltPaths/Path_Dock1_To_Sorter` (to Dock4), `Path_Sorter_To_Red`, `Path_Sorter_To_Cold`, `Path_Packing_To_Pickup`: children P0, P1, ... in order |
| Shelf positions | `RackRed_*` > `Slots` > `Slot_L1_1` to `Slot_L3_3` (27 in total) |
| Robot points | `RobotSpots`: `Point_Pickup_Red`, `Point_Pickup_Cold`, `Point_Pickup_Packed`, `Point_PackingBench_1/2`, `Point_BigCTB`, `Point_Load_1/2`, `Point_CTBSupply`, `Point_ColdRoomDoor`, `Point_Rescue`, `Point_RobotTurn`, `Point_ToFacility` |
| Fixed robots | `RobotSpots`: `Spot_Alpha`, `Spot_Bravo`, `Spot_Golf`, `Spot_Bob` |
| Bob's bridge | `CraneAndRails/CraneBridge`, slides along local Z on the yellow rails |
| Truck loader booms | `Lanes/Lane1_TruckLoader_Boom` (to Lane4), slide along local Z |
| Status board | `Signs/WarehouseStatusBoard` > `Count_Ordered`, `Count_Inspected`, `Count_Stored`, `Count_Packed` (TextMeshPro, all 0 for now) |
| Supplies | `Models/Supply_*` (Water, Food, Medical, Battery, Samples, Tools, Clothing, Oxygen, Filter) and `Bin_Red` / `Bin_Blue`. They're in the pack but not placed, ready for when ordering works |

`DeliveryPoint` and `InventoryManager` weren't touched. The shop's orders still land at dock 2, whose belt is left empty
for them. Large orders spread past the belt, as they did on the old floor.

The CTBs on the shelves are display copies: their `ItemInfo` and `Rigidbody` are taken off the copy, so the manifest never counts them.

## Good to know

- **Foxtrot is too tall for the hall door.** At scale 2 it is about 4.3 m, and the raised door leaves about 3.7 m. Scale 1.65 or less fits.
- The spacesuit crate (`EVA-01`, 1.1 m) is too tall to go upright through Alpha's 0.9 m tunnel. Lay it down, or skip Alpha for it.
- Which supplies are cold follows the Temperature column in the team's cargo list: food, medical, batteries and samples go blue, the rest red.
- Sizes of the new props (belts, racks, benches, supplies) are my own choice, picked to fit the robots and CTBs. They aren't from NASA documents.
- Checked outside Unity: the scripts compile, no two parts overlap or flicker, and every robot route is open. This version (round 3) has not been opened in Unity yet.
- If Golf faces the wall after copying, turn it 180 degrees. Its FBX was placed using the OBJ version of the same model.
- Hidden plushes: Luma hugs her star somewhere in the green section, and Pippa keeps warm with cocoa in the cold store. Both are our own characters.
- **Golf's beam** (yellow, in Pack) is what Golf hangs from. It stays switched off until Golf is there: the robot copy menu shows it, or enable `CraneAndRails/GolfRailMount` yourself.
- **Glass fix:** building the warehouse also sets the glass materials of the Exterior, Office and Open Area packs to front faces only. That was the flicker on the green exit door.

To change the layout: edit `tools/build_warehouse.py`, run `python3 tools/build_warehouse.py` (needs Pillow, numpy, scipy, matplotlib), then build again in Unity.
