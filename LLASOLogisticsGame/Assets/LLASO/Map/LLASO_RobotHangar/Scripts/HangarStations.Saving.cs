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
            if (panel == null) panel = new HangarPanel(home, AlphaStation.Instance != null ? AlphaStation.Instance.font : null);
            shown = () => panel.Show(title, under, rows(), ClosePanel);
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
            Keyboard k = Keyboard.current;
            if (k != null && (k.escapeKey.wasPressedThisFrame || (k.eKey.wasPressedThisFrame && Time.unscaledTime > openedAt + 0.25f))) { ClosePanel(); return; }
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 0.25f;
            panel.Refresh();
        }

        public void ClosePanel()
        {
            if (!PanelOpen) return;
            PanelOpen = false;
            closedFrame = Time.frameCount;
            panel.Hide();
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

        [Serializable] class Kept { public string name, purple = "", hull = "", hat = "", bow = ""; public List<string> modules = new List<string>(); }
        [Serializable] class Saved { public int best; public List<Kept> robots = new List<Kept>(); }

        int best;                                           // the most items that were ever in the container. Earns modules

        string Write()
        {
            var s = new Saved { best = best };
            foreach (HangarRobot r in Robots)
                s.robots.Add(new Kept { name = r.Name, purple = r.Purple, hull = r.Hull, hat = r.Hat != null ? r.Hat.Key : "", bow = r.Bow != null ? r.Bow.Key : "", modules = new List<string>(r.Modules) });
            return JsonUtility.ToJson(s);
        }

        // Empty for a robot crew that starts all over.
        void ReadSaved(string text)
        {
            Saved s = string.IsNullOrEmpty(text) ? new Saved() : JsonUtility.FromJson<Saved>(text);
            StopJobs();
            PutBack();
            best = s.best;
            foreach (HangarItem i in Items) if (i.On != null) i.PutBack();
            foreach (HangarRobot r in Robots)
            {
                Kept k = s.robots.Find(x => x.name == r.Name) ?? new Kept();
                r.Modules.Clear();
                foreach (string m in k.modules) if (Module.Of(m) != null && !r.Has(m) && r.Modules.Count < HangarRobot.Most) r.Modules.Add(m);
                foreach (HangarItem i in Items) if (i.On == null && ((i.Kind == Thing.Hat && i.Key == k.hat) || (i.Kind == Thing.Bow && i.Key == k.bow))) Dress(r, i);
                bool other = r.Purple != k.purple || r.Hull != k.hull;
                r.Purple = k.purple;
                r.Hull = k.hull;
                if (other) StartCoroutine(r.Paint.Apply(ColorOf(r.Purple), ColorOf(r.Hull)));
                r.Tune();
            }
        }
    }
}
