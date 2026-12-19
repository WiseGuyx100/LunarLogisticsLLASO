# NASA meeting room asset pack (Pixel Packers style), v3

Unity 6 project: LLASOLogisticsGame. Room: `LLASO_L2_ConferenceRoom` in `LLASO_MainFacility_v7`.

## Setup in Unity

1. Delete the old `NASAMeetingRoom` folder from the project (the old `.obj` files are mirrored).
2. Copy `Assets/NASAMeetingRoom` from this zip into the project's `Assets` folder (any sub-folder works).
3. Open the scene that contains the facility.
4. Menu: **LLASO > Build NASA Meeting Room**. Click **Rebuild** when asked. This removes the old
   `NASA_MeetingRoom` and any loose props from the earlier build (only objects that use this pack's models).
5. The builder finds the conference room in the facility on its own. Do not move `NASA_MeetingRoom`.
   The Console says which orientation it found (normal or mirrored facility).
6. Play, walk to the door and press **E**.

## What changed in v3 (orientation fix)

- **Mirrored text:** Unity's OBJ importer flips the X axis. The old models were written without
  accounting for that, so every sign read backwards. The models are now written pre-flipped, so they
  import exactly as designed. The generator re-imports each picture the way Unity does and checks that
  it reads left-to-right and faces into the room.
- **Wrong place:** the same flip puts the facility's conference room at Unity x = +24.85 to +36.05
  (not -36 as the last README said). The builder now locates the room in the scene, and works with
  `LLASO_Facility.obj`, `LLASO_Facility_MIRRORED.obj`, or a facility that has been moved, rotated or
  scaled (including a negative scale).
- **Door:** sits in the real opening, centred in the wall, with a 3 cm gap at each jamb, and swings into the room.
- **Layout:** re-planned around the real walls. The window wall (glass plus the facility's purple
  accent panel) is kept clear. Nothing hangs over the door opening or sits in the door's swing.

## Room (from LLASO_Facility.obj, metres)

| | OBJ file | Unity (normal OBJ) |
|---|---|---|
| Door wall (east in the file) | x = -24.85, opening z 22.30 to 24.10, 2.60 m high | x = 24.85 |
| Window wall | x = -36.05, glass z 21.40 to 25.00 | x = 36.05 |
| South wall (Break Room side) | z = 20.20 | z = 20.20 |
| North wall | z = 26.25 | z = 26.25 |
| Floor / ceiling | y = 4.35 / 9.00 | same |

Interior 11.20 x 6.05 x 4.65 m.

## Layout (see layout_preview.png)

- Centre: rug, 3.6 x 1.3 m conference table on two pedestals, 10 chairs all facing the table.
- North wall: credenza, 2.4 x 1.4 m display above it (centre 1.95 m), a poster either side.
- South wall: whiteboard facing the display, tall storage cabinet toward the windows.
- Door wall: banner south of the door, status screen north of it.
- Corners: three plants. Ceiling: six light panels.

## Door (the one functional object)

- `DoorInteractable` sits on the hinge (north jamb). The leaf turns 90 degrees into the room.
- The leaf has a solid BoxCollider. A trigger zone 1 m deep on each side shows "E to open door" / "E to close door".
- E uses the new Input System when enabled, otherwise `Input.GetKeyDown(fallbackKey)`.
- The player is found by the `Player` tag or a CharacterController.

## Changing things

Edit `tools/build_assets.py` (room numbers at the top, furniture in `layout()`), then run
`python3 tools/build_assets.py`. It rebuilds models, textures, the layout table and the preview, and
prints a check for overlaps, blocked door or windows, chairs facing the wrong way and mirrored pictures.

## Not verified

- Built and checked outside Unity. I could not open the editor, so give the scene a first look.
- If surfaces show pink or plain white, reassign the materials from the `Textures` folder.
- The facility is not modified.
