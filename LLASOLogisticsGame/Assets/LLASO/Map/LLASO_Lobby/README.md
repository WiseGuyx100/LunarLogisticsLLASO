# LLASO Lobby, Mission Gallery, Hallway and Elevator

Decorates the two rooms below the office (Entrance & Lobby and the empty "IDK" room, which is now the Mission Gallery) and the
floor 2 hallway, and replaces the elevator that never worked with one the player and the robots can ride.

## Install
1. Copy the whole `LLASO_Lobby` folder into `Assets` and let Unity import it.
2. Open GameTest and choose **LLASO > Build Lobby, Gallery And Hallway**.
3. Save the scene. Ctrl+Z undoes the build.

## Elevator
- In front of the doors: they open by themselves. If the cab is on the other floor, **E** calls it.
- Inside: **E** rides to the other floor. The same keys work while you drive a robot.
- Fits Delta, Charlie, Echo and Hotel at their GameTest sizes. Foxtrot (2.5 x 5.7 m) can't fit.
- For robot scripts: `RobotElevator.Call(floor)`, `SendTo(floor)`, `IsOpenAt(floor)`, `IsMoving`, `Arrived` (floors are 1 and 2).

### Why the old one didn't work
Unity imports the facility as one single mesh, so the car and doors that `LLASO_Elevator.cs` looks for don't exist as objects
and can't move. The old car was also only 1.4 m wide, too small for every robot.

The builder saves a copy of the facility mesh without the old elevator (in `Generated`) and shows it instead.
**The facility file isn't changed**, and the original object stays in the scene with its renderer and collider switched off.
**LLASO > Lobby Tools > Switch Between New And Old Elevator** goes back and forth.
If the facility model itself is ever changed, build again so the copy is up to date.

## Other working parts
Sliding entrance doors, lobby TV, theater film, moon scale (`MoonScale`, player and robot mass are adjustable), turning moon and Earth.

## Changing the layout
Edit `tools/build_lobby.py` and run it (Python with Pillow, numpy, scipy, matplotlib). It checks for overlaps and flicker and
drives Delta, Charlie, Echo and Hotel to every room before it finishes. `layout_preview.png` shows both floors from above.
Echo is too wide for the last stretch of the hallway (data and server rooms), with or without the decorations.
