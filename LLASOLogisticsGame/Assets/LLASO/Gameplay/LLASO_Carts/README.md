# LLASO_Carts: sorting carts and carrying heavy things

Alpha's belt sorts every supply into a cart of its own color. The player pushes a whole cart to the packing area, instead of
carrying the items one at a time. Heavy things now slow the player down and stay in front of them, see-through.

## Install
1. Drag `LLASO_Carts_v1.unitypackage` into Unity's Project window and click **Import**. It holds the newest `LLASO_Orders`,
   `LLASO_Manifest`, `LLASO_Sorting`, `LLASO_Packing` and `LLASO_Loading` too, and updates them where they are.
2. Open **GameTest** and press Play. There is no new menu: the carts appear by themselves as long as the sorting station is in the
   scene. The Console says `Carts: version 1 is running, with 8 sorting carts.`

None of the team's scripts are changed. While the game runs, the two short pickup tables at the end of Alpha's belt are hidden and
the belt gets longer. The scene file itself stays the same.

## The carts
| Red side | Blue side |
|---|---|
| Food, Clothing, Hygiene, Medical | Spacewalk, Maintenance, Science, Water and Gear |

- The colors and names are the same as those of the CTBs. A cart takes 150 kg, the big blue one 400 kg.
- Water and Gear holds everything that never goes in a CTB: water, gas tanks, spacesuits and cold lockers. It goes to the racks.
- Damaged supplies are still sent back by Alpha and never reach a cart.
- When a cart is full, Alpha waits and its screen says which cart. Once it is pushed away, a new empty one takes its place.
- An empty cart that is left behind folds away after the player has walked off.

| Keyboard | Controller | What it does |
|---|---|---|
| E at the green handle | right button | Takes hold of the cart. E again lets go |
| E on an item in the cart | right button | Takes it out |
| E at a cart, holding an item | right button | Puts it in, if it is the right color |

## Carrying
- From 4 kg on, everything heavier is slower: 5.0 m/s with empty hands, 3.1 with 23 kg, 2.0 with 54 kg, 1.2 from 136 kg.
- No running from 15 kg on, and lower jumps.
- CTBs and other big things are held in the arms, turned along with the player and see-through until they are put down.
- Pushing a cart is a bit slower than walking: 90% of the speed when empty, 50% when full.

## For later steps
A robot can use the same steps as the player: `CartStation.Instance.Carts`, `cart.Put(item, falls)`, `cart.Take(item)`,
`cart.Load`, `cart.Count`.

## Checked, and not checked
Checked outside Unity: the scripts compile against Unity 2021 libraries (with stand-ins for UI, text and input), and they ran
together with the team's real `FirstPersonPickup` through a whole mission: all 379 items sorted into the right carts, in 21 cart
trips. The packing, day list and container tests still pass. Not checked: Play mode in Unity 6.
