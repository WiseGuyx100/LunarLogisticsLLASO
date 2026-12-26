# LLASO_Save: the game remembers

Stop Play, close Unity, come back tomorrow: the robots still know their jobs and the mission is where you left it.

## Install
1. Drag `LLASO_Save_v1.unitypackage` into Unity's Project window and click **Import**. It holds the newest version of all the
   gameplay packs too (Orders, Manifest, Sorting, Packing, Loading, Carts, Robots) and updates them where they are.
   `ComputerScreen` is not in it, so the login pack stays as it is.
2. Open **GameTest** and press Play. There is no menu to run and nothing to add to the scene.

## What it remembers
- **Robots:** what Alpha has learned, Delta's lesson, and the player's habits that Delta copies.
- **Mission:** funds, orders and trucks on their way, items on the belts and in storage, damaged items, the carts, the CTBs and
  what is in them, the racks and the container.

It saves by itself every 15 seconds when something changed, and when Play stops. It loads by itself at the start.
Where the player stands is not saved.

## Starting again
Click **SAVED GAME** on the office computer's desktop. (It takes the last button that had no job, `[4] BUTTON ONE`.)

| Button | What it does |
|---|---|
| New mission | An empty mission. The robots keep their training |
| Start all over | An empty mission, and the robots forget everything |

Both ask for a second click. The same two are in Unity's menu under **LLASO > Saved Game**.

## Good to know
- The save is a file on each computer. It isn't shared with teammates and doesn't go into the repo.
  **LLASO > Saved Game > Show the Save File** opens its folder.
- The save before the last one is kept as `.older`, and is used when the newest can't be read. The game before a new game is
  kept as `.before-new-game`. To go back to it, stop Play and rename it to `LLASO_Save.json`.

## For the next robots
A robot that learns adds its own part to `Training` in `SaveData.cs`, and one line each to save and load it in `GameSave.cs`.

## Checked, and not checked
Checked outside Unity: the scripts compile against Unity 2021 libraries. In a stand-in for the engine a game in full swing was
saved, closed and loaded again with eight different random games: everything was the same, nothing lost or doubled. A damaged
save file, both ways to start again and Delta carrying on after loading were tested as well. All earlier tests still pass.
Not checked: Play mode in Unity 6, and how the screen looks there.
