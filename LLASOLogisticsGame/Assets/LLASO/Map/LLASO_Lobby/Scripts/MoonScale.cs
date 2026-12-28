using TMPro;
using UnityEngine;

namespace LLASO.Lobby
{
    // Step on the plate: the left number is the weight on Earth, the right one the weight on the Moon.
    [DisallowMultipleComponent]
    public class MoonScale : MonoBehaviour
    {
        public TMP_Text earth, moon;
        [Tooltip("The player's mass in kilograms.")] public float playerKg = 70f;
        [Tooltip("Used for robots, which have no mass of their own in the project. In kilograms.")] public float robotKg = 250f;

        const float MoonGravity = 1.625f / 9.807f, PoundsPerKg = 2.2046f;
        float shown;

        void Update()
        {
            float kg = 0f;
            Vector3 s = transform.lossyScale;
            Collider[] on = Physics.OverlapBox(transform.TransformPoint(new Vector3(0f, 0.5f, 0.1f)), new Vector3(0.5f * s.x, 0.4f * s.y, 0.45f * s.z),
                                               transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            foreach (Collider c in on)
            {
                CharacterController cc = c.GetComponentInParent<CharacterController>();
                if (cc != null) kg = Mathf.Max(kg, cc.name == "Player" ? playerKg : robotKg);
                else if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) kg = Mathf.Max(kg, c.attachedRigidbody.mass);
            }
            shown = Mathf.MoveTowards(shown, kg, Time.deltaTime * Mathf.Max(60f, Mathf.Abs(kg - shown) * 4f));
            Set(earth, shown * PoundsPerKg);
            Set(moon, shown * PoundsPerKg * MoonGravity);
        }

        static void Set(TMP_Text t, float pounds)
        {
            if (t == null) return;
            string s = Mathf.RoundToInt(pounds) + "<size=55%>\nlb</size>";
            if (t.text != s) t.text = s;
        }
    }
}
