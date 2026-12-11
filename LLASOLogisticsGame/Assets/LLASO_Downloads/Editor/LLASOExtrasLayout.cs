using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Shrinks every object under "LLASO_Extras" that is bigger than MaxSize (longest side),
// then arranges them in rows of PerRow, standing on the ground.
// Run it once after placing. Running it again resets all positions, so move items after you're done.
public static class LLASOExtrasLayout
{
    const float MaxSize = 2f;      // longest side in meters
    const int PerRow = 6;          // objects per row
    const float ColSpacing = 4f;   // meters between objects in a row
    const float RowSpacing = 5f;   // meters between rows
    const float RowOffsetZ = 25f;  // how far in front of the Scene view the grid starts

    [MenuItem("Tools/Office/Shrink And Grid Extras")]
    public static void Run()
    {
        var parent = GameObject.Find("LLASO_Extras");
        if (parent == null)
        {
            Debug.LogWarning("LLASO layout: no LLASO_Extras object found. Run Place Extras first.");
            return;
        }

        Vector3 pivot = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
        int count = parent.transform.childCount;
        int shrunk = 0;

        for (int i = 0; i < count; i++)
        {
            var go = parent.transform.GetChild(i).gameObject;

            Bounds b = GetBounds(go);
            float longest = Mathf.Max(b.size.x, b.size.y, b.size.z);
            if (longest > MaxSize)
            {
                go.transform.localScale *= MaxSize / longest;
                shrunk++;
            }

            int row = i / PerRow;
            int col = i % PerRow;
            float targetX = pivot.x + col * ColSpacing;
            float targetZ = pivot.z - RowOffsetZ - row * RowSpacing;

            b = GetBounds(go);
            Vector3 shift = new Vector3(targetX - b.center.x, -b.min.y, targetZ - b.center.z);
            go.transform.position += shift;
        }

        var scene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("LLASO layout: arranged " + count + " object(s) in rows of " + PerRow + ". Shrunk " + shrunk + " that were bigger than " + MaxSize + " m.");
    }

    static Bounds GetBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }
}
