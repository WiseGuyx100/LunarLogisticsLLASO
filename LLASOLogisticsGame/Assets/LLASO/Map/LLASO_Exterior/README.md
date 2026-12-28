# LLASO exterior: Dispatch Bay (finish) + Truck Yard (Pixel Packers style)

Seals the two open sides of the site. Nothing in the facility or the warehouse is edited; both areas are added
next to them and line up with the models already in the scene.

| Area | Where | What's in it |
|---|---|---|
| **DispatchBay** (the finish) | On the big 9.7 m opening in the north wall of the main hall (LLASO_Facility) | A 28 x 20 m room, 10 m high, closed on all sides. Empty payload transporter waiting for the container, **shipment sign-off kiosk** (the finish trigger), live status board, closed "TO LAUNCH SITE" door with beacons, glass dispatch-control booth, final inspection & seal bench, tie-down rack, "Next stop: the Moon" mural, before-you-ship checklist, mission patches, high-bay lights, a DISPATCH sign you can see from the hall |
| **TruckYard** | Outside the 4 open dock bays of the team's warehouse (LLASO_Warehouse) | Concrete truck court around the warehouse's existing apron, 2.4 m chain-link fence with barbed wire tied into the warehouse walls, **locked cantilever gate**, 2 boom barriers, security gatehouse with intercom, access road, 2 parked box trailers in drop stalls, wheel chocks at the docks, dumpsters + compactor + pallets + propane cage, break patio with picnic tables at the warehouse's side exit door (now a real door, E to open), light poles, signs |

How real sites do it (what this copies): the truck court is concrete in front of the docks, the yard is fenced with
barbed-wire chain-link and trucks only get in through a staffed gatehouse with a slide gate and boom barriers; trailers
wait in painted drop stalls. Outbound shipments end at a dispatch/shipping area where the load is inspected, sealed and
signed off before it leaves, which is exactly what the kiosk does here.

## Install

1. Copy the `LLASO_Exterior` folder anywhere under `Assets` (the team keeps packs in `Assets/Prefabs/`).
2. Open `GameTest`, then **LLASO > Build Exterior (Dispatch Bay + Truck Yard)**. Click **Rebuild** if asked.
3. Optional: **LLASO > Exterior Tools > Hide Trees On The Truck Road**. A few of the team's trees stand where the
   access road runs outside the gate. They are only switched off, never deleted, and
   **Show Hidden Trees** brings them back.
4. Save the scene.

To redo one part only: **LLASO > Rebuild Exterior Part > Dispatch Bay / Truck Yard**.

## The finish (sign-off kiosk)

Walk into the Dispatch Bay, go to the purple kiosk on the right, press **E** ("Submit shipment"), then **E** again to confirm.
The status board switches from AWAITING SHIPMENT to **SHIPMENT DISPATCHED** with the mission time, the kiosk says SUBMITTED,
and the green beacons on the launch door start spinning.

Hooks for the team's code (all on `LLASO.Exterior.FinishTerminal`):

```csharp
// run your end screen / score when the player submits
FinishTerminal.Submitted += t => ShowEndScreen();
// or drag a method into "On Submitted" on the kiosk in the Inspector

// block finishing until the job is done (return null when it's OK, or the message the player sees)
FinishTerminal.CanSubmit = () => allBoxesPacked ? null : "Pack all the cargo first";

// finish or reset from code
FindFirstObjectByType<FinishTerminal>().Submit();
FindFirstObjectByType<FinishTerminal>().ResetTerminal();
```

- The board and kiosk show the cargo numbers live from `CargoStats` (the open-area pack) if it's in the project.
- `containerDropPoint` on the kiosk is a transform on top of the transporter deck, sized for the 2.56 x 12.5 m container,
  in case you want to move the packed container there at the end.
- `enableOnSubmit` / `disableOnSubmit` on the kiosk: drop any objects in to switch them on or off when the player finishes.

## The truck yard gate

The gate is **locked**, so the player can't leave: walking up to it only shows "Gate locked: trucks only". The fence has
6 m tall invisible blockers, so it can't be jumped, even from a trailer roof.

When trucks are added: `YardGate.Main.Open();` and `YardGate.Main.Close();` (the gate slides open and the booms lift),
or `YardGate.Moved += (gate, opening) => ...` to react. Untick **Locked** on `SlideGate` to open it with E while testing.

## Notes

- Built for the normal `LLASO_Facility.obj` and `LLASO_Warehouse.obj` (both found in the scene automatically, wherever
  they're imported). The mirrored files work too, but in a mirrored yard the gate's counterweight tail points the other way.
  If the warehouse isn't in the scene, the yard is placed from the facility using the GameTest offset.
- The Dispatch Bay floor goes around the facility's own front apron slab instead of on top of it, so nothing flickers.
  The yard concrete goes around the warehouse's apron the same way.
- The team trees just outside the fence were left alone (they make a nice border); the ones in the break patio and next
  to the bins are inside the fence on purpose.
- Lights: high-bay lights in the bay and two heads per yard pole, all with shadows off. The beacon lights only turn on after the finish.
- Not opened in Unity yet: the C# compiles against the Unity API, and the layout was checked with top-down and 3D renders
  (no props overlapping, dock approaches, gate lanes, the hall opening and the exit door swing are kept clear).
  Give it a first walk-through in Play mode.
- To change the layout, edit `tools/build_exterior.py` and run `python3 tools/build_exterior.py` (needs Pillow, numpy and matplotlib).
  Every run does a 3D clash check (z-fighting and parts poking through each other, against the facility and warehouse too,
  with the gate, boom arms and exit door both open and closed). The facility/warehouse triangles are cached in `tools/src`;
  to refresh them pass the two OBJs: `python3 tools/build_exterior.py <LLASO_Facility.obj> <LLASO_Warehouse.obj>`.

## v2 changes
- Box trailers: the side art was mapped sideways (that's the stripey glitch). Sides and rear now have proper UVs.
- Overlaps fixed: doubled fence corner posts, gate rollers vs bottom rail, gate vs barbed-wire outriggers (gate now 10 cm
  further out), raised boom arm vs its pedestal (pivot moved out), booth desk vs booth walls, "Authorized" sign vs mural,
  transporter wheels/chocks vs the robot lane's end, traffic-light pole inside its head, hydrant, light poles vs stall paint,
  exit door scraping the concrete, floor stencils (now flat decals). STOP stencil now reads for trucks heading out.
- Easter egg: a mini blonde side-ponytail plush with a flip phone is hiding somewhere in the truck yard.
  It regenerates models, textures, `Scripts/ExteriorLayout.cs` and `layout_preview.png`.
- Classes live in the `LLASO.Exterior` namespace.
