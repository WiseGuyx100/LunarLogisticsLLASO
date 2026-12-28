# LLASO Tidy Project, version 1

Sorts the Assets folder. It shows the whole plan first, and it can put everything back.

## Use
1. Let your team push their work to GitHub, then pull it.
2. Import the package and open LLASO > Tidy Project.
3. Open the groups to see what goes where. Untick anything that should stay.
4. Click Tidy. Unity compiles the scripts again afterwards.
5. Open GameTest, check that it looks right, and press Play once.
6. Push right away, and ask everyone to pull before they go on.

Something wrong? LLASO > Tidy Project > Undo Last Tidy puts everything back. The undo list is only on the computer that did the tidying.

## Where things go
- LLASO/Gameplay: our gameplay packs (carts, sorting, packing, loading, robots, orders, manifest, save, play mode look)
- LLASO/Map: our rooms and buildings
- Robots: one folder per robot, by its name
- Vehicles, Environment, Asset Packs, Materials, Scenes, Settings: what the names say
- LLASO_Downloads/Extras: downloads that were lying loose in Assets
- Leftovers: things that nothing in the project uses. They are only moved, never deleted.

## What stays
- LLASO_MainFacility_v7 and CargoBoxes, in Prefabs
- The moon folders (LunarOutpost, Lunar Logistics Earth Map, PixelPackers...), Resources and TextMesh Pro
- Anything that a script looks for at exactly its old place. The window says so.

## Good to know
- "Not used" means that no scene, prefab, material or Resources file outside the downloads needs it.
- Only empty folders are removed.
- Unity packages that update existing files still find them after the tidy, because Unity goes by each file's ID.
