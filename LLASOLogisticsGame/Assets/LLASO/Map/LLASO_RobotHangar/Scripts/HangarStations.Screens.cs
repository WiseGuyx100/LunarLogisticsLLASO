using System;
using System.Collections.Generic;
using LLASO.PlayMode;
using UnityEngine;

namespace LLASO.RobotHangar
{
    // The live screens: chargers, crew wall, control desk, upgrade console, batteries, and the sign over the repair dock.
    public partial class HangarStations
    {
        class Live { public PixelScreen on; public Action<PixelScreen> draw; }

        readonly List<Live> screens = new List<Live>();
        readonly List<float> history = new List<float>();
        int nextScreen;
        float nextSample, nextDraw;

        static readonly string[] Crew = { "Delta", "Charlie", "Echo", "Hotel", "Foxtrot" };         // from left to right on the wall

        void Screens()
        {
            MakeScreens(hangar, parts, screens);
            foreach (HangarItem i in Items)
            {
                if (i.Kind != Thing.Battery) continue;
                HangarItem battery = i;
                Add(screens, parts, "scr_batt", i.Shown, s => s.Cells(4, 2, 34, 11, battery.Charge, battery.Charge < 1f ? PixelScreen.Amber : PixelScreen.Green));
            }
        }

        // The same screens as in Play, with what they show when the game starts. For LLASO > Transform to Play Mode.
        public static void ShowInScene(PlayLook look)
        {
            GameObject g = GameObject.Find(RootName);
            HangarParts parts = g != null ? HangarParts.Load(g.transform) : null;
            if (parts == null) return;
            var made = new List<Live>();
            MakeScreens(g.transform, parts, made);
            foreach (Live l in made) Draw(l);
            look.After(() => StopScreens(made));
        }

        static void StopScreens(List<Live> all) { foreach (Live l in all) l.on.Remove(); }

        static void Add(List<Live> all, HangarParts parts, string picture, Transform place, Action<PixelScreen> draw)
        {
            HangarParts.Picture p = parts.Screen(picture);
            if (p == null || place == null) return;
            PixelScreen s = new PixelScreen(p).On(place, picture);
            if (s.Used) all.Add(new Live { on = s, draw = draw });
            else s.Remove();
        }

        static void MakeScreens(Transform hangar, HangarParts parts, List<Live> all)
        {
            Transform walls = hangar.Find("ControlDesk");
            Add(all, parts, "scr_crew", walls, DrawCrew);
            Add(all, parts, "scr_map", walls, DrawMap);
            Add(all, parts, "scr_power", walls, DrawPower);
            foreach (string n in Crew)
            {
                string name = n;
                Add(all, parts, "scr_" + n.ToLowerInvariant(), hangar.Find("ChargingBays"), s => DrawCharger(s, name));
            }
            Add(all, parts, "scr_desk_a", hangar, s => { HangarRobot r = Shown(Mathf.FloorToInt(Time.time / 4f)); s.Box(0, 6, 64, 30, PixelScreen.Ink); s.Middle(r != null ? r.Name : "READY", 32, 13, PixelScreen.White); s.Box(6, 24, 52, 6, PixelScreen.Track); s.Box(6, 24, Mathf.RoundToInt(52 * LevelOf(r)), 6, ColorOf(r)); });
            Add(all, parts, "scr_desk_b", hangar, DrawLine);
            Add(all, parts, "scr_desk_c", hangar, s => { for (int i = 0; i < 5; i++) { HangarRobot r = Crewman(Crew[i]); s.Box(34, 9 + i * 5, 25, 3, PixelScreen.Track); s.Box(34, 9 + i * 5, Mathf.RoundToInt(25 * LevelOf(r)), 3, ColorOf(r)); } });
            Add(all, parts, "scr_upgrade", hangar.Find("Upgrades"), DrawConsole);
            Add(all, parts, "sign_repair", hangar.Find("RepairDock"), DrawSign);
        }

        // ---------------------------------------------------------------- drawing

        void DrawScreens()
        {
            if (Time.time >= nextSample)
            {
                nextSample = Time.time + 5f;
                float all = 0f;
                foreach (HangarRobot r in Robots) all += r.Level;
                history.Add(Robots.Count > 0 ? all / Robots.Count : 1f);
                if (history.Count > 60) history.RemoveAt(0);
            }
            if (screens.Count == 0 || Time.time < nextDraw || !InHangar(45f)) return;
            nextDraw = Time.time + 0.4f / screens.Count;                // one at a time, so no frame has all the work
            nextScreen = (nextScreen + 1) % screens.Count;
            Draw(screens[nextScreen]);
        }

        static void Draw(Live l)
        {
            l.on.Begin();
            l.draw(l.on);
            l.on.Show();
        }

        // Before the game runs there are no robots to ask: then everything is full and ready.
        static HangarRobot Crewman(string name) { return Instance != null ? Instance.Robots.Find(r => r.Name == name) : null; }
        static HangarRobot Shown(int turn) { return Instance != null && Instance.Robots.Count > 0 ? Instance.Robots[turn % Instance.Robots.Count] : null; }
        static float LevelOf(HangarRobot r) { return r != null ? r.Level : 1f; }
        static Color32 ColorOf(HangarRobot r) { return r == null ? PixelScreen.Green : r.Broken ? PixelScreen.Red : r.Low || r.Level < 0.2f ? PixelScreen.Amber : r.Color; }

        // At most eight letters.
        static string Word(HangarRobot r)
        {
            if (r == null) return "READY";
            Job j = Instance.JobOf(r);
            if (r.Broken) return Instance.AtDock(r) ? "REPAIR" : "BROKEN";
            if (r.Steered) return "STEERED";
            if (j != null) return j.here ? j.doing : "COMING";
            return r.Charging ? "CHARGING" : r.Low ? "LOW" : "READY";
        }

        static Color32 LampOf(HangarRobot r)
        {
            string w = Word(r);
            return w == "BROKEN" || w == "REPAIR" ? PixelScreen.Red : w == "READY" ? PixelScreen.Green : PixelScreen.Amber;
        }

        static void DrawCrew(PixelScreen s)
        {
            for (int i = 0; i < Crew.Length; i++)
            {
                HangarRobot r = Crewman(Crew[i]);
                int x = 5 + i * 59;
                s.Cells(x + 8, 88, 34, 14, LevelOf(r), ColorOf(r));
                s.Ball(x + 48, 26, 2, LampOf(r));
                s.Middle(Word(r), x + 27, 106, r == null || Word(r) == "READY" ? PixelScreen.Soft : LampOf(r));
            }
        }

        static void DrawCharger(PixelScreen s, string name)
        {
            HangarRobot r = Crewman(name);
            float level = LevelOf(r);
            if (r != null && r.Charging) level = Mathf.Repeat(Time.time * 1.5f, 1f) * (1f - level) + level;        // fills up while it charges
            Cells(s, level, ColorOf(r));
        }

        static void Cells(PixelScreen s, float level, Color32 c) { s.Cells(9, 58, 43, 17, level, c); }

        // The hangar from above, with the robots that are in it. The main hall is on the left.
        static void DrawMap(PixelScreen s)
        {
            if (Instance == null) return;
            s.Box(64, 18, 14, 34, PixelScreen.Ink);                     // the four bays, exactly where they are
            foreach (HangarRobot r in Instance.Robots)
            {
                Transform bay = Instance.hangar.Find("RobotSpots/Spot_" + r.Name);
                if (bay != null && bay.localPosition.x < -30f) s.Box(66, Mathf.RoundToInt(Mathf.Lerp(19f, 112f, Mathf.InverseLerp(7.25f, 46.35f, bay.localPosition.z))) - 3, 12, 7, r.Color);
            }
            foreach (HangarRobot r in Instance.Robots)
            {
                Vector3 at = Instance.hangar.InverseTransformPoint(r.Position);
                float u = Mathf.InverseLerp(-22.25f, -37.55f, at.x), v = Mathf.InverseLerp(7.25f, 46.35f, at.z);
                if (at.x > -22.25f || at.x < -37.55f || at.z < 7.25f || at.z > 46.35f) continue;
                int x = Mathf.RoundToInt(Mathf.Lerp(25f, 77f, u)), y = Mathf.RoundToInt(Mathf.Lerp(19f, 112f, v));
                s.Box(x - 4, y - 5, 9, 11, PixelScreen.White);
                s.Box(x - 3, y - 4, 7, 9, PixelScreen.Ink);
                s.Text(r.Name.Substring(0, 1), x - 2, y - 3, r.Color);
            }
        }

        static void DrawPower(PixelScreen s)
        {
            s.Box(4, 58, 92, 55, PixelScreen.Ink);
            for (int i = 0; i < 5; i++)
            {
                HangarRobot r = Crewman(Crew[i]);
                int h = Mathf.RoundToInt(42 * LevelOf(r));
                s.Box(8 + i * 18, 60, 13, 42, PixelScreen.Track);
                s.Box(8 + i * 18, 102 - h, 13, h, ColorOf(r));
                s.Text(Crew[i].Substring(0, 1), 12 + i * 18, 105, PixelScreen.Soft);
            }
        }

        // The power of the whole crew over the last five minutes.
        static void DrawLine(PixelScreen s)
        {
            s.Box(0, 7, 64, 29, PixelScreen.Ink);
            List<float> h = Instance != null ? Instance.history : null;
            int n = h != null ? h.Count : 0, before = 0;
            for (int x = 0; x < 60; x++)
            {
                int i = n - 60 + x, y = 32 - Mathf.RoundToInt(22 * (i >= 0 ? h[i] : n > 0 ? h[0] : 1f));
                s.Box(2 + x, x == 0 ? y : Mathf.Min(before, y), 1, x == 0 ? 2 : Mathf.Abs(before - y) + 2, PixelScreen.Purple);
                before = y;
            }
        }

        // The research points that can be spent.
        static void DrawConsole(PixelScreen s)
        {
            s.Box(0, 0, 48, 32, PixelScreen.Ink);
            for (int i = 0; i < 9; i++)
            {
                int half = 4 - Mathf.Abs(4 - i);
                s.Box(24 - half, 2 + i, half * 2 + 1, 1, PixelScreen.Purple);
                s.Box(24 - half, 2 + i, half, 1, PixelScreen.White);
            }
            s.Middle(Instance != null && Instance.Unlimited ? "MAX" : (Instance != null ? Instance.Points : 0).ToString(), 24, 15, PixelScreen.White, 2);
        }

        static void DrawSign(PixelScreen s)
        {
            if (Instance == null) return;
            Job j = Instance.machines[(int)Where.Dock].job;
            HangarRobot broken = Instance.Robots.Find(Instance.AtDock);
            if (broken == null && (j == null || !j.here)) return;
            HangarRobot r = broken ?? j.robot;
            float part = broken != null ? RobotLink.RepairProgress : Mathf.Clamp01(j.clock / j.seconds);
            s.Box(2, 2, 172, 24, PixelScreen.Ink);
            s.Middle(broken != null ? r.Name + " NEEDS: " + Needs(r) : r.Name + ": " + j.doing, 88, 5, PixelScreen.White);
            s.Box(10, 16, 156, 7, PixelScreen.Track);
            s.Box(10, 16, Mathf.RoundToInt(156 * part), 7, broken != null ? PixelScreen.Amber : PixelScreen.Green);
        }
    }
}
