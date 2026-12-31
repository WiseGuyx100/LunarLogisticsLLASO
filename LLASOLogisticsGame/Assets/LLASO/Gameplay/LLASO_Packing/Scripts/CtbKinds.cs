using UnityEngine;

namespace LLASO.Packing
{
    // One size of cargo transfer bag. Change a number here and the game follows.
    public class CtbKind
    {
        public string name;             // on the screen
        public int id;                  // its number in saved games and in the list of models. Never change one, a new size gets the next number
        public string container;        // the name the item catalog uses
        public Vector3 size;            // width, height, depth in metres
        public float limit;             // kg of cargo
        public float empty;             // kg of the bag itself
        public string model;            // the team's box with this size (Prefabs/CargoBoxes), for the closed bag
        public string like;             // no box of its own: it borrows the model of this size and makes it fit

        public bool adaptive;           // it has a size of its own, and grows (CtbGrowth)

        public int Units { get { int n; if (adaptive) return Mathf.Max(1, Mathf.RoundToInt(Volume / CtbKinds.All[0].Volume)); return int.TryParse(name.TrimEnd('U'), out n) ? n : 1; } }       // how many of the 1U it counts for
        public float Volume { get { return size.x * size.y * size.z; } }
    }

    public static class CtbKinds
    {
        // Sizes: the team's CTB table (RackBuilder). Limits and empty weights: the "Bags" sheet of LLASO_Item_Manifest.xlsx,
        // which has them from NASA (26.81 kg per 1U; 4U and 6U use the limits of the M02 and M01 bags).
        // NASA HUNCH asks for 1U to 6U, but gives no measurements for them. 5U is our own: exactly halfway between 4U and 6U.
        public static readonly CtbKind[] All =
        {
            new CtbKind { name = "1U", id = 0, container = "1.0 CTB", size = new Vector3(0.502f, 0.248f, 0.425f), limit = 26.8f,  empty = 0.83f, model = "CREW-02" },
            new CtbKind { name = "2U", id = 1, container = "2.0 CTB", size = new Vector3(0.502f, 0.502f, 0.425f), limit = 53.6f,  empty = 1.66f, model = "CREW-01" },
            new CtbKind { name = "3U", id = 2, container = "3.0 CTB", size = new Vector3(0.749f, 0.502f, 0.425f), limit = 80.4f,  empty = 2.49f, model = "FOOD-01" },
            new CtbKind { name = "4U", id = 3, container = "4.0 CTB", size = new Vector3(0.897f, 0.533f, 0.508f), limit = 90.8f,  empty = 3.32f, model = "EVA-02" },
            new CtbKind { name = "5U", id = 5, container = "5.0 CTB", size = new Vector3(0.897f, 0.533f, 0.664f), limit = 113.4f, empty = 4.15f, like = "6U" },
            new CtbKind { name = "6U", id = 4, container = "6.0 CTB", size = new Vector3(0.897f, 0.533f, 0.819f), limit = 136.1f, empty = 4.98f, model = "CTB_6U" },
        };

        // Bravo's upgrade "Powering Imagination": it starts as a 1U, and grows as far as it has to. Every one has its own copy of this.
        public const int AdaptiveId = 6;
        public static CtbKind NewAdaptive()
        {
            CtbKind one = All[0];
            return new CtbKind { name = "Adaptive", id = AdaptiveId, container = "Adaptive CTB", size = one.size, limit = float.PositiveInfinity, empty = one.empty, adaptive = true };
        }

        // The number of a card on the CTB screen. The one after the last size is Adaptive.
        public static CtbKind At(int card) { return card >= All.Length ? NewAdaptive() : All[card]; }

        // The normal size that is most like it, for what Bravo learns.
        public static CtbKind Like(CtbKind kind)
        {
            if (!kind.adaptive) return kind;
            return System.Array.Find(All, k => k.Units == Mathf.Min(kind.Units, 6)) ?? All[All.Length - 1];
        }

        // null for a number that this version doesn't know
        public static CtbKind ById(int id) { return id == AdaptiveId ? NewAdaptive() : System.Array.Find(All, k => k.id == id); }
        public static CtbKind Named(string name) { return System.Array.Find(All, k => k.name == name); }
    }
}
