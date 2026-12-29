# LLASO_Orders: shop, delivery trucks and moving belts

## Install
1. Put the whole `LLASO_Orders` folder inside `Assets` (keep its name).
2. Open **GameTest**. `LLASO_Warehouse_Playable` has to be in the scene and switched on.
3. Run **LLASO > Build Shop Deliveries**, save the scene, press Play.

**Updating from an earlier version:** close Unity, copy the new `LLASO_Orders` folder over the old one in File Explorer and
choose *Replace the files*. Then open GameTest and run the menu again. Don't delete the old folder first: Unity would lose
the link between the scene and the scripts.

The menu can be run again at any time. Ctrl+Z undoes it. None of the team's files are changed: on the computer, the
`ShopApp` component is swapped for `SupplyShop`, which uses the same screen.

## What happens
- **Shop:** 8 groups, then the items in each group (116 in total). + and - fill one truck, up to 20 items.
  The panel shows the price, how many the mission needs and how many were ordered so far.
- **Picture and description:** click an item to see its model turn, what it is and why NASA needs it. The picture uses the
  same model as the delivered item, so better models show up by themselves. The texts are in
  `Resources/SupplyDescriptions.txt`.
- **Computer:** while it is in use, the other tools (manifest, scanner, tablet, chat, pickup) don't react to keys, its
  screen is on top of the hidden HUD panels, and the covered world behind it isn't drawn. `ComputerFocus` does this by
  itself when the game starts.
- **+ and -** react when pressed and keep counting while held.
- **Truck:** fades in at a free dock, rolls its door up, slides out a ramp, unloads, closes and fades away once
  everything is on the belt. If all four docks are busy, up to 4 more orders wait their turn.
- **Belts:** items queue up, take turns where belts join, go through Alpha and split to the red or the cold pickup.
- **Pickups:** items stay where they arrive until somebody takes them. If nobody does, the queue backs up along the belts
  and the trucks wait. It carries on as soon as there is room.
- **Carrying:** E picks up any item on the belts, like the cargo boxes. The rest of the line moves up. An item that is
  put back on a belt rolls along with the others again.
- **Scanning:** Q shows an item's name, mass, zone and so on. T stores its place in the cargo hold and warns about the
  wrong zone. Their ids start with S- (S-FOOD-01), because the old inventory already uses FOOD-01 for something else.
- **Stored** on the status board counts the items lying on the warehouse racks.
- **Loose boxes** (CTBs, for example) that land on a belt are pushed along too.

## Better models
Drop them in `Resources/ItemModels`, named after the item: `FOOD-01.fbx` for one item, `FOOD.fbx` for all food.
That is all. They are fitted to the item's real size, and nothing else has to be set up. The ids are in
`Data/LunarItemCatalog.csv`. Leave `ItemModels_Placeholder` alone: it is the fallback.

## Settings
| Where | What |
|---|---|
| `SupplyShop` (on the computer) | Max Items Per Order (20), Budget, Use Budget |
| `DeliveryManager` (on LLASO_Orders) | Belt Speed, Gap Between Items, Max Waiting Orders |
| `Data/LunarItemCatalog.csv` | Price, Qty (needed), Group, Name, sizes. PriceBasis says where a price comes from. |

If you change a size in the catalog, keep items at most 0.6 m wide and 1.1 m long so they fit the belts.

## Prices
US dollars for the item itself, without the flight to the Moon. Everything the mission needs costs $62,553,430, and the
budget is set to $70,000,000. The `PriceBasis` column says what each price is:
- **Store price:** what the same kind of thing costs in a normal shop (food, clothes, tools).
- **Estimate:** space hardware nobody publishes a price for. A sensible guess, not a quote.
- **Published:** only the spacesuit, $20 million: the middle of the $15 to 25 million that a NASA engineer gave for
  building one more of the current suit.

The generator keeps them in `tools/prices.py`, with the sources.

## For the next step (robots)
```csharp
SupplyItem item = DeliveryManager.Instance.TakeFromPickup(false);   // false = red, true = cold; null = nothing there
```
The robot moves the item from there (its Rigidbody is kinematic). Once it lies on a rack it counts as Stored by itself.

Items now have the team's `ItemInfo`, so the AI helper sees them, and one that is carried into the container counts as a
box on the cargo screens. They are kept out of the daily manifest, so nothing is listed twice there.

## Checked, and not checked
Checked outside Unity: the code compiles against older Unity libraries, and the belt code ran through simulated orders
(up to 160 items over four trucks, with items taken off and put back at random) without a jam or items touching. Not checked: Play mode in Unity 6.
