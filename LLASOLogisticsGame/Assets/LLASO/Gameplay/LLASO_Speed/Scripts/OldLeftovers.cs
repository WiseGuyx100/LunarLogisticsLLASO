using System.Collections.Generic;
using LLASO.PlayMode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LLASO.Speed
{
    // The first office, the first warehouse, its courtyard and forest, and the rows of test props are still in GameTest, far outside of
    // the town. Nobody can walk there or see them, but Unity drew them whenever the camera looked that way: about 85% of all triangles.
    // They are only switched off while the game plays. Nothing is deleted, and in the editor they are where they were.
    // Something that is moved into the facility, or close to it, stays on by itself.
    public static class OldLeftovers
    {
        // The top objects that they are in. Anything else is never touched.
        static readonly HashSet<string> Groups = new HashSet<string>
        {
            "LLASO_Extras", "LLASO_DownloadedAssets", "Realistic trees R2", "Pixel Packers - Logistics Office", "Warehouse_Open (1)",
            "Warehouse_ModelLighting", "Concrete courtyard", "Storage boxes", "Walls", "Rocket launch controls R7", "DeskLampR6",
            "CyberHex Pack Mule Claw Crane (Medium)", "CyberHex Gorilla Cart (Small)",
        };

        const string Building = "LLASO_Facility";
        const float Around = 25f;                               // metres around the building where everything stays
        const float Under = -1f;                                // what is lower than this lies under the ground

        // Everything that can go. Empty in a scene without the facility, so the moon maps keep all they have.
        public static List<GameObject> Find(Scene scene)
        {
            var found = new List<GameObject>();
            GameObject[] roots = scene.GetRootGameObjects();
            GameObject building = System.Array.Find(roots, g => g.name == Building);
            Bounds keep;
            if (building == null || !Size(building, out keep)) return found;
            keep.Expand(new Vector3(Around * 2f, 0f, Around * 2f));
            foreach (GameObject g in roots) if (Groups.Contains(g.name) && g.activeSelf) Look(g, keep, found, 0);
            return found;
        }

        // The whole object when all of it is far away, or else the parts of it that are.
        static void Look(GameObject g, Bounds keep, List<GameObject> found, int deep)
        {
            Bounds all;
            if (!Size(g, out all)) all = new Bounds(g.transform.position, Vector3.zero);       // only lamps, or empty
            if (Far(all, keep)) { found.Add(g); return; }
            if (deep >= 3) return;
            foreach (Transform child in g.transform) if (child.gameObject.activeSelf) Look(child.gameObject, keep, found, deep + 1);
        }

        static bool Far(Bounds b, Bounds keep)
        {
            return b.max.y < Under || b.min.x > keep.max.x || b.max.x < keep.min.x || b.min.z > keep.max.z || b.max.z < keep.min.z;
        }

        static bool Size(GameObject g, out Bounds all)
        {
            all = new Bounds();
            bool any = false;
            foreach (Renderer r in g.GetComponentsInChildren<Renderer>())
            {
                if (any) all.Encapsulate(r.bounds); else all = r.bounds;
                any = true;
            }
            return any;
        }

        public static void SwitchOff(Scene scene)
        {
            List<GameObject> old = Find(scene);
            int renderers = 0;
            foreach (GameObject g in old)
            {
                renderers += g.GetComponentsInChildren<Renderer>().Length;
                g.SetActive(false);
            }
            if (old.Count > 0) Debug.Log("Speed: version 1 is running. " + old.Count + " old leftovers far outside of the town are off in Play (" + renderers + " parts that don't have to be drawn).");
        }

        public static void ShowInScene(Scene scene, PlayLook look)
        {
            foreach (GameObject g in Find(scene)) look.Hide(g);
        }
    }
}
