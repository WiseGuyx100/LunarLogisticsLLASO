using UnityEngine;

namespace LLASO.Loading
{
    // One place in a rack: a locker, or a whole open bay.
    public class RackCell
    {
        public Vector3 min, size;               // its lowest left back corner and the room inside, in the rack's own space
        public int bay;                         // 0 = the lowest
        public bool door;

        public Vector3 Middle { get { return min + size * 0.5f; } }
    }

    // The kinds of rolling racks, after the racks that NASA uses on the space station. All of them have the same frame on wheels,
    // so every one fits on the rails, on Echo and under Bob. Only the inside is different.
    //
    // Where the sizes come from:
    //   The frame    the International Standard Payload Rack: 1.05 x 0.86 x 2.0 m, 700 kg of cargo. Ours is 1.80 m high, because the
    //                container's door is 1.9 m high.
    //   The lockers  the shuttle's middeck locker, 20.3 x 10.8 in (0.516 x 0.274 m) outside. It comes as a single, a double (twice as
    //                high) and a quad (twice as wide too). One bay is exactly one quad. Ours are deeper, 0.85 m, to hold two CTBs behind each other.
    //   The room     NASA counts a stowage rack as 18 to 22 CTBs of size 1U (SSP 50621). Ours holds 24.
    public class RackKind
    {
        public string name;                     // on its sides and on the screen
        public bool folds;                      // the shelf in the middle folds away for a spacesuit
        public bool power;                      // sockets for the cold lockers
        public Color32 accent;                  // its handles and stripe
        public RackCell[] cells;

        // The numbers are in saved games: only add new kinds at the end. 0 was the only one until December 29, 2026.
        public const int Platform = 0, Stowage = 1, Express = 2, Wide = 3;
        public static readonly RackKind[] All =
        {
            // The Resupply Stowage Platform: open, with the cargo strapped in place. For spacesuits, tanks and the biggest bags.
            new RackKind { name = "STOWAGE PLATFORM", folds = true, accent = new Color32(255, 120, 20, 255), cells = Bays(Open, Open, Open) },
            // The Resupply Stowage Rack, with lockers of several sizes. The heavy, wide one is at the bottom.
            new RackKind { name = "STOWAGE RACK", accent = new Color32(141, 58, 219, 255), cells = Bays(Quad, Doubles, Singles) },
            // The EXPRESS rack: eight single lockers, and power. Where ours has the open bay, the real one has two drawers.
            new RackKind { name = "EXPRESS RACK", power = true, accent = new Color32(27, 81, 223, 255), cells = Bays(Open, Singles, Singles) },
            // A stowage rack with only quad lockers, for the big bags.
            new RackKind { name = "WIDE STOWAGE RACK", accent = new Color32(10, 214, 0, 255), cells = Bays(Quad, Quad, Quad) },
        };

        public static int Known(int kind) { return kind >= 0 && kind < All.Length ? kind : Platform; }
        public static RackKind Of(int kind) { return All[kind >= 0 && kind < All.Length ? kind : Platform]; }

        // The order in which new racks get their kind, so that the container ends up with some of each.
        public static readonly int[] Order = { Stowage, Wide, Express, Platform };

        public const float Wall = 0.02f;                                // between two lockers
        const int Open = 0, Quad = 1, Doubles = 2, Singles = 4;

        static RackCell[] Bays(params int[] bays)
        {
            var all = new System.Collections.Generic.List<RackCell>();
            Vector3 room = CargoRack.Shelf;
            for (int bay = 0; bay < bays.Length; bay++)
            {
                int across = bays[bay] >= Doubles ? 2 : 1, high = bays[bay] == Singles ? 2 : 1;
                Vector3 size = new Vector3((room.x - Wall * (across - 1)) / across, (room.y - Wall * (high - 1)) / high, room.z);
                for (int y = 0; y < high; y++)
                    for (int x = 0; x < across; x++)
                        all.Add(new RackCell
                        {
                            min = new Vector3(-room.x * 0.5f + x * (size.x + Wall), CargoRack.FloorOf(bay) + y * (size.y + Wall), -room.z * 0.5f),
                            size = size, bay = bay, door = bays[bay] != Open,
                        });
            }
            return all.ToArray();
        }
    }
}
