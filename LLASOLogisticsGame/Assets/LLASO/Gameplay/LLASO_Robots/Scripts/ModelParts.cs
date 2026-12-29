using System.Collections.Generic;
using System.IO;
using System.Text;
using LLASO.PlayMode;
using UnityEngine;

namespace LLASO.Robots
{
    // Some of the team's robots are one piece in Unity, so nothing on them can move. Resources/BobParts, FoxtrotParts, EchoParts and GolfParts have
    // the very same triangles, cut at the joints (made from the robots' own OBJ files), and this puts them together again.
    public class ModelParts
    {
        public readonly Dictionary<string, Transform> parts = new Dictionary<string, Transform>();
        public readonly Dictionary<string, Vector3> pivots = new Dictionary<string, Vector3>();
        readonly List<Mesh> meshes = new List<Mesh>();

        // "like" is the model in the scene: the parts get its materials, layer and shadows.
        public ModelParts(byte[] data, Renderer like, Transform root, string called)
        {
            Material[] materials = like.sharedMaterials;
            using (BinaryReader r = new BinaryReader(new MemoryStream(data), Encoding.ASCII))
            {
                r.ReadBytes(4);
                int count = r.ReadInt32();
                for (int p = 0; p < count; p++)
                {
                    string name = Name(r);
                    Vector3 pivot = Three(r);
                    int n = r.ReadInt32();
                    Vector3 min = Three(r), size = Three(r);
                    float u = r.ReadSingle(), v = r.ReadSingle(), us = r.ReadSingle(), vs = r.ReadSingle();
                    var at = new Vector3[n];
                    var normals = new Vector3[n];
                    var uv = new Vector2[n];
                    for (int i = 0; i < n; i++) at[i] = min + Vector3.Scale(size, new Vector3(r.ReadUInt16() / 65535f, r.ReadUInt16() / 65535f, r.ReadUInt16() / 65535f));
                    for (int i = 0; i < n; i++) normals[i] = new Vector3(r.ReadSByte() / 127f, r.ReadSByte() / 127f, r.ReadSByte() / 127f).normalized;
                    for (int i = 0; i < n; i++) uv[i] = new Vector2(u + us * r.ReadUInt16() / 65535f, v + vs * r.ReadUInt16() / 65535f);
                    int subs = r.ReadInt32();
                    var used = new Material[subs];
                    Mesh mesh = new Mesh { name = called + name };
                    mesh.vertices = at;
                    mesh.normals = normals;
                    mesh.uv = uv;
                    mesh.subMeshCount = subs;
                    for (int s = 0; s < subs; s++)
                    {
                        string material = Name(r);
                        var triangles = new int[r.ReadInt32()];
                        for (int i = 0; i < triangles.Length; i++) triangles[i] = r.ReadUInt16();
                        mesh.SetTriangles(triangles, s);
                        used[s] = Find(materials, material);
                    }
                    mesh.RecalculateBounds();
                    mesh.RecalculateTangents();
                    meshes.Add(mesh);
                    GameObject g = new GameObject(name);
                    g.transform.SetParent(root, false);
                    g.transform.localPosition = pivot;
                    g.AddComponent<MeshFilter>().sharedMesh = mesh;
                    MeshRenderer shown = g.AddComponent<MeshRenderer>();
                    shown.sharedMaterials = used;
                    shown.shadowCastingMode = like.shadowCastingMode;
                    g.layer = like.gameObject.layer;
                    parts[name] = g.transform;
                    pivots[name] = pivot;
                }
            }
        }

        static string Name(BinaryReader r) { return Encoding.ASCII.GetString(r.ReadBytes(r.ReadByte())); }
        static Vector3 Three(BinaryReader r) { float x = r.ReadSingle(), y = r.ReadSingle(), z = r.ReadSingle(); return new Vector3(x, y, z); }

        static Material Find(Material[] all, string name)
        {
            foreach (Material m in all) if (m != null && m.name.StartsWith(name)) return m;
            return all.Length > 0 ? all[0] : null;
        }

        public void Remove() { foreach (Mesh m in meshes) PlayLook.Discard(m); }
    }
}
