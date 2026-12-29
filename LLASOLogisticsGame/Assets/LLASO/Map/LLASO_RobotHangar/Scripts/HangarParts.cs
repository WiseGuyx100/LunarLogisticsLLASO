using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace LLASO.RobotHangar
{
    // The hangar's models are one piece each, so nothing on them can move or be carried. Resources/HangarParts has the very same
    // triangles, cut into parts, and the pictures of the live screens (both made by tools/pieces.py).
    public class HangarParts
    {
        public class Picture { public int width, height; public Color32[] pixels; }        // the first row is the top one

        class Part
        {
            public string name;
            public Vector3 pivot;
            public Vector3[] at, normals;
            public Vector2[] uv;
            public string[] materials;
            public int[][] triangles;
        }

        readonly Dictionary<string, List<Part>> models = new Dictionary<string, List<Part>>();
        readonly Dictionary<string, Picture> pictures = new Dictionary<string, Picture>();
        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        readonly List<Mesh> meshes = new List<Mesh>();

        // Null when the file is missing. "hangar" is where the materials come from.
        public static HangarParts Load(Transform hangar)
        {
            TextAsset file = Resources.Load<TextAsset>("HangarParts");
            if (file == null) return null;
            var all = new HangarParts();
            foreach (MeshRenderer r in hangar.GetComponentsInChildren<MeshRenderer>(true))
                foreach (Material m in r.sharedMaterials)
                    if (m != null) all.materials[Plain(m.name)] = m;
            all.Read(file.bytes);
            return all;
        }

        // Unity's import calls them m_white, the ones that glow or show a picture were made by hand as RH_tex_glow_cyan.
        public static string Plain(string material)
        {
            int copy = material.IndexOf(" (");
            if (copy > 0) material = material.Substring(0, copy);
            foreach (string start in new[] { "RH_tex_", "m_", "RH_" }) if (material.StartsWith(start)) return material.Substring(start.Length);
            return material;
        }

        public Material Named(string plain)
        {
            Material m;
            if (materials.TryGetValue(plain, out m)) return m;
            return materials.TryGetValue("white", out m) ? m : null;
        }

        public Picture Screen(string name)
        {
            Picture p;
            return pictures.TryGetValue(name, out p) ? p : null;
        }

        // Puts the parts in the place of the model in the scene. Its colliders stay as they are.
        public Dictionary<string, Transform> Swap(Transform place, string model)
        {
            var made = new Dictionary<string, Transform>();
            MeshRenderer whole = place.GetComponentInChildren<MeshRenderer>(true);
            List<Part> parts;
            if (whole == null || !models.TryGetValue(model, out parts)) return made;
            foreach (Part p in parts)
            {
                Transform t = new GameObject(p.name == "" ? model : p.name).transform;
                t.SetParent(whole.transform, false);
                t.localPosition = p.pivot;
                t.gameObject.layer = whole.gameObject.layer;
                t.gameObject.AddComponent<MeshFilter>().sharedMesh = MeshOf(p);
                MeshRenderer r = t.gameObject.AddComponent<MeshRenderer>();
                r.sharedMaterials = System.Array.ConvertAll(p.materials, m => Named(Plain(m)));
                r.shadowCastingMode = whole.shadowCastingMode;
                made[p.name] = t;
            }
            whole.enabled = false;
            return made;
        }

        Mesh MeshOf(Part p)
        {
            Mesh mesh = new Mesh { name = "Hangar " + p.name };
            mesh.vertices = p.at;
            mesh.normals = p.normals;
            mesh.uv = p.uv;
            mesh.subMeshCount = p.triangles.Length;
            for (int s = 0; s < p.triangles.Length; s++) mesh.SetTriangles(p.triangles[s], s);
            mesh.RecalculateBounds();
            meshes.Add(mesh);
            return mesh;
        }

        public void Remove() { foreach (Mesh m in meshes) Object.Destroy(m); }

        // ---------------------------------------------------------------- the file

        void Read(byte[] data)
        {
            using (BinaryReader r = new BinaryReader(new MemoryStream(data), Encoding.ASCII))
            {
                r.ReadBytes(4);
                for (int i = r.ReadInt32(); i > 0; i--)
                {
                    string model = Name(r);
                    var parts = new List<Part>();
                    for (int k = r.ReadInt32(); k > 0; k--) parts.Add(ReadPart(r));
                    models[model] = parts;
                }
                for (int i = r.ReadInt32(); i > 0; i--)
                {
                    string name = Name(r);
                    var p = new Picture { width = r.ReadUInt16(), height = r.ReadUInt16() };
                    var colors = new Color32[r.ReadUInt16()];
                    for (int c = 0; c < colors.Length; c++) { byte red = r.ReadByte(), green = r.ReadByte(), blue = r.ReadByte(); colors[c] = new Color32(red, green, blue, 255); }
                    p.pixels = new Color32[p.width * p.height];
                    for (int c = 0; c < p.pixels.Length; c++) p.pixels[c] = colors[r.ReadByte()];
                    pictures[name] = p;
                }
            }
        }

        static Part ReadPart(BinaryReader r)
        {
            var p = new Part { name = Name(r), pivot = Three(r) };
            int n = r.ReadInt32();
            Vector3 min = Three(r), size = Three(r);
            float u = r.ReadSingle(), v = r.ReadSingle(), us = r.ReadSingle(), vs = r.ReadSingle();
            p.at = new Vector3[n];
            p.normals = new Vector3[n];
            p.uv = new Vector2[n];
            for (int i = 0; i < n; i++) p.at[i] = min + Vector3.Scale(size, new Vector3(r.ReadUInt16() / 65535f, r.ReadUInt16() / 65535f, r.ReadUInt16() / 65535f));
            for (int i = 0; i < n; i++) p.normals[i] = new Vector3(r.ReadSByte() / 127f, r.ReadSByte() / 127f, r.ReadSByte() / 127f).normalized;
            for (int i = 0; i < n; i++) p.uv[i] = new Vector2(u + us * r.ReadUInt16() / 65535f, v + vs * r.ReadUInt16() / 65535f);
            int subs = r.ReadInt32();
            p.materials = new string[subs];
            p.triangles = new int[subs][];
            for (int s = 0; s < subs; s++)
            {
                p.materials[s] = Name(r);
                p.triangles[s] = new int[r.ReadInt32()];
                for (int i = 0; i < p.triangles[s].Length; i++) p.triangles[s][i] = r.ReadUInt16();
            }
            return p;
        }

        static string Name(BinaryReader r) { return Encoding.ASCII.GetString(r.ReadBytes(r.ReadByte())); }
        static Vector3 Three(BinaryReader r) { float x = r.ReadSingle(), y = r.ReadSingle(), z = r.ReadSingle(); return new Vector3(x, y, z); }
    }
}
