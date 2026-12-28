using System.Collections;
using UnityEngine;

namespace LLASO.Orders
{
    // The look of one delivery truck: fades in and out, rolls its rear door up and slides its ramp out.
    // Origin: on the ground in the middle of the rear end. Forward (+Z) points into the dock.
    public class DeliveryTruck : MonoBehaviour
    {
        public const float BedHeight = 1.27f, BedLength = 15.5f, RampLength = 1.17f, RampEnd = 0.79f;   // the same as in tools/build_orders.py

        public Transform door;          // rolls up by shrinking towards its top edge
        public Transform ramp;          // slides out by growing from the truck's edge
        public float fadeSeconds = 1.5f;
        public float openSeconds = 1.2f;

        [Header("Same order: normal materials, and their see-through copies")]
        public Material[] solid;
        public Material[] faded;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        Renderer[] parts;
        MaterialPropertyBlock block;

        void Awake()
        {
            parts = GetComponentsInChildren<Renderer>(true);
            block = new MaterialPropertyBlock();
            SetOpen(0f);
            SetFade(0f);
        }

        public IEnumerator Appear() { return Over(fadeSeconds, SetFade, false); }
        public IEnumerator Vanish() { return Over(fadeSeconds, SetFade, true); }
        public IEnumerator Open() { return Over(openSeconds, SetOpen, false); }
        public IEnumerator Close() { return Over(openSeconds, SetOpen, true); }

        IEnumerator Over(float seconds, System.Action<float> set, bool backwards)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                set(backwards ? 1f - k : k);
                yield return null;
            }
            set(backwards ? 0f : 1f);
        }

        void SetOpen(float k)
        {
            if (door != null) door.localScale = new Vector3(1f, Mathf.Lerp(1f, 0.08f, k), 1f);
            if (ramp == null) return;
            ramp.gameObject.SetActive(k > 0.01f);
            ramp.localScale = new Vector3(1f, 1f, Mathf.Max(k, 0.01f));
        }

        // The see-through materials are only used while fading, so a parked truck looks and costs the same as any other prop.
        void SetFade(float alpha)
        {
            bool done = alpha >= 1f;
            foreach (Renderer r in parts)
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = Swap(mats[i], done);
                r.sharedMaterials = mats;
                r.enabled = alpha > 0f;
                block.SetColor(BaseColor, new Color(1f, 1f, 1f, alpha));
                r.SetPropertyBlock(done ? null : block);
            }
        }

        Material Swap(Material m, bool toSolid)
        {
            Material[] from = toSolid ? faded : solid, to = toSolid ? solid : faded;
            int i = System.Array.IndexOf(from, m);
            return i >= 0 && i < to.Length ? to[i] : m;
        }
    }
}
