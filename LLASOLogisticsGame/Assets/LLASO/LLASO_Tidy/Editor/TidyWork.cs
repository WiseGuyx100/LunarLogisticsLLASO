using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LLASO.Tidy
{
    // Does the moving, and remembers it so that it can be undone. It never deletes a file, only folders with nothing in them.
    public static class TidyWork
    {
        [Serializable] class Step { public string id, from, to; }
        [Serializable] class Round { public string when; public List<Step> moved = new List<Step>(); public List<string> emptied = new List<string>(); }
        [Serializable] class Diary { public List<Round> rounds = new List<Round>(); }

        // This folder belongs to one computer and doesn't go to GitHub.
        static string DiaryPath { get { return Path.Combine(Path.GetDirectoryName(Application.dataPath), "UserSettings", "LLASO_Tidy.json"); } }

        public static string CanUndo
        {
            get
            {
                Diary d = Read();
                return d.rounds.Count > 0 ? d.rounds[d.rounds.Count - 1].when : null;
            }
        }

        // Returns how many moved. Problems that came up are added to the list; whatever has a problem stays where it was.
        public static int Tidy(TidyPlan plan, bool removeEmpty, List<string> problems)
        {
            Round round = new Round { when = DateTime.Now.ToString("yyyy-MM-dd HH:mm") };
            Diary diary = Read();
            diary.rounds.Add(round);
            try
            {
                List<TidyMove> todo = plan.moves.Where(m => m.on && m.stay == null).ToList();
                for (int i = 0; i < todo.Count; i++)
                {
                    TidyMove m = todo[i];
                    EditorUtility.DisplayProgressBar("Tidy Project", TidyPlan.Short(m.from), (float)i / todo.Count);
                    string id = AssetDatabase.AssetPathToGUID(m.from);
                    if (!Move(m.from, m.to, problems)) continue;
                    round.moved.Add(new Step { id = id, from = m.from, to = m.to });
                    Write(diary);                                   // after every move, so that undo works even if Unity crashes
                    RemoveHollow(TidyPlan.Parent(m.from), round.emptied);
                }
                if (removeEmpty)
                    foreach (string f in plan.empty) if (AssetDatabase.IsValidFolder(f) && Hollow(f)) Remove(f, round.emptied);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                if (round.moved.Count == 0 && round.emptied.Count == 0) diary.rounds.Remove(round);
                Write(diary);
                AssetDatabase.SaveAssets();
            }

            foreach (Step s in round.moved)
                if (AssetDatabase.GUIDToAssetPath(s.id) != s.to) problems.Add(TidyPlan.Short(s.to) + ": Unity lost track of it. Use Undo.");
            return round.moved.Count;
        }

        public static int Undo(List<string> problems)
        {
            Diary diary = Read();
            if (diary.rounds.Count == 0) return 0;
            Round round = diary.rounds[diary.rounds.Count - 1];
            int back = 0;
            List<Step> failed = new List<Step>();
            try
            {
                foreach (string f in Enumerable.Reverse(round.emptied)) MakeFolder(f);
                for (int i = round.moved.Count - 1; i >= 0; i--)
                {
                    Step s = round.moved[i];
                    EditorUtility.DisplayProgressBar("Undo Tidy", TidyPlan.Short(s.from), 1f - (float)i / round.moved.Count);
                    string now = AssetDatabase.GUIDToAssetPath(s.id);       // finds it even if someone moved it again
                    if (string.IsNullOrEmpty(now) || !(File.Exists(now) || Directory.Exists(now))) { problems.Add(TidyPlan.Short(s.to) + " is gone, so it can't go back."); continue; }
                    if (now == s.from) continue;
                    if (!Move(now, s.from, problems)) { failed.Insert(0, s); continue; }
                    back++;
                    RemoveHollow(TidyPlan.Parent(now), null);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                round.moved = failed;
                round.emptied.Clear();
                if (failed.Count == 0) diary.rounds.Remove(round);
                Write(diary);
                AssetDatabase.SaveAssets();
            }
            return back;
        }

        static bool Move(string from, string to, List<string> problems)
        {
            MakeFolder(TidyPlan.Parent(to));
            string error = AssetDatabase.MoveAsset(from, to);
            if (string.IsNullOrEmpty(error)) return true;
            problems.Add(TidyPlan.Short(from) + ": " + error);
            RemoveHollow(TidyPlan.Parent(to), null);
            return false;
        }

        static void MakeFolder(string path)
        {
            if (path == "Assets" || AssetDatabase.IsValidFolder(path)) return;
            MakeFolder(TidyPlan.Parent(path));
            AssetDatabase.CreateFolder(TidyPlan.Parent(path), Path.GetFileName(path));
        }

        // The wrapper that is left when the only thing in it has moved out
        static void RemoveHollow(string path, List<string> removed)
        {
            while (path != "Assets" && AssetDatabase.IsValidFolder(path) && Hollow(path))
            {
                Remove(path, removed);
                path = TidyPlan.Parent(path);
            }
        }

        static void Remove(string path, List<string> removed)
        {
            List<string> all = new List<string> { path };
            all.AddRange(Directory.GetDirectories(path, "*", SearchOption.AllDirectories).Select(d => d.Replace('\\', '/')).OrderBy(d => d));
            if (AssetDatabase.DeleteAsset(path) && removed != null) removed.AddRange(Enumerable.Reverse(all));
        }

        // Nothing on disk but the .meta files of folders. Unity hides some files, such as those that start with a dot: they count too.
        public static bool Hollow(string folder)
        {
            foreach (string f in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
                if (!f.EndsWith(".meta") || !Directory.Exists(f.Substring(0, f.Length - ".meta".Length))) return false;
            return true;
        }

        static Diary Read()
        {
            try { if (File.Exists(DiaryPath)) return JsonUtility.FromJson<Diary>(File.ReadAllText(DiaryPath)) ?? new Diary(); }
            catch (Exception e) { Debug.LogWarning("Tidy Project couldn't read its undo list: " + e.Message); }
            return new Diary();
        }

        static void Write(Diary d)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DiaryPath));
            File.WriteAllText(DiaryPath, JsonUtility.ToJson(d, true));
        }
    }
}
