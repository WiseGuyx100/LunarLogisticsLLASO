# LLASO Finish v1 (December 30, 2026)

The game can be won, and it keeps the time.

## Install
1. Stop Play. Drag `LLASO_Finish_v1.unitypackage` into Unity's Project window and click **Import**. It is made for the project as of the commit "Empty Racks can be Loaded now".
2. Open **GameTest** and press Play. There is nothing to build, and saved games keep working.

## Winning
- Go through the big opening at the end of the main hall into the **Dispatch Bay**, to the purple sign-off kiosk. Press **E**, and **E** again to confirm.
- It only works when all 379 items of the manifest are in the container. Otherwise the kiosk says how many are missing.
- The lights at the launch door start to turn, then the win screen comes with the **final time**. "Keep playing", E, Enter or Esc closes it.
- A mission that was won stays won in the saved game, with its final time on the board in the bay. A new mission can be won again.

## The timer
- **Tablet:** on the home screen (key 2) next to the date, and at the top right of the manifest (M).
- **Office computer:** in the bar at the bottom, next to the clock.
- **Dispatch Bay:** on the big board.
- It runs while the game plays, and stops when the mission is won. It is saved with the mission and goes on after loading.
- **New mission** and **Start all over** set it back to 0:00:00.
- A game that was saved before this package has no time in it, so its timer starts at 0:00:00.

## For the team's scripts
`MissionFinish.Instance.Played` is the time in seconds, `MissionFinish.TimeText` the same as text, `MissionFinish.Instance.Won` tells if the mission is won, and `FinishTerminal.Submitted` is called at the moment of winning.

LLASO > Transform to Play Mode shows the kiosk and the board as they are at the start of a mission.

## Checked, and not checked
Checked outside Unity, in a stand-in for the engine with the game's own scripts: with all 379 items in the container it can be won, with one box taken out again it can't. Also the timer on every screen, saving, loading, a new mission, an older save, and the older tests for saving, loading, packing and carts.

Not checked: Unity 6 itself. Look at these first: the timer in the computer's bottom bar, and the mouse on the win screen.
