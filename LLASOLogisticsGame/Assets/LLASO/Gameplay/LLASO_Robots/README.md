# LLASO_Robots: Delta learns to move the sorted carts

Delta watches the player push sorted carts. After three good ones in a row it does the job alone, the way the player does it.

## Install
1. Drag `LLASO_Save_v1.unitypackage` into Unity's Project window and click **Import**. It holds the newest version of all
   the gameplay packs too (Orders, Manifest, Sorting, Packing, Loading, Carts) and updates them where they are.
2. Open **GameTest** and press Play. There is no new menu. The Console says `Delta: cart lessons version 5 are running.`

One room script is updated as well: `OpenAreaDoor`, so that a robot can open the two warehouse doors. For the player they work
as before. `DeltaBotRemoteControl` is not changed, and Delta can still be steered from the computer.

## Working together (comes with LLASO_BetterRobots_v1)
- **Posts:** every robot leaves the hangar when the game starts and waits where its work is. It only goes back to charge, for a visit or for a break.
- **Ways:** a robot plans around the ways the others are driving. When two ways cross, the one without a load waits or steps aside.
- **Packed CTBs:** `CartRobot.Ctbs.cs`. Bob puts CTBs from the green rollers on Delta's back, up to two, and Delta slides them into a rack at the
  cargo container. Echo does the same with up to four. When both are busy or on a break, Bob puts them on the rack in his bay, and Echo brings that.
- **Lost:** a robot that finds no way at all for 40 seconds, or that is outside of the building, starts again at its station.
- **Saved games:** `RobotStates.cs`. A robot adds what only it knows with `RobotPower.keep` and `RobotPower.back`.

## Echo and the rolling racks (comes with LLASO_EchoRacks_v1)
`RackRobot.cs`. Echo watches the player bring racks into the container. After three good ones in a row it does the job alone: the rack
stands up on long legs, Echo drives under it and takes it on its back, two at most. At the container the rails pull the racks in.
The numbers to change are at the top of the script. Echo's model is the team's own, cut into body and plate (Resources/EchoParts).

## Echo does Delta's jobs too (comes with LLASO_EchoDelta_v1)
`RackRobot.Carts.cs`, `RackRobot.Ctbs.cs`, `CartRobot.Echo.cs`, `CtbRide.cs`. Echo also brings the sorted carts to packing (and Water and Gear to Bob's
bay), two at once on its back, and packed CTBs from the green rollers to the racks, four at once. Racks still come first.
- **Learning:** nothing new to teach. Echo copies what Delta has learned: which cart goes first, when, and where it is parked.
- **Who goes:** Delta takes its first choice, Echo takes the rest. While Delta is on a break, charges or is broken, Echo does it all. Only one of them goes to the rollers at a time.
- **Numbers:** at the top of the scripts.

| | Delta | Echo |
|---|---|---|
| Alone | 2.8 m/s | 2.1 m/s |
| With a cart, empty to full | 2.1 to 1.4 m/s | 1.6 to 1.05 m/s |
| With racks | | 1.9 m/s |
| Carts at once | 1 | 2 |
| CTBs at once | 2 | 4 |
| Racks at once | | 2 |

## Charlie, the support robot (comes with LLASO_Charlie_v1)
`SupportRobot.cs`. Charlie needs no lessons. It drives to where the others work and stands where it isn't in their way.
- **Faster:** every robot within 9 m works 1.5 times as fast (the purple ring on the floor). The frame of its sign turns green.
- **Power:** a robot under 30% gets some of Charlie's battery, up to 80%. Charlie keeps the last 30% and then charges.
- **Alarm:** when a robot breaks down, Charlie calls Bob and Foxtrot. Foxtrot drives to the rescue pad before the robot is there.
- **Diagnosis:** its camera finds out what is wrong and which spare part fixes it. A robot that was checked is repaired in half the time.
- **E on Charlie:** how every robot is doing. E again while the list is there: a break.
The numbers to change are at the top of the script. Other scripts ask `SupportRobot.Boost(place)` how fast to work there.

## Golf in the container (comes with LLASO_Golf_v1)
`GolfRobot.cs`. Golf watches the player roll racks in and lock them. After three good ones in a row it does that alone: it takes a rack
behind the door, pushes it to its place and locks it. It also locks racks that were left unlocked, and brings a rack to another row
when an earlier day got stuck behind it, or when everything is loaded and one side is too heavy.
The numbers to change are at the top of the script. `GolfRig.cs` moves the arm. Its model is the team's own, cut at its joints
(Resources/GolfParts). The Golf that hangs outside is switched off in Play. It is powered by its rail, so it has no battery.

## Repair games (LLASO_RobotRepairs_v1)
Stand in front of a broken robot and press E, or click on it. Esc closes the screen, the robot stays broken. A robot you repair has a full battery and goes back to work.

| Robot | What is broken | Game |
|---|---|---|
| Delta | A wheel | Five nuts: hold Space, let go in the green. The green part gets smaller |
| Hotel | A cable | Turn the cables until both arms and the camera have power |
| Echo | The lift | Keep it level with A and D for 8 seconds |
| Charlie | The antenna | Lay your wave on the purple one, three times. The later ones move |
| Foxtrot | The oil hoses | Close the leaks with 1 to 9 or the mouse until the pressure is back |

`RepairGames.cs` has the games, with their numbers at the top of each one. `RepairStation.cs` is the screen. `Breakdowns.Risk` is the chance per second of work.

## Breakdowns and Foxtrot (comes with LLASO_BobRescue_v1)
Delta, Hotel, Echo and Charlie can break down, and Foxtrot brings them home. It can break down too. How it works is in the README of LLASO_Storage.

## New in version 5 (comes with LLASO_Save_v1)
- What Delta has learned survives stopping Play. A delivery truck that stands there when the game loads no longer counts as a wall of the building.

## New in version 4
- The WATER AND GEAR frame no longer flickers: it lies on top of the hall floor, which is 1 cm higher than the warehouse's.
- The frame moved to the free floor left of the walkway, across from the CARGO MODULE sign. It keeps away from other floor signs.

## New in version 3
- Water and Gear counts anywhere within 8 m of the sides of the cargo container. Before, the distance was measured from the
  container's middle, so a cart near its end didn't count, and nothing said so.
- A frame on the hall floor in front of the container shows where the Water and Gear cart goes.
- Delta says whether a spot counted: "That counts!" or "The Water and Gear cart belongs by the cargo container."

## New in version 2
- Delta no longer stands still for minutes between two steps. Finding a route now takes less than a second.
- The sign always says why Delta waits: "Looking for a way", "After you!", "Opening the door", "Something is in the way",
  "Filling up the carts", "Packing is full".

## Teaching
- Delta drives over from the hangar when the game starts, to watch. The sign above it counts: 1 of 3.
- **Good:** a cart that isn't empty is pushed to the packing area. Water and Gear belongs by the cargo container.
- **Mistake:** a cart is left anywhere else and the player walks off. Delta starts counting again.
- Water and Gear goes to a different place, so Delta asks to be shown that one once.

## What it copies, and what it doesn't
| It copies the player | It always does it safely, whatever it was shown |
|---|---|
| which cart goes first | stops for people, and goes around them if they stay |
| how full a cart is when it goes | never drives through walls, carts or other robots |
| where the cart is parked | opens the warehouse doors and waits until they are up |
| | stops at once at the red halt button in the office |

It keeps learning: when the player parks a cart somewhere new, Delta uses that place from then on.

## Working together
| Keyboard | What it does |
|---|---|
| E on the cart that Delta pushes | Take over from Delta. It lets go and makes room at the handle |
| E on Delta | Take a break, or back to work |

- Delta also fetches a cart that was left halfway.
- When a cart can't be parked, its sign says why ("Packing is full", "No room at the container").

## Numbers to play with
At the top of `Scripts/CartRobot.cs`: good ones in a row (3), speed (2.8 m/s alone, 2.1 with an empty cart, 1.4 with a full one),
distance that counts as the right place (6 m from a packing bench, 8 m from the sides of the container), time until it goes home (120 s).
In `Scripts/RobotDriver.cs`: the distance to people.

## For the next robots
`RobotMap` (floor plan measured from the colliders), `RoutePlanner`, `RobotDriver`, `RobotSign` and `RobotLesson` don't know
anything about carts. Hotel and Echo use them. What Delta has learned is saved by the LLASO_Save pack.

## Checked, and not checked
Checked outside Unity: the scripts compile against Unity 2021 libraries, together with the team's real Delta, door and halt button
scripts. They ran in a copy of the GameTest building made from its own colliders: Delta learned from three trips, moved all seven
packing carts and took Water and Gear to the container through both doors, without touching a wall, a cart or a robot. Halt, people
in the way, taking over, a break and steering from the computer were tested too. All earlier tests still pass.
Not checked: Play mode in Unity 6, and how it looks and feels there.
