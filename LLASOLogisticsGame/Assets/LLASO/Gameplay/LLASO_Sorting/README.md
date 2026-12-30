# LLASO_Sorting: teach Alpha to sort

Every supply stops under Alpha. The player says what it is until Alpha has learned it, then Alpha does it alone.

## Install
1. Drag `LLASO_Sorting_v6.unitypackage` into Unity's Project window and click **Import**. It also updates `LLASO_Orders` and
   `LLASO_Manifest` where they are.
2. Open **GameTest** and run **LLASO > Build Sorting Station**.
3. Save the scene, press Play, order something.

The menu can be run again at any time, and Ctrl+Z undoes it. It uses the Alpha that already stands at the belts. On the
computer it renames the unused button `[3] BUTTON ONE` to `SORT WITH ALPHA`. None of the team's scripts are changed.

## How it plays
- Look at Alpha and press **E**, or use **SORT WITH ALPHA** on the computer. Click an answer, or press 1 to 5. Esc or E closes.
- Four answers: the right group, two other groups and a silly one. **Damaged** is a separate, fifth button.
- Three right answers in a row teach Alpha that group. A wrong answer starts that group again, and the player picks again.
  Right on the second try moves the item on, but doesn't count.
- There are 9 lessons: the shop's 8 groups, and spotting damage. A damaged item stops Alpha even if it knows the group,
  until it has learned damage too.
- Every item has a chance of one in four to arrive damaged (`brokenChance` on the DeliveryManager). It is luck, so a truck can have none or many. The Console says how many. Pressing Damaged sends it back: the price is refunded, and it no longer counts as
- Alpha takes 2.8 seconds for an item it knows (`knownTakes` on the AlphaStation), before any upgrades.
- Alpha's research upgrades (faster, re-orders, knows all, orders parts, three at once, fixes damage) are in `AlphaUpgrades.cs` and `AlphaOrders.cs`. What they cost is in the hangar's `ResearchTree.cs`.
  ordered, so the tablet asks for a new one.
- The tablet only counts items as loaded after they went through Alpha. An item taken off the belt too early can be put
  back on the belt in front of Alpha.
- What Alpha has learned is saved with the game.

## Settings
| Where | What |
|---|---|
| `AlphaStation` on LLASO_Sorting | Right In A Row (3), scan time, answer time, reach |
| `DeliveryManager` on LLASO_Orders | Broken Chance (0.25 = one in four on average, 0 = never) |
| `SortingLessons.cs` | The silly answers |

## Good to know
Unity imports the Alpha model as one single mesh, without separate parts. `AlphaBody.cs` therefore has the places of the monitor
and the tunnel written down. If the model is ever changed, change them there. E works at the belts even without the robot.

## For later steps
```csharp
AlphaStation.Instance.Lessons.Find("Food").known      // has Alpha learned it?
item.damaged, item.inspected                          // on every SupplyItem
```
The dirt and the cracks (`DamageMarks`) go over whatever model an item has, so new item models need nothing extra.

## Checked, and not checked
Checked outside Unity: the scripts compile against Unity 2021 libraries (with stand-ins for UI, text and input), and they ran
through a simulated mission of 379 items with wrong answers and damaged items. No damaged item got through and nothing jammed.
Not checked: Play mode in Unity 6, and the shader that draws the cracks.
