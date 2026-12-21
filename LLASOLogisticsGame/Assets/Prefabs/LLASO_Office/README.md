# LLASO Executive Office (Pixel Packers style)

Furnishes the level 2 office (`LLASO_L2_ExecutiveOffices`, where the player spawns) of LLASO_MainFacility_v7.
The facility model is not modified, and nothing the team already placed is deleted or moved.

## Install

1. Copy the `LLASO_Office` folder anywhere under `Assets` (for example `Assets/Prefabs/LLASO_Office`).
2. Open `GameTest`, then **LLASO > Build Office**. Click **Rebuild** if asked (it only replaces an earlier `LLASO_Office`).
3. Check the Console line that starts with `[LLASO Office]`, then save the scene.

## What's in it

| Group | Contents |
|---|---|
| Desk | Horseshoe desk built **under the team's existing computer** (the `Monitor` with `ComputerScreen`, E to use), two side monitors (robot fleet, manifest), keyboard, mouse + pad, wireless charging pad with a phone, headset on a stand, big red **ROBOT HALT** button, checklist clipboard, logbook, pen cup with pens, sticky notes, coffee mug, desk lamp, executive desk chair, trash bin, blue LED floor glow and purple LED desk edge |
| MeetingNook | Round glass table with four office chairs |
| WorkTable | Large white table with rolled plans, a lunar habitat dome model and a tablet |
| CoffeeStation | Credenza by the door with coffee machine, second mug and printer |
| Lounge | Purple couch with LED underglow and pillows, rug, two plants |
| Walls | Two framed architectural plans on the **left wall** (as you walk in): the LLASO facility (both floors, drawn from the real model, with "you are here") and the lunar habitat (from the team's habitat scene). Team logo facing the desk, Earth and Lunar clocks above it, US and NASA flags |
| Screens | News loop with six "NASA footage" scenes and a scrolling ticker; weather screen cycling site weather, 5-day forecast and space weather |
| Safety | Wall-mounted emergency phone, first aid kit, AED cabinet |
| HVAC | Two ceiling diffusers, a wall return vent, thermostat |
| Lighting | Purple LED cove strip round the ceiling, blue strip behind the couch, five downlights, LED colour wash, two fill lights (Bright mode), light switch |
| Door | Sliding security door with a badge reader on each side |
| Blinds | Working blinds on all three windows |

There's also one small hidden extra. Look up on your way out.

## Changes in v2

- Fixed every overlapping or flickering surface found by a new automated 3D clash check (chair bases, desk ends,
  couch arms and glow cap, table glow strips, headset band, monitor bezels, logbook, button label, screen and
  picture decals, sticky notes, plush). The check now runs on every build.
- Everything on the break-room wall was floating 20 cm off it (the wall is 9.65 m from the south wall, not
  9.45 m). It now sits flat on the wall.
- Blinds stop 5 cm above the window sill instead of dipping into it.
- The mini plush is smiling and blushing.
- The light switch modes are now clearly different (see Controls).

## Controls (aim and press E)

- **Badge reader**: opens the security door. It closes by itself 3 s after the doorway is clear and never closes on the player.
- **Blinds**: close the slats, then raise, then lower again.
- **Red button**: toggles "halt all robots" (press again to release).
- **Light switch**: cycles three moods that look very different:
  - **Dim** (start): warm low downlights, LED strips at normal glow.
  - **Bright**: cool white downlights at full power plus two fill lights, LED strips toned down.
  - **LEDs only**: downlights and their glowing discs off, purple/blue LED strips and wash turned way up.

  The scene's flat ambient light is strong enough to drown out small lamps, so while the camera is inside the
  office `OfficeLights` scales the ambient for the current mode (it fades at the door and puts the ambient back
  exactly when you leave). Untick **Adjust Ambient Inside** on `LLASO_Office/Lighting` to turn that off; every
  mode's numbers are editable there too.

The prompt uses the same dark panel and E key cap as the level 2 doors. The team's computer keeps its own E interaction.

## Hooks for the team's code

```csharp
// robots: listen for the red button
LLASO.Office.RobotHaltButton.HaltChanged += engaged => { /* stop or resume every robot */ };
bool halted = LLASO.Office.RobotHaltButton.HaltEngaged;
// (or use the onHalt / onResume events on the button in the Inspector)

// badges: make the door need a badge the player has picked up
LLASO.Office.SecurityDoor.PlayerHasBadge = false;   // readers show "Badge required" until set true
```

- **Clocks** (`OfficeClock`): Earth shows the computer's local time with UTC underneath. Set `timeZoneId`
  (e.g. `America/Chicago`) to pin a time zone. Lunar shows local solar time at the habitat: one lunar day is
  29.5 Earth days split into 24 lunar hours, 12:00 is local noon. `siteLongitude` moves the habitat.
- **Ticker** (`NewsTicker.message`) can be changed at runtime.

## Things the builder checks

- It looks for a `ComputerScreen` near the desk spot and builds the desk around it. If the monitor isn't sitting at
  0.70 m (the desk top), the Console says so.
- If `OfficeChairR6` or `DeskLampR6` is already at the desk, this pack's desk chair or lamp is added switched off,
  so there are no doubles. Enable whichever you prefer.
- The wall `ComputerScreen` on the door wall is left alone and nothing is placed in front of it.
- The player spawn and the walk from the spawn to the door stay clear.

## Notes

- Layout checked outside Unity: no overlaps, desk items on the desk top and off the monitor, nothing in the
  sliding door's path or over the windows, and every picture reads correctly after Unity's OBJ import.
- 3D clash check outside Unity: every triangle of every prop is tested against every other prop and against the
  facility's own walls, windows and door frame (`tools/src/office_shell.json`, cut from the facility OBJ), with
  the sliding door both closed and open. It fails the build on any edge poking through another surface and on
  any two same-facing surfaces closer than 3 mm (the cause of flickering "z-fighting").
- Walls: the break-room wall face is at facility OBJ z 13.00, so the office is 9.65 m wide (not 9.45).
  Everything on that wall (couch, plans, phone, inside badge reader, switch, thermostat, plants) sits flat on it.
  The C# compiles against the Unity API (no `GetInstanceID` or old `FindObject` calls), but give the room a
  first look in the editor.
- Textures import with point filtering (no blur) through `Editor/OfficeTextureImport.cs`.
- To change the layout, edit `tools/build_office.py` and run `python3 tools/build_office.py`
  (needs Pillow and matplotlib). It regenerates models, textures, `Scripts/OfficeLayout.cs` and `layout_preview.png`.
  Add `--facility path/to/LLASO_Facility.obj` to redraw the facility blueprint and re-cut the wall shell used by the clash check.
- Classes live in the `LLASO.Office` namespace.
