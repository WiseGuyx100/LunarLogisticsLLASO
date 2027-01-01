# Bob, robot batteries and rescues, and the small storage (version 4, 2026-12-29)

Bob lifts what people can't: spacesuits, and CTBs of more than 90 kg. He puts them on a rolling rack, and you roll that rack to the
container. When a robot breaks down, he lifts it onto the rescue pad, and Foxtrot brings it
to the repair dock. Every robot that drives has its own battery and its own charging station in the hangar.

## Install
1. Save your scene and stop Play. Drag `LLASO_RobotPower_v1.unitypackage` into Unity and press Import. It has everything of
   LLASO_HeavyBob_v1 and LLASO_BobRescue_v1 in it too, so it doesn't matter whether you imported those.
2. Open the game's scene and run **LLASO > Update Warehouse Floor** once. It makes the storage and the cold store smaller and
   gives Bob a bay. Save the scene. If you did this for one of those two already, skip it.
3. Press Play.

Without step 2 the game tells you to do it, and Bob stays asleep. Ctrl+Z takes step 2 back.
In the Scene view, LLASO > Transform to Play Mode shows Bob's post, his rack and the place for the Water and Gear cart. All three can be dragged.

## Too heavy for a person
- A person carries up to 90 kg: water, cold lockers, gas tanks and most CTBs. Over that nobody can lift it any more. That is every spacesuit (177 kg), and a 4U or 6U CTB with a lot in it.
- E on a heavy thing on the floor: shove it along the floor, slowly.
- E on a heavy closed CTB on a packing bench: it slides onto the belt.

## Bob
You can drive him from two places: his control post, between his bay and the red racks, and the office computer (robot screen, BOB).

| Key | What it does |
|---|---|
| E at the post | drive Bob |
| W A S D, mouse | move the hook, look around |
| Shift | twice as fast |
| Mouse wheel | camera closer or farther |
| F | he flies there by himself: to the next thing to lift, or with a load to the rack or the rescue pad |
| E | lift what is under the hook, put it on the rack, or put it down |
| R | turn what hangs from him |
| B | send him on a break, or back to work (when he knows his job) |
| Q or 0 | leave |

- Purple squares show everything he can lift, and a green line shows where his hook is. The line at the top says what is left to lift and what is on his rack.
- He takes things out of the Water and Gear cart, heavy CTBs from the green rollers behind packing, and anything loose on the floor under him.
- After 3 different things on the rack he has learned it and works alone. He empties the Water and Gear cart in his bay, fetches heavy CTBs, and picks up heavy things that lie around.
- Delta brings the Water and Gear cart to Bob's bay now. If Delta learned the old place at the container, it uses the bay instead.
- Bob never comes down on somebody. He waits above, and his sign says "Step aside, please". The halt button stops him too.

## Batteries
- Delta, Hotel, Foxtrot, Echo and Charlie each have their own battery. The strip at the bottom of a robot's sign shows it, red when it is low.
- It lasts about 3.5 minutes of work, and four times as long when the robot only stands there.
- When it is low, the robot finishes what it is doing first. Then it drives to its own charging station in the hangar, is full again after less than two seconds, and goes back to work.
- While you steer a robot you see its battery at the bottom of the screen. Park it on its station to charge it. An empty battery never stops you.
- Charlie lends power to robots that run low, so they don't have to drive home. See the README of LLASO_Robots.
- Bob hangs on the building's power and needs no battery.
- To see it without waiting: in Play, use **LLASO > Run the Robots' Batteries Down (test)**.

## Rescue
- The emptier a robot's battery, the more likely it breaks down while it works. With a full battery it never happens. A robot that works from full until it has to charge breaks down about one time in four. Only one robot is broken at a time.
- Delta, Hotel, Echo, Charlie and Foxtrot can break down. Bob, Alpha, Bravo and Golf have no battery, so they can't. A broken robot smokes, its sign says "Broken down", and it does no work at all.
- **You can repair it yourself:** stand in front of it and press E or click on it. Every robot has its own repair game, see the README of LLASO_Robots.
- Or the other robots do it. Where Bob reaches it, he lifts it to the rescue pad. Everywhere else Foxtrot takes it off the floor by itself. Nobody comes to take it while you are repairing it.
- Foxtrot can't carry itself: it waits 25 seconds for you, then it limps home and is repaired there.
- Drive Bob over it and press E to lift it. Over the rescue pad, press E again.
- Foxtrot drives over from the hangar, takes it from the pad and brings it to the repair dock in the hangar. There it is repaired in 6 seconds, gets a full battery and goes back to work.
  When the way to the dock is blocked, it is repaired in its own bay.
- After 2 rescues Bob knows how to do it and rescues robots by himself.
- Foxtrot does its part alone from the start. If the way is blocked, it tries five times, and then the robot is repaired in the warehouse.
- To see it without waiting: in Play, use **LLASO > Break Down a Robot (test)**. The robot has to know its job already. A robot that pushes a cart breaks down as soon as it has let go of it.
  **LLASO > Break One Down (test)** breaks the robot you pick, to try its repair game.
- A robot that is broken can't be steered from the computer.

## The rolling rack
- E on Bob's rack: roll it. E again: let go. A full rack is slow.
- Next to the loading ramp it rolls onto the rails by itself. From there it goes into the container the way it did before. R takes a rack off the rails again.
- As soon as his rack is gone, Bob gets an empty one.
- A spacesuit needs the two lowest shelves of an empty rack, so load it first.

## Red shelves
Three racks are left. The lower two shelves are for single checked supplies by hand: 18 places. The robots don't use them.

## Saved game
Racks, shelves, and what Bob has learned are saved. Something that hangs from him is saved on the floor. After loading, a broken robot is repaired and stands at its place, and every battery is full. Saved games from before still load:
carts that stood on the racks come back on the floor, supplies from the removed racks move to the others, and Bob has to learn his new job.

## The models of Bob and Foxtrot
They are the team's own models, cut at the joints so they can move. Nothing in their folders is changed. In the scene Foxtrot's model
stands 3 m in front of its own center. In Play the center is moved under it, so it turns on the spot. It looks the same.

## Numbers to change
`Limit` in `TooHeavy.cs`: what a person can lift. At the top of `BobCrane.cs`: how many lifts he needs to learn, and how fast he is.
At the top of `RobotPower.cs`: how long a battery lasts, and how long charging takes. At the top of `Breakdowns.cs`: how often a robot breaks down, and how long the repair takes. At the top of `RescueRobot.cs`: how fast Foxtrot is.
