using System;
using System.Collections.Generic;
using LLASO.Robots;
using LLASO.Sorting;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LLASO.RobotHangar
{
    // The desks' screens with buttons, and what is kept in the saved game.
    public partial class HangarStations
    {
        HangarPanel panel;
        int closedFrame = -1;
        float openedAt, nextRefresh;
        readonly List<Behaviour> lookedAway = new List<Behaviour>();

        void OpenPanel(string title, Func<string> under, Func<List<HangarPanel.Row>> rows)
        {
            if (panel == null) panel = new HangarPanel(home, Font);
            shown = () => panel.Show(title, under, rows(), ClosePanel);
            OpenScreen();
        }

        TMP_FontAsset Font { get { return AlphaStation.Instance != null ? AlphaStation.Instance.font : null; } }

        // Draws it, and the player stands still with the mouse free.
        void OpenScreen()
        {
            shown();
            if (PanelOpen) return;
            PanelOpen = true;
            openedAt = Time.unscaledTime;
            TabletToggle tablet = FindFirstObjectByType<TabletToggle>();
            if (tablet != null) tablet.SetOut(false);
            if (focus != null) focus.ToolsOff();
            AIHelper.IsChatOpen = true;                     // the team's switch for "no walking and no keys now"
            foreach (Behaviour b in FindObjectsByType<Behaviour>(FindObjectsSortMode.None))
                if (b.enabled && b.GetType().Name == "CinemachineInputAxisController") { b.enabled = false; lookedAway.Add(b); }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        Action shown;                                       // draws the open panel again, after a button changed something

        void PanelKeys()
        {
            Prompt = "";
            act = null;
            if (tabletPage && !PlayerBuffs.Loved) { ClosePanel(); return; }
            Keyboard k = Keyboard.current;
            if (k != null && (k.escapeKey.wasPressedThisFrame || (k.eKey.wasPressedThisFrame && Time.unscaledTime > openedAt + 0.25f))) { ClosePanel(); return; }
            bool tree = research != null && research.IsOpen;
            if (tree) research.Move();
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 0.25f;
            if (tree) research.Refresh(); else panel.Refresh();
        }

        public void ClosePanel()
        {
            if (!PanelOpen) return;
            PanelOpen = tabletPage = false;
            closedFrame = Time.frameCount;
            if (panel != null) panel.Hide();
            if (research != null && research.IsOpen)
            {
                research.Hide();
                Celebrate();
            }
            foreach (Behaviour b in lookedAway) if (b != null) b.enabled = true;
            lookedAway.Clear();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        // Not in the same frame, or the player's hands would react to the same E.
        void GiveKeysBack()
        {
            closedFrame = -1;
            AIHelper.IsChatOpen = false;
            if (focus != null) focus.ToolsOn();
        }

        HangarPanel.Row RowOf(HangarRobot r, Func<string> words) { return new HangarPanel.Row { name = r.Name, color = r.Color, words = words }; }

        // ---------------------------------------------------------------- the saved game (kept with the robots' training)

        [Serializable] class Kept { public string name, purple = "", hull = "", hat = "", bow = ""; }
        [Serializable] class Saved { public int best, bonus, inspected, gift; public bool unlimited; public List<string> research = new List<string>(), off = new List<string>(), back = new List<string>(), free = new List<string>(); public int early; public List<Kept> robots = new List<Kept>(); }

        string Write()
        {
            var s = new Saved { best = best, bonus = bonus, inspected = inspected, gift = gift, unlimited = unlimited, research = new List<string>(known), off = new List<string>(off), back = new List<string>(waiting), free = new List<string>(free), early = early };
            foreach (HangarRobot r in Robots)
                s.robots.Add(new Kept { name = r.Name, purple = r.Purple, hull = r.Hull, hat = r.Hat != null ? r.Hat.Key : "", bow = r.Bow != null ? r.Bow.Key : "" });
            return JsonUtility.ToJson(s);
        }

        // Empty for a robot crew that starts all over.
        void ReadSaved(string text)
        {
            Saved s = string.IsNullOrEmpty(text) ? new Saved() : JsonUtility.FromJson<Saved>(text);
            StopJobs();
            PutBack();
            foreach (HangarItem i in Items) if (i.On != null) i.PutBack();
            foreach (HangarRobot r in Robots)
            {
                Kept k = s.robots.Find(x => x.name == r.Name) ?? new Kept();
                foreach (HangarItem i in Items) if (i.On == null && ((i.Kind == Thing.Hat && i.Key == k.hat) || (i.Kind == Thing.Bow && i.Key == k.bow))) Dress(r, i);
                bool other = r.Purple != k.purple || r.Hull != k.hull;
                r.Purple = k.purple;
                r.Hull = k.hull;
                if (other) StartCoroutine(r.Paint.Apply(ColorOf(r.Purple), ColorOf(r.Hull)));
            }
            unlimited = s.unlimited;
            SetResearch(s.best, s.bonus, s.inspected, s.gift, s.research, s.off, s.back, s.free, s.early);
        }
    }
}
