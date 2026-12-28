# LLASO Level 2 rooms (Pixel Packers style)

Furnishes five second-floor rooms of LLASO_MainFacility_v7. The Executive Offices (player spawn) are not touched.

| Hierarchy object | Facility room | What's in it |
|---|---|---|
| BreakRoom | L2_BreakRoom | Counter with sink, coffee machine, microwave, cups, open donut box, uppers, fridge, snack and drink vending machines, water cooler, two cafe tables with donut plates, sofa, coffee table, news TV, menu board, posters, bins, plants |
| MeetingRoom | L2_ConferenceRoom | Same as the earlier meeting room pack (table, 10 chairs, display, credenza, whiteboard, posters, banner, status screen, cabinet, plants, lights) |
| CommunicationsCenter | L2_MissionControl | Three analytics screens laid over the facility's built-in wall panels (orbit track, signal, telemetry), 3 rows x 8 operator stations with two monitors each and office chairs, mission clock, comms racks, filing cabinet with a small Teto-style plush on top (north-far corner), plants, banner |
| DataAnalysis | L2_Communications | 8 analyst desks with triple monitors and chairs, wall charts (bars, pie, scatter, heatmap), touch table with a route map, KPI board, printer, filing cabinets, plants, lights |
| TechRoom | L2_ServerRoom | Raised floor, 26 server racks in two rows, overhead cable trays, two cooling units, server status screen, warning sign, fire extinguisher, lights |

Every room has a working door (E to open/close). The Communications Center has a double door.

## Install

1. Copy the `LLASO_L2Rooms` folder anywhere under `Assets` (for example `Assets/Prefabs/LLASO_L2Rooms`).
2. Delete the old `Assets/Prefabs/NASAMeetingRoom` folder. The meeting room is included here now.
3. Open `GameTest`, then **LLASO > Build Level 2 Rooms**. Click **Rebuild** if asked: it removes the old
   `NASA_MeetingRoom` props and any previous build.
4. Save the scene.

To redo one room only: **LLASO > Rebuild One Level 2 Room > ...**.

## Door prompt

The prompt is a dark panel with white text and a white **E** key cap, sized to the screen
(`promptScale` on each Door, default 3.8% of screen height).

## Notes

- Built and checked outside Unity: no overlaps, nothing in a door's swing, windows and the corridor
  window kept clear, every screen and poster checked to read correctly after Unity's OBJ import. The C#
  compiles against the Unity API, but give each room a first look in the editor.
- Textures import with point filtering (no blur) through `Editor/L2RoomsTextureImport.cs`.
- To change a layout, edit `tools/build_l2_rooms.py` and run `python3 tools/build_l2_rooms.py`
  (needs Pillow and matplotlib). It regenerates models, textures, `Scripts/L2RoomLayout.cs` and `layout_preview.png`.
- Classes live in the `LLASO.Rooms` namespace, so they don't clash with the old meeting room scripts.
