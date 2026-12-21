using System.Collections.Generic;
using UnityEngine;

namespace LLASO.Exterior
{
    // Remembers which scene trees LLASO > Exterior Tools > Hide Trees On The Truck Road switched off,
    // so Show Hidden Trees can bring exactly those back. Lives on the LLASO_Exterior root.
    public class ExteriorHiddenTrees : MonoBehaviour
    {
        public List<GameObject> hidden = new List<GameObject>();
    }
}
