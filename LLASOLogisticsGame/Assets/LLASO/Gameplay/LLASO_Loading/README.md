# LLASO_Loading: rolling locker racks for the cargo container

The player fills a rack on wheels in front of the container and pushes it in. It rolls along rails in the floor to the left or
right end and locks in place. The outside of the container and its entrance stay as they are.

## Install
1. Drag `LLASO_Loading_v1.unitypackage` into Unity's Project window and click **Import**. It holds the newest `LLASO_Orders`,
   `LLASO_Manifest`, `LLASO_Sorting` and `LLASO_Packing` too, and updates them where they are.
2. Open **GameTest** and run **LLASO > Build Rolling Racks**.
3. Save the scene and press Play.

The menu switches the old shelves in the container off (`CargoGrid > Racks (built)`). It doesn't delete them. It can be run again
at any time, and Ctrl+Z undoes it. None of the team's scripts are changed.

## How it plays

| Keyboard | Controller | What it does |
|---|---|---|
| E at a shelf, holding a box | right button | Puts it on the rack. A green outline shows where it goes |
| E on a box, empty hands | right button | Takes it off again |
| The same two at a rack in the container | right button | Fills and unloads it right there |
| Hold E on the side of a rack, on an empty shelf or on an empty rack | hold right button | Pushes the rack to the door |
| Hold E again at the door | hold right button | Rolls it in, to the left or right: whichever half of the rack the player looks at. A green outline shows where it will stop |
| Hold E at a rack in the container | hold right button | Locks it, and the ones behind it: the bolts go down and their lights turn green |
| Hold R at a rack | hold D-pad down | Pulls it back out |

- The player has to walk along with the rack. It stops when the player, another rack, a robot or a loose box is in the way.
- Closed CTBs, water, gas tanks, spacesuits and cold lockers go on racks. Loose supplies don't.
- A rack can go in empty or half full (`LoadingStation.Inside.cs`). What goes on it in the container counts as loaded right away.
- The open sides of both rows are at the aisle. A rack for the front row turns around on its way in. Between two full rows the
  player walks sideways, and a box in their hands goes through the shelves.
- Two racks can be filled at the same time. A new empty one appears once a rack is parked, up to 16.

## The rules
- A box fits when there is really room for it. The rack takes the closest place to where the player looks, and that locker opens.
- There are four kinds of racks (`RackKind.cs`). All have the same frame and hold 24 CTBs of size 1U or 700 kg:
  STOWAGE RACK (4 single, 2 double and 1 quad locker), WIDE STOWAGE RACK (3 quads), EXPRESS RACK (8 singles and an open bay with
  power for the cold lockers) and STOWAGE PLATFORM (open; its middle shelf folds away for a spacesuit).
- Golf doesn't move a rack that the player fills in the container. Empty racks teach the robots nothing until something is on them.
- R (D-pad down) at an empty rack next to the ramp gives the next kind.
- The container holds 16 racks: 384 CTBs of size 1U. It carries 3750 kg (`Cargo Limit` on LLASO_Loading); the mission is about 2870 kg.
- A rack that rolls gets straps and a sign with its mission days and weight.
- Every rack that is parked blocks the ones behind it, so the last days go in first. The game warns when a rack for an early
  day would end up blocked. It doesn't forbid it.
- The screen above the door weighs the left and right end. Up to 5% difference is BALANCED, up to 15% A BIT heavy.
- The tablet counts something as loaded once it is on a rack inside the container. The cargo screens in the hall follow too.

## Golf (comes with LLASO_Golf_v1)
Golf installs the racks inside the container. How it works is in the README of LLASO_Robots; what it does with the racks is in
`LoadingStation.Golf.cs`. Racks from a saved game from before that count as locked.

## For later steps
`LoadingStation` and `CargoRack` hold the steps that a robot will use: `rack.Check(item, place, ...)`, `rack.Closest(item, ref place, ...)`, `rack.Put(item, place)`, `rack.Take(item)`.
`LoadingStation.Instance.Left`, `.Right` and `.Tilt` hold the weights for the score.

## Checked, and not checked
Checked outside Unity: the scripts compile against Unity 2021 libraries (with stand-ins for UI, text and input), and they ran
together with the team's real `FirstPersonPickup` through a whole mission: all 379 items in 11 racks, 1,419 kg left and 1,447 kg
right. Not checked: Play mode in Unity 6.
