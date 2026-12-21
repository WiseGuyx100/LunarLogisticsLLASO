using UnityEngine;

namespace LLASO.Office
{
    // Card reader beside the security door. Aim at it and press E to badge in (or out).
    // A small status light shows blue (idle), green (accepted) or red (no badge).
    [DisallowMultipleComponent]
    public class BadgeReader : MonoBehaviour, IOfficeInteractable
    {
        public SecurityDoor door;

        [Tooltip("Status light position in the reader's own frame (front is +Z).")]
        public Vector3 ledLocal = new Vector3(0f, -0.058f, 0.032f);

        static readonly Color Idle = new Color(0.17f, 0.73f, 0.87f);
        static readonly Color Ok = new Color(0.04f, 0.84f, 0f);
        static readonly Color Denied = new Color(0.9f, 0.2f, 0.24f);

        Renderer led;
        MaterialPropertyBlock block;
        float flash;
        Color flashColor;

        public string Prompt
        {
            get
            {
                if (door == null) return null;
                if (door.IsOpen) return "Close door";
                return door.CanOpen ? "Swipe badge" : "Badge required";
            }
        }

        public void Interact()
        {
            if (door == null) return;
            if (door.IsOpen) { door.Close(); return; }
            if (door.CanOpen) { door.Open(); Flash(Ok); }
            else Flash(Denied);
        }

        void Awake()
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "StatusLight";
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(transform, false);
            q.transform.localPosition = ledLocal;
            q.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // quads face -Z; turn to face the front
            q.transform.localScale = new Vector3(0.05f, 0.012f, 1f);
            led = q.GetComponent<Renderer>();
            Shader s = Shader.Find("Universal Render Pipeline/Unlit");
            if (s == null) s = Shader.Find("Unlit/Color");
            if (s != null) led.sharedMaterial = new Material(s);
            block = new MaterialPropertyBlock();
            SetColor(Idle);
        }

        void Flash(Color c)
        {
            flash = 1.5f;
            flashColor = c;
            SetColor(c);
        }

        void Update()
        {
            if (flash > 0f) flash -= Time.deltaTime;
            SetColor(flash > 0f ? flashColor : (door != null && door.IsOpen ? Ok : Idle));
        }

        Color shown = Color.clear;

        void SetColor(Color c)
        {
            if (led == null || c == shown) return;
            shown = c;
            block.SetColor("_BaseColor", c);
            block.SetColor("_Color", c);
            led.SetPropertyBlock(block);
        }
    }
}
