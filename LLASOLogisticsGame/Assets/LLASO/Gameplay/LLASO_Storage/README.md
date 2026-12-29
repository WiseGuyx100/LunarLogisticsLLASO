# Red storage and Bob the crane (version 1, 2026-12-28)

Storage between inspection and packing. It helps when carts pile up. Nobody has to use it: without it everything works as before.

## Install
1. Save your scene and stop Play. Drag `LLASO_Storage_v1.unitypackage` into Unity and press Import.
2. Press Play. There is nothing to build: the storage starts with the carts.
3. In the Scene view: LLASO > Transform to Play Mode shows Bob's control post, his sign and the green places for carts. The post can be dragged somewhere else.

If the Console says that `BobParts` is missing, import the whole package again.

## Bob
His control post stands at the end of the red racks, on the side of the loading zone.

| Key | What it does |
|---|---|
| E at the post | drive Bob |
| W A S D, mouse | move the hook, look around |
| E | take the cart below, or put it down. Green frame: it fits here |
| R | turn the hanging cart |
| B | send him on a break, or back to work (when he knows his job) |
| Q | leave |

- There are 9 places for carts, on top of the three racks next to the hall.
- He takes every sorted cart except the Water and Gear cart, which is too big. When a cart leaves the belt, an empty one of the same kind rolls up, as always.
- After 3 carts in the storage (the same cart again doesn't count) he has learned it and works alone:
  - A cart that has nothing for the day that is being packed goes up on a rack. He uses the rack where you put that kind.
  - When packing needs something from it, or has nothing left to do, he puts it down close to the benches.
  - Delta leaves those carts to him and brings the others as before. Delta or Hotel finish the way to the bench.
- He never comes down on a person. He waits above and his sign says "Step aside, please". The halt button in the office stops him too.

## Red shelves
- The two lower shelves of all six racks are for single supplies: 36 places, up to 24 things each. E puts down what you hold, E on a thing takes it out.
- Only supplies that Alpha has checked, and nothing damaged.
- The robots don't take anything from these shelves. They are yours, to sort the way you like.

## Saved game
Carts on the racks, supplies on the shelves and what Bob has learned are saved. The SAVED GAME screen has a line for Bob. Old saved games still load.

## Bob's model
It is the team's own model. It was one piece, so it is cut at its joints to let it move: every triangle and texture is the same. During Play the model in the scene is hidden and the moving one takes its place. Nothing in the scene or in Bob's folder is changed. A new Bob model needs a new `BobParts.bytes` (tools_test/storage/bobparts.py in the sources).

## Numbers to change
At the top of `BobCrane.cs`: how many carts he needs to learn, how fast he is, how long he waits. `Most` in `StoreShelf.cs`: things in one place.

## Changed files of other packs
CartStation, CartRobot, PackRobot, SaveData, GameSave, SaveScreen.
