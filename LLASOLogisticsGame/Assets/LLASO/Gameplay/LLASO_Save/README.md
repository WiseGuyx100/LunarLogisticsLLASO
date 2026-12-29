# LLASO_Save: the game remembers

Stop Play, close Unity, come back tomorrow: the robots still know their jobs and the mission is where you left it.

## Install
1. Stop Play. Drag `LLASO_SafeSave_v1.unitypackage` into Unity's Project window and click **Import**. It updates the scripts where they are.
2. Open **GameTest** and press Play. There is no menu to run and nothing to add to the scene. Your saved game stays.

## What it remembers
- **Robots:** what Alpha, Delta, Hotel, Echo and Bob have learned, and the player's habits that they copy.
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
- There is always more than one save, and the newest one that really loads is used:

| File | What it is |
|---|---|
| `LLASO_Save.json` | the newest one |
| `LLASO_Save.json.new` | a save that is being written |
| `LLASO_Save.json.older` | the one before the newest |
| `LLASO_Save.json.last-play` | the game as it was when the last Play started |
| `LLASO_Save.json.broken-<date>` | a copy of a save that couldn't be loaded, kept for repairs |
| `LLASO_Save.json.before-new-game` | the game before a new game |

- To go back to one of them, stop Play and rename it to `LLASO_Save.json`.
- When something can't be saved, the game says so on the screen, saves everything else, and keeps trying.
- An empty CTB that Hotel had just put on a bench isn't saved. Hotel gets a new one. (It used to block the bench for good.)
- A supply that fell through the floor is back on the warehouse floor at the next Play.
- When another scene is loaded in the middle of the game, up to 15 seconds can be missing. Call `GameSave.Instance.SaveNow()` before it.

## For the next robots
A robot that learns calls `GameSave.Also(name, save, load)` when it starts, like Echo in `RackRobot.cs`. Nothing in this pack has to change for it.

## Checked, and not checked
Checked outside Unity, in a stand-in for the engine: 64 random games saved, closed and loaded again, 26 games that were saved and
loaded at random moments while the robots worked, and 16 accidents such as a cut off, empty or locked file.
Not checked: Play mode in Unity 6.
