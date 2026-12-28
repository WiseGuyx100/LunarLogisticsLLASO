using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LLASO.Tidy
{
    // Menu: LLASO > Tidy Project
    public class TidyWindow : EditorWindow
    {
        public const int Version = 1;

        [NonSerialized] TidyPlan plan;
        string undo;
        [SerializeField] string news = "";               // stays when Unity compiles the moved scripts again
        bool removeEmpty = true;
        Vector2 scroll;
        readonly HashSet<string> open = new HashSet<string>();

        [MenuItem("LLASO/Tidy Project")]
        static void Open()
        {
            TidyWindow w = GetWindow<TidyWindow>("Tidy Project");
            w.minSize = new Vector2(620, 420);
            w.Look();
        }

        void Look()
        {
            try
            {
                EditorUtility.DisplayProgressBar("Tidy Project", "Looking through the project...", 0.5f);
                plan = TidyPlan.Look();
            }
            finally { EditorUtility.ClearProgressBar(); }
            undo = TidyWork.CanUndo;
            Repaint();
        }

        void OnGUI()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox("Stop Play mode first.", MessageType.Info);
                return;
            }
            if (plan == null)                               // scripts were compiled again while the window was open
            {
                if (news != "") EditorGUILayout.HelpBox(news, MessageType.Info);
                if (GUILayout.Button("Look Through the Project")) Look();
                return;
            }

            int count = plan.moves.Count(m => m.on && m.stay == null), blank = removeEmpty ? plan.empty.Count : 0;
            if (news != "") EditorGUILayout.HelpBox(news, MessageType.Info);
            EditorGUILayout.HelpBox(count + blank == 0 ? "Nothing to tidy."
                : "Nothing has moved yet. This is the plan: untick what should stay. No file is deleted. Click a name to find it in the Project window.", MessageType.None);

            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (IGrouping<string, TidyMove> g in plan.moves.GroupBy(m => m.group).ToList()) DrawGroup(g.Key, g.ToList());
            if (plan.empty.Count > 0) DrawEmpty();
            EditorGUILayout.EndScrollView();

            EditorGUILayout.BeginHorizontal();
            bool look = GUILayout.Button("Look Again", GUILayout.Height(28));
            EditorGUI.BeginDisabledGroup(undo == null);
            bool back = GUILayout.Button(undo == null ? "Undo Last Tidy" : "Undo Last Tidy (" + undo + ")", GUILayout.Height(28));
            EditorGUI.EndDisabledGroup();
            EditorGUI.BeginDisabledGroup(count + blank == 0);
            bool go = GUILayout.Button("Tidy " + count + " Items", GUILayout.Height(28));
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();

            // After the drawing, because each of these changes the list.
            if (look) { news = ""; Look(); GUIUtility.ExitGUI(); }
            if (go) { Go(count); GUIUtility.ExitGUI(); }
            if (back) { Back(); GUIUtility.ExitGUI(); }
        }

        void DrawGroup(string name, List<TidyMove> list)
        {
            List<TidyMove> free = list.Where(m => m.stay == null).ToList();
            EditorGUILayout.BeginHorizontal();
            bool all = free.Count > 0 && free.All(m => m.on);
            EditorGUI.BeginDisabledGroup(free.Count == 0);
            bool now = EditorGUILayout.Toggle(all, GUILayout.Width(18));
            EditorGUI.EndDisabledGroup();
            if (now != all) foreach (TidyMove m in free) m.on = now;
            bool show = EditorGUILayout.Foldout(open.Contains(name), name + "  (" + free.Count(m => m.on) + " of " + list.Count + ")", true);
            EditorGUILayout.EndHorizontal();
            if (show) open.Add(name); else open.Remove(name);
            if (!show) return;

            foreach (TidyMove m in list)
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Space(24);
                EditorGUI.BeginDisabledGroup(m.stay != null);
                m.on = EditorGUILayout.Toggle(m.on, GUILayout.Width(18));
                EditorGUI.EndDisabledGroup();
                if (GUILayout.Button(TidyPlan.Short(m.from), EditorStyles.label, GUILayout.Width(position.width * 0.45f))) Ping(m.from);
                GUILayout.Label(m.stay != null ? "stays: " + m.stay : "to  " + TidyPlan.Short(m.to), EditorStyles.miniLabel);
                EditorGUILayout.EndHorizontal();
            }
        }

        void DrawEmpty()
        {
            const string name = "Empty folders to remove";
            EditorGUILayout.BeginHorizontal();
            removeEmpty = EditorGUILayout.Toggle(removeEmpty, GUILayout.Width(18));
            bool show = EditorGUILayout.Foldout(open.Contains(name), name + "  (" + plan.empty.Count + ")", true);
            EditorGUILayout.EndHorizontal();
            if (show) open.Add(name); else open.Remove(name);
            if (show) foreach (string f in plan.empty) GUILayout.Label("            " + TidyPlan.Short(f));
        }

        static void Ping(string path)
        {
            Object o = AssetDatabase.LoadMainAssetAtPath(path);
            if (o != null) EditorGUIUtility.PingObject(o);
        }

        void Go(int count)
        {
            if (!EditorUtility.DisplayDialog("Tidy Project", "Move " + count + " files and folders?\n\n"
                + "Your team should push their work to GitHub first, and you should pull it. Afterwards, push this right away and ask everyone to pull before they go on.\n\n"
                + "You can undo it in this window.", "Tidy", "Cancel")) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            List<string> problems = new List<string>();
            int moved = TidyWork.Tidy(plan, removeEmpty, problems);
            Tell(moved + " files and folders moved.", problems);
        }

        void Back()
        {
            if (!EditorUtility.DisplayDialog("Undo Tidy", "Put everything back where it was on " + undo + "?", "Put Back", "Cancel")) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            List<string> problems = new List<string>();
            int back = TidyWork.Undo(problems);
            Tell(back + " files and folders are back in their old place.", problems);
        }

        void Tell(string text, List<string> problems)
        {
            news = text;
            if (problems.Count > 0) news += "\n\nThese had a problem:\n" + string.Join("\n", problems.Take(12));
            foreach (string p in problems) Debug.LogWarning("Tidy Project: " + p);
            Look();
        }
    }
}
