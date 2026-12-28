using UnityEngine;

namespace LLASO.Lobby
{
    // Sits on the facility copy that has no old elevator in it, and remembers which original it stands in for.
    // The original facility model stays in the scene, unchanged: only its renderer and collider are switched off.
    [DisallowMultipleComponent]
    public class FacilityCutaway : MonoBehaviour
    {
        public MeshRenderer original;
        public Collider[] originalColliders = new Collider[0];

        public void ShowCopy(bool copy)
        {
            if (original != null) original.enabled = !copy;
            foreach (Collider c in originalColliders) if (c != null) c.enabled = !copy;
            gameObject.SetActive(copy);
        }
    }
}
