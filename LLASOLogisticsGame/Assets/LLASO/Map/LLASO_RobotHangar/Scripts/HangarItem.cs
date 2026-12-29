using UnityEngine;

namespace LLASO.RobotHangar
{
    public enum Thing { Battery, Module, Paint, Panel, Hat, Bow, Spare }

    // Something in the hangar that the player can pick up with E. It always knows its place on the shelf.
    public class HangarItem
    {
        public readonly Thing Kind;
        public readonly string Key, Name;
        public readonly Transform Shown;                // the part of the shelf's model that is carried
        public HangarRobot On;                          // who wears it
        public bool Carried;
        public float Charge = 1f;                       // of a battery

        readonly Transform shelf;
        readonly Vector3 place;
        readonly Quaternion turn;
        readonly Bounds box;                            // as it stands on the shelf, seen from the shelf

        public HangarItem(Thing kind, string key, string name, Transform shown)
        {
            Kind = kind;
            Key = key;
            Name = name;
            Shown = shown;
            shelf = shown.parent;
            place = shown.localPosition;
            turn = shown.localRotation;
            box = shown.GetComponent<MeshFilter>().sharedMesh.bounds;
            box.center += place;
        }

        public bool Home { get { return !Carried && On == null; } }
        public Vector3 Middle { get { return shelf.TransformPoint(box.center); } }
        // One module, can or panel is enough for every robot: there is always another one behind it.
        public bool Endless { get { return Kind == Thing.Module || Kind == Thing.Paint || Kind == Thing.Panel; } }

        // How far away its place on the shelf is, whether it stands there or not.
        public float Distance(Ray view, float reach)
        {
            Ray local = new Ray(shelf.InverseTransformPoint(view.origin), Quaternion.Inverse(shelf.rotation) * view.direction);
            Bounds b = box;
            b.Expand(new Vector3(0.06f, 0.06f, 0.06f));
            float d;
            return b.IntersectRay(local, out d) && d <= reach ? Mathf.Max(0f, d) : float.PositiveInfinity;
        }

        // In the player's hands, at the bottom right of the view.
        public void Hold(Transform eyes)
        {
            Vector3 size = Shown.GetComponent<MeshFilter>().sharedMesh.bounds.size;
            float k = Mathf.Min(1f, 0.26f / Mathf.Max(size.x, Mathf.Max(size.y, size.z)));
            Shown.gameObject.SetActive(true);
            Shown.localScale = Vector3.one * k;
            Shown.SetPositionAndRotation(eyes.position + eyes.rotation * new Vector3(0.34f, -0.24f - size.y * k * 0.5f, 0.8f), eyes.rotation * Quaternion.Euler(0f, 155f, 0f));
        }

        public void PutBack()
        {
            Carried = false;
            if (On != null)
            {
                if (On.Hat == this) On.Hat = null;
                if (On.Bow == this) On.Bow = null;
                On = null;
            }
            Shown.gameObject.SetActive(true);
            Shown.localScale = Vector3.one;
            Shown.localPosition = place;
            Shown.localRotation = turn;
        }
    }
}
