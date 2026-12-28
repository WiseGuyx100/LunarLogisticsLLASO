using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LLASO.PlayMode
{
    // What LLASO > Transform to Play Mode shows. Everything in here is thrown away before Play starts and before the scene is saved,
    // so nothing is ever there twice. Only the PlaySpots stay in the scene.
    public class PlayLook
    {
        public struct Box { public string name; public Vector3 middle, size; public Quaternion turn; }

        class Shown
        {
            public PlaySpot spot;
            public Action<Transform> draw;
            public GameObject look;
            public Vector3 at;
            public Quaternion turn;
        }

        // The button is on. Never while the game plays.
        public static bool On { get; private set; }

        readonly Transform root;
        readonly List<Action> after = new List<Action>();
        readonly List<Shown> spots = new List<Shown>();
        readonly List<Box> boxes = new List<Box>();
        Material plain;

        public IReadOnlyList<Box> Boxes { get { return boxes; } }
        public bool NewSpots { get; private set; }                  // the scene has to be saved to keep them
        public bool Lost { get { return root == null; } }

        public PlayLook()
        {
            On = true;
            root = new GameObject("Play Mode Look (not saved)").transform;
            Flag(root);
        }

        // ---------------------------------------------------------------- for the scripts that show something

        public Transform Group(string name)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(root, false);
            return t;
        }

        // An empty object at the same place, for things that Play hangs on an object of the scene.
        public Transform Copy(Transform of)
        {
            Transform t = Group(of.name);
            t.gameObject.layer = of.gameObject.layer;
            t.SetPositionAndRotation(of.position, of.rotation);
            t.localScale = of.lossyScale;
            return t;
        }

        // Play switches this off, so it can't be seen for now. The object itself doesn't change.
        public void Hide(GameObject g)
        {
            if (g == null) return;
            foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true))
            {
                if (r.forceRenderingOff) continue;
                Renderer one = r;
                one.forceRenderingOff = true;
                after.Add(() => { if (one != null) one.forceRenderingOff = false; });
            }
#if UNITY_EDITOR
            // Screens aren't drawn by renderers. This is the eye in the Hierarchy.
            UnityEditor.SceneVisibilityManager eye = UnityEditor.SceneVisibilityManager.instance;
            if (g.GetComponentInParent<Canvas>(true) == null || eye.IsHidden(g)) return;
            eye.Hide(g, true);
            after.Add(() => { if (g != null) UnityEditor.SceneVisibilityManager.instance.Show(g, true); });
#endif
        }

        // A lamp that is off in Play. Its materials stay as they are. "only" is a part of the names of the ones that go dark.
        public void Darken(Renderer r, float color, float glow, string only)
        {
            Material[] all = r.sharedMaterials;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || !all[i].name.Contains(only)) continue;
                var block = new MaterialPropertyBlock();
                foreach (string name in new[] { "_BaseColor", "_Color", "_EmissionColor" })
                {
                    if (!all[i].HasProperty(name)) continue;
                    Color c = all[i].GetColor(name);
                    float k = name == "_EmissionColor" ? glow : color;
                    block.SetColor(name, new Color(c.r * k, c.g * k, c.b * k, c.a));
                }
                r.SetPropertyBlock(block, i);
            }
            after.Add(() => { if (r != null) for (int i = 0; i < r.sharedMaterials.Length; i++) r.SetPropertyBlock(null, i); });
        }

        // Called when the button goes off again.
        public void After(Action undo) { after.Add(undo); }

        // A place that can be dragged. "draw" gets an empty object that stands there, and is called again after every move.
        public PlaySpot Spot(string id, Vector3 at, Quaternion turn, Action<Transform> draw)
        {
            PlaySpot spot = null;
            foreach (PlaySpot s in Object.FindObjectsByType<PlaySpot>(FindObjectsSortMode.None)) if (s.id == id && (spot == null || s.Moved)) spot = s;
            if (spot == null)
            {
                GameObject all = GameObject.Find(PlaySpot.RootName);
                if (all == null) all = new GameObject(PlaySpot.RootName);
                spot = new GameObject(id).AddComponent<PlaySpot>();
                spot.transform.SetParent(all.transform, false);
                spot.id = id;
                spot.usualPlace = at;
                spot.usualTurn = turn;
                spot.PutBack();
                NewSpots = true;
            }
            bool moved = spot.Moved;
            if (spot.usualPlace != at || Quaternion.Angle(spot.usualTurn, turn) > 0.1f) NewSpots = true;     // the building was moved
            spot.usualPlace = at;
            spot.usualTurn = turn;
            if (moved) spot.Settle(); else spot.PutBack();
            Shown shown = new Shown { spot = spot, draw = draw };
            spots.Add(shown);
            Draw(shown);
            return spot;
        }

        // Lines around a place where something comes later. "size" is the whole box.
        public void Mark(string name, Vector3 middle, Quaternion turn, Vector3 size)
        {
            boxes.Add(new Box { name = name, middle = middle, turn = turn, size = size });
        }

        // Any material that the scene can draw. The game makes its colors from it.
        public Material Plain
        {
            get
            {
                if (plain != null) return plain;
                GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                plain = cube.GetComponent<MeshRenderer>().sharedMaterial;
                Object.DestroyImmediate(cube);
                return plain;
            }
        }

        // Destroy in Play, and right away outside of it, where Destroy doesn't work.
        public static void Discard(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }

        // ---------------------------------------------------------------- for the button

        void Draw(Shown s)
        {
            if (s.look != null) Object.DestroyImmediate(s.look);
            s.at = s.spot.transform.position;
            s.turn = s.spot.transform.rotation;
            s.look = new GameObject("Look (not saved)");
            s.look.transform.SetParent(s.spot.transform, false);
            s.draw(s.look.transform);
            Flag(s.look.transform);
        }

        // Follows the places that somebody drags.
        public void Follow()
        {
            foreach (Shown s in spots)
            {
                if (s.spot == null || (s.look != null && s.spot.transform.position == s.at && s.spot.transform.rotation == s.turn && s.spot.transform.localScale == Vector3.one)) continue;
                s.spot.Settle();
                Draw(s);
            }
        }

        // Call this when everything is made.
        public void Done() { Flag(root); }

        // Unity never writes these into the scene or into the game.
        static void Flag(Transform top)
        {
            foreach (Transform t in top.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;
        }

        public void Remove()
        {
            On = false;
            foreach (Shown s in spots) if (s.look != null) Object.DestroyImmediate(s.look);
            spots.Clear();
            if (root != null) Object.DestroyImmediate(root.gameObject);
            for (int i = after.Count - 1; i >= 0; i--)
            {
                try { after[i](); }
                catch (Exception e) { Debug.LogException(e); }
            }
            after.Clear();
            boxes.Clear();
        }
    }
}
