# LLASO_Packing: pack CTBs by hand

The player picks a CTB on the screen in the packing area, fills it by hand on a bench, closes it and carries it away.

## Install
1. Drag `LLASO_Packing_v4.unitypackage` into Unity's Project window and click **Import**. It holds the newest `LLASO_Orders`,
   `LLASO_Manifest` and `LLASO_Sorting` too, and updates them where they are.
2. Only when the packing station isn't in the scene yet: open **GameTest** and run **LLASO > Build Packing Station**.
3. Save the scene and press Play.

The menu can be run again at any time, and Ctrl+Z undoes it. None of the team's scripts are changed.

## How it plays
Everything is the E key (or the right button on a controller, except on the CTB screen, which needs mouse or keyboard).

| Where | What E does |
|---|---|
| CTB screen between the benches | Pick a day (up, down), what goes in (left, right) and a size (1 to 6). Enter puts the open CTB on the closest free bench |
| At the open CTB, with a supply | It goes in |
| On a supply in the CTB, with empty hands | Take it out again |
| On the lid | Close the CTB. From then on it is a box to carry. An empty one is put away instead |
| At a free bench, with a closed CTB | Open it again |

## The rules
- An item fits when there is really room for it: its size from the catalog against the real size of the CTB. Items may lie on any
  side, and the ones already inside move up when that makes room.
- The color says what is in it, and nothing else goes in: Food orange, Clothing yellow, Hygiene pink, Medical green,
  Spacewalk purple, Maintenance white, Science cyan. These are the shop's groups. Names and colors are in `CargoKind` in
  `SupplyCatalog.cs`. The tablet shows the same color in front of every item.
- Each CTB belongs to one mission day, and only what that day still needs goes in. The closed CTB says both: "FOOD, DAY 3".
- Each CTB has a weight limit. Both the room and the weight show below the CTB while the player looks at it.
- Alpha has to check an item before it can be packed.
- Water, gas, spacesuits and cold lockers don't go in CTBs. The tablet shows "-" for them under Packed.
- On the tablet, an item that belongs in a CTB only counts as loaded in a closed CTB inside the cargo container.
- Two benches, so two open CTBs at a time. Bags are free. Nothing is saved when Play stops.

| Size | Inside | Limit |
|---|---|---|
| 1U | 50.2 x 42.5 x 24.8 cm | 26.8 kg |
| 2U | 50.2 x 42.5 x 50.2 cm | 53.6 kg |
| 3U | 74.9 x 42.5 x 50.2 cm | 80.4 kg |
| 4U | 89.7 x 50.8 x 53.3 cm | 90.8 kg |
| 5U | 89.7 x 66.4 x 53.3 cm | 113.4 kg |
| 6U | 89.7 x 81.9 x 53.3 cm | 136.1 kg |

Sizes are from the team's `RackBuilder`, limits from the Bags sheet of `LLASO_Item_Manifest.xlsx`. All of it can be changed in
`CtbKinds.cs`, except the colors.

## Bravo checks every CTB
The packing belt stops a filled CTB under Bravo, and Bravo asks for help until it knows that size. E at Bravo opens the check:

1. **What is wrong with it?** The screen shows the CTB's six sides (1 to 6 or a click). One to three of them have a fault: a torn strap, a
   hole, a label with the wrong day or the wrong name, or one that is crooked or upside down. Picking it mends it. After picking a side
   that is fine, this CTB doesn't count for Bravo. The faults are only on the screen, the real CTB never changes.
2. **Lock it.** Space, Enter or a click while the light is in the green field locks a latch. 1U to 3U have two latches, 4U to 6U have
   four. A miss costs nothing.

- Three CTBs of a size in total and Bravo does that size alone. Every size counts for itself: two 1U and one 4U still need one more 1U.
- A CTB with a part that Mainframe scanned teaches its size at once, like with the other robots.
- The CTB waits under Bravo until it is checked, so Hotel waits too when the belt is full. The player can also take it off the belt.
- What Bravo knows is saved with the robots. "New mission" keeps it, "Start all over" forgets it.

```csharp
BravoStation.Instance.knowsAll = true;      // for upgrades: Bravo needs no lessons
BravoStation.Instance.faster = 1.5f;        // its scan is 50% faster
BravoStation.Instance.Knows(CtbKinds.All[0])
```

## For later steps
```csharp
PackingStation.Instance.Bags                // every CTB: Kind, Cargo, Day, Count, Load (kg), Filled, IsOpen
PackingStation.Instance.GetBag(2, CargoKind.Of("Food"), 5)        // an open Food 3U for day 5 on a free bench, or null
bag.Check(item)                             // Room.Yes, OtherKind, OtherDay, TooBig, Full, TooHeavy, ...
bag.Put(item); bag.Close();                 // the same steps, for a robot
```

## Checked, and not checked
Checked outside Unity: the scripts compile against Unity 2021 libraries (with stand-ins for UI, text and input), and they ran
together with the team's real `FirstPersonPickup` through picking, packing, taking out, closing, carrying, loading and opening.
All 338 items that belong in CTBs find room. Not checked: Play mode in Unity 6.
