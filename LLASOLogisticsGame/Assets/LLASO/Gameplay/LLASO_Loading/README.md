# LLASO_Loading: rolling racks for the cargo container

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
| Hold E on the side of a rack or on an empty shelf | hold right button | Pushes the rack to the door |
| Hold E again at the door | hold right button | Rolls it in, to the left or right: whichever half of the rack the player looks at. A green outline shows where it will stop |
| Hold R at a rack | hold D-pad down | Pulls it back out |

- The player has to walk along with the rack. It stops when the player, another rack, a robot or a loose box is in the way.
- Closed CTBs, water, gas tanks, spacesuits and cold lockers go on racks. Loose supplies don't.
- Two racks can be filled at the same time. A new empty one appears once a rack is parked, up to 16.

## The rules
- A box fits when there is really room for it. Each rack has three shelves of 1.04 x 0.54 x 0.85 m and carries 700 kg.
  The middle shelf folds away for a spacesuit.
- A rack that rolls gets straps and a sign with its mission days and weight.
- Every rack that is parked blocks the ones behind it, so the last days go in first. The game warns when a rack for an early
  day would end up blocked. It doesn't forbid it.
- The screen above the door weighs the left and right end. Up to 5% difference is BALANCED, up to 15% A BIT heavy.
- The tablet counts something as loaded once it is on a rack inside the container. The cargo screens in the hall follow too.
- Nothing is saved when Play stops.

## For later steps
`LoadingStation` and `CargoRack` hold the steps that a robot will use: `rack.Check(item, shelf, ...)`, `rack.Put(item, shelf)`, `rack.Take(item)`.
`LoadingStation.Instance.Left`, `.Right` and `.Tilt` hold the weights for the score.

## Checked, and not checked
Checked outside Unity: the scripts compile against Unity 2021 libraries (with stand-ins for UI, text and input), and they ran
together with the team's real `FirstPersonPickup` through a whole mission: all 379 items in 11 racks, 1,419 kg left and 1,447 kg
right. Not checked: Play mode in Unity 6.
