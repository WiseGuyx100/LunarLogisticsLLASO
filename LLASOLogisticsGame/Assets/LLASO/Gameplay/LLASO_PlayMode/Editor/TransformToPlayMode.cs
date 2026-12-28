#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LLASO.PlayMode
{
    // Menu: LLASO > Transform to Play Mode
    //
    // Shows in the Scene view what the game makes when Play starts. Click it again and everything is as before. Every script that
    // makes something in Play tells this one what it looks like (IPlayModeLook), so there is no list to keep up here.
    [InitializeOnLoad]
    public static class TransformToPlayMode
    {
        public const int Version = 1;

        const string Item = "LLASO/Transform to Play Mode";
        const string Key = "LLASO.TransformToPlayMode";             // stays on until Unity is closed

        static PlayLook look;
        static bool broken;                                         // tried and failed: not again until the next click
        static GUIStyle label;

        static bool IsOn { get { return SessionState.GetBool(Key, false); } set { SessionState.SetBool(Key, value); } }

        static TransformToPlayMode()
        {
            // It goes away before anything that could keep it, and Update brings it back.
            EditorApplication.playModeStateChanged += change => { if (change == PlayModeStateChange.ExitingEditMode) Clear(); };
            EditorSceneManager.sceneSaving += (scene, path) => Clear();
            EditorSceneManager.sceneClosing += (scene, removing) => { Clear(); broken = false; };
            AssemblyReloadEvents.beforeAssemblyReload += Clear;
            EditorApplication.quitting += Clear;
            EditorApplication.update += Update;
            SceneView.duringSceneGui += DrawBoxes;
        }

        [MenuItem(Item, false, 0)]
        static void Click()
        {
            IsOn = !IsOn;
            broken = false;
            if (IsOn) { Clear(); Show(true); }
            else Clear();
            SceneView.RepaintAll();
        }

        [MenuItem(Item, true)]
        static bool Check()
        {
            Menu.SetChecked(Item, IsOn);
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }

        static void Update()
        {
            if (!IsOn || broken || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (look != null && look.Lost) Clear();
            if (look == null) Show(false);
            else look.Follow();
        }

        static void Clear()
        {
            if (look == null) return;
            PlayLook old = look;
            look = null;
            old.Remove();
        }

        static void Show(bool clicked)
        {
            int shown = 0;
            string wrong = "";
            look = new PlayLook();
            foreach (MonoBehaviour m in InScene())
            {
                IPlayModeLook one = m as IPlayModeLook;
                if (one == null && !(m is LunarAMR)) continue;
                try
                {
                    if (one != null) one.ShowInScene(look);
                    else ShowRobot((LunarAMR)m);
                    shown++;
                }
                catch (Exception e)                                 // one that fails doesn't take the others with it
                {
                    Debug.LogException(e, m);
                    wrong += "\n" + m.name;
                }
            }
            look.Done();
            if (look.NewSpots) EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            if (shown == 0)
            {
                Clear();
                broken = true;
                if (!clicked) return;
                IsOn = false;
                EditorUtility.DisplayDialog("Transform to Play Mode", "Nothing in this scene changes in Play. Open GameTest first.", "OK");
                return;
            }
            if (!clicked) return;
            Debug.Log("Transform to Play Mode: version " + Version + " is on. " + shown + " scripts show what they make in Play.");
            if (wrong != "") EditorUtility.DisplayDialog("Transform to Play Mode", "These couldn't be shown, the Console says why:" + wrong, "OK");
        }

        // Only what is switched on, because only that runs in Play.
        static List<MonoBehaviour> InScene()
        {
            var all = new List<MonoBehaviour>();
            foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                foreach (MonoBehaviour m in root.GetComponentsInChildren<MonoBehaviour>(false)) if (m != null && m.enabled) all.Add(m);
            return all;
        }

        // The team's LunarAMR has no model in the scene, it builds itself in Play. A copy does the same here.
        static void ShowRobot(LunarAMR robot)
        {
            if (robot.transform.Find("AMR_Visuals") != null) return;       // somebody already made it with Preview / Rebuild
            Transform copy = look.Copy(robot.transform);
            LunarAMR twin = copy.gameObject.AddComponent<LunarAMR>();
            EditorUtility.CopySerialized(robot, twin);
            twin.addRigidbody = false;
            twin.Build();
            Object.DestroyImmediate(twin);
            foreach (Collider c in copy.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        }

        static void DrawBoxes(SceneView view)
        {
            if (look == null || Event.current.type != EventType.Repaint) return;
            if (label == null) label = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color32(10, 214, 0, 255) } };
            Matrix4x4 before = Handles.matrix;
            Color color = Handles.color;
            Handles.color = new Color32(10, 214, 0, 255);
            foreach (PlayLook.Box b in look.Boxes)
            {
                Handles.matrix = Matrix4x4.TRS(b.middle, b.turn, Vector3.one);
                Handles.DrawWireCube(Vector3.zero, b.size);
                Handles.Label(Vector3.up * (b.size.y * 0.5f + 0.1f), b.name, label);
            }
            Handles.matrix = before;
            Handles.color = color;
        }
    }
}
#endif
