using UnityEngine;

namespace LLASO.Packing
{
    // One size of cargo transfer bag. Change a number here and the game follows.
    public class CtbKind
    {
        public string name;             // on the screen
        public string container;        // the name the item catalog uses
        public Vector3 size;            // width, height, depth in metres
        public float limit;             // kg of cargo
        public float empty;             // kg of the bag itself
        public string model;            // the team's box with this size (Prefabs/CargoBoxes), for the closed bag

        public int Units { get { int n; return int.TryParse(name.TrimEnd('U'), out n) ? n : 1; } }       // how many of the 1U it counts for
        public float Volume { get { return size.x * size.y * size.z; } }
    }

    public static class CtbKinds
    {
        // Sizes: the team's CTB table (RackBuilder). Limits and empty weights: the "Bags" sheet of LLASO_Item_Manifest.xlsx,
        // which has them from NASA (26.81 kg per 1U; 4U and 6U use the limits of the M02 and M01 bags).
        public static readonly CtbKind[] All =
        {
            new CtbKind { name = "1U", container = "1.0 CTB", size = new Vector3(0.502f, 0.248f, 0.425f), limit = 26.8f,  empty = 0.83f, model = "CREW-02" },
            new CtbKind { name = "2U", container = "2.0 CTB", size = new Vector3(0.502f, 0.502f, 0.425f), limit = 53.6f,  empty = 1.66f, model = "CREW-01" },
            new CtbKind { name = "3U", container = "3.0 CTB", size = new Vector3(0.749f, 0.502f, 0.425f), limit = 80.4f,  empty = 2.49f, model = "FOOD-01" },
            new CtbKind { name = "4U", container = "4.0 CTB", size = new Vector3(0.897f, 0.533f, 0.508f), limit = 90.8f,  empty = 3.32f, model = "EVA-02" },
            new CtbKind { name = "6U", container = "6.0 CTB", size = new Vector3(0.897f, 0.533f, 0.819f), limit = 136.1f, empty = 4.98f, model = "CTB_6U" },
        };
    }
}
