# LLASO Town

A town around the whole facility, so windows, the lobby doors and the truck yard look out on streets instead of the baseplate.
Outside only: none of the buildings can be entered.

## Install
1. Copy the whole `LLASO_Town` folder into `Assets` and let Unity import it. If an older version is there, delete that folder first.
2. Open GameTest and choose **LLASO > Build Town**.
3. Save the scene. Ctrl+Z undoes it. Building again replaces the old town.

The town lines itself up with `LLASO_Facility`. It doesn't change the facility, the warehouse, the terrain or anything else in the scene.
It fits the normal facility file, not the mirrored one.

**LLASO > Town Tools > Show Or Hide The Town** switches it off while you work inside, and on again.

## What's around you
| Side | What's there |
|---|---|
| South (lobby, offices, gallery) | Home Depot, TJ Maxx, The Artist Store, Crater Diner, Comet Gas |
| West (truck gate) | The Backrooms at the end of the truck road, with seven small shops beside it |
| North | Homes, a side street, apartments, towers, Ferris wheel |
| East | Rocket garden, launch pad, homes |
| Next to the building | Fenced forecourt with a moon fountain, staff parking, pond, court, playground, fuel tanks |
| Behind all of it | Wooded hills that close the horizon on every side |

When you press Play, cars and people go round the streets, the Ferris wheel turns and the ducks drift. The lights in the Backrooms can't be trusted.
One of the joggers is Rusty Vale, an original battle-royale style hero with a folded glider on his back.

## Where the player can go
The lobby doors open onto the forecourt, which has solid ground. Invisible walls along its fence keep the player there.
Buildings and streets further out have no colliders, because nobody should get that far.

## Settings
- Traffic: `LLASO_Town/Traffic`, **Speed** (0 stops everybody).
- Backrooms: `LLASO_Town/Shops/TheBackrooms`, **Backrooms Lights**. Untick it to keep the lights steady.
- Too heavy for a slow computer? Switch off `Traffic` or `ParkedCars` inside `LLASO_Town`. Keep `Ground` and `Trees`, because they hide the baseplate.
- Trees, street furniture and parked cars are joined into large pieces (`Trees_00` and so on) to keep the scene fast. To move a single one, change `tools/build_town.py`.

## Changing the town
Edit `tools/build_town.py` (positions), `shops.py` or `street.py` (models) and run `build_town.py`. It needs Python with Pillow and numpy.
`check_town.py` looks for flickering faces, things standing in each other and things in the road.
`views.py` draws the view from every window and counts how much baseplate shows.

One small easter egg is hidden in the forecourt.
