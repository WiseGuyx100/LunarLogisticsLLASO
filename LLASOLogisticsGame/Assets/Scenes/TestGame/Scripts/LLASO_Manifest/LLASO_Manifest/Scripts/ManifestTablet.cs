using System.Collections.Generic;
using LLASO.Orders;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LLASO.Manifest
{
    // M lifts the player's tablet up to read the manifest on its own screen, instead of see-through text on the glasses.
    // It uses the tablet that is already there (TabletToggle, key 2) and only borrows it: the home screen, the full-screen
    // pop-up and the tablet's place in the hand are back as soon as the manifest is put away.
    public class ManifestTablet : MonoBehaviour
    {
        [Header("Filled in by LLASO > Build Manifest Tablet")]
        public TextAsset catalog;
        public TMP_FontAsset font;
        [Tooltip("Drawn on top of everything, so they would show in the middle of the tablet.")]
        public GameObject[] hideWhileReading;

        [Header("Where the tablet is held while reading (from the camera)")]
        public Vector3 readPosition = new Vector3(0f, -0.004f, 0.2f);
        public Vector3 readRotation = new Vector3(5f, 0f, 0f);
        public float raiseSpeed = 9f;
        public float handBob = 1f;                  // gentle breathing movement (0 = off)

        const float CountEvery = 0.5f;              // seconds, only while the manifest is open
        const float RepeatAfter = 0.4f, RepeatEvery = 0.09f;

        TabletToggle toggle;
        TabletUI home;
        ItemInspector inspector;
        ManifestCounts counts;
        ManifestScreen screen;

        bool borrowed;              // from the moment it is lifted until it is completely away
        bool reading;
        Vector3 position;
        Quaternion heldRotation;
        float closedAt, nextCount;

        bool storedPage;
        int group, storedRow;
        int[] row;                  // the picked item, kept for every group
        float nextRepeat;
        string notice;              // answer to F, until something else is picked

        public bool IsReading { get { return reading; } }

        void Start()
        {
            toggle = FindFirstObjectByType<TabletToggle>();
            home = FindFirstObjectByType<TabletUI>();
            inspector = FindFirstObjectByType<ItemInspector>();
            counts = new ManifestCounts(catalog, FindFirstObjectByType<GridContainer>());
            row = new int[counts.groups.Count];
            if (toggle == null || home == null || home.screenGroup == null || row.Length == 0)
            {
                Debug.LogError("Manifest: the tablet or the item catalog is missing. Run LLASO > Build Manifest Tablet again.");
                enabled = false;
                return;
            }
            // The old manifest is switched off, but the cargo screens and the AI helper still read the day from it.
            ManifestManager old = FindFirstObjectByType<ManifestManager>();
            if (old != null && !old.enabled) old.currentDay = old.totalDays;
        }

        void Update()
        {
            // While the player uses the computer the tablet is switched off, and so is this.
            if (toggle.isActiveAndEnabled && GameControls.ManifestPressed())
            {
                if (reading) toggle.SetOut(false);
                else Open();
            }
            if (reading && !TabletToggle.IsOut) Lower();        // M, 2 or the computer
            if (reading) ReadKeys();
        }

        void Open()
        {
            toggle.SetOut(true);
            if (!TabletToggle.IsOut) return;                    // no tablet model in the player's hand
            if (screen == null) screen = new ManifestScreen(home.screenGroup.GetComponent<RectTransform>(), font);
            if (!borrowed) heldRotation = toggle.tablet.transform.localRotation;
            position = toggle.tablet.transform.localPosition;
            borrowed = reading = true;
            notice = null;
            ShowHome(false);
            Count();
            AIHelper.Report("Opened the manifest on the tablet (" + counts.Loaded + " of " + counts.Needed + " needed items are in the cargo container)");
        }

        void Lower()
        {
            reading = false;
            closedAt = Time.unscaledTime;
            foreach (GameObject g in hideWhileReading) if (g != null) g.SetActive(true);
        }

        void ShowHome(bool on)
        {
            home.screenGroup.GetComponent<Canvas>().enabled = on;
            screen.Show(!on);
            if (!on) foreach (GameObject g in hideWhileReading) if (g != null) g.SetActive(false);
        }

        // After TabletToggle has moved the tablet and TabletUI has opened its pop-up.
        void LateUpdate()
        {
            if (!borrowed) return;
            Transform t = toggle.tablet.transform;
            float k = 1f - Mathf.Exp(-raiseSpeed * Time.deltaTime);

            if (reading)
            {
                position = Vector3.Lerp(position, readPosition, k);
                Vector3 bob = new Vector3(Mathf.Sin(Time.time * 0.9f), Mathf.Sin(Time.time * 1.7f), 0f) * (0.0008f * handBob);
                t.localPosition = position + bob;
                t.localRotation = Quaternion.Slerp(t.localRotation, Quaternion.Euler(readRotation), k);
                home.overlayCanvas.enabled = false;
                if (Time.unscaledTime >= nextCount) Count();
                return;
            }

            // Going down: TabletToggle moves it, and the pop-up stays away until it has finished closing.
            bool homeWanted = TabletToggle.IsOut;               // 2 was pressed again on the way down
            if (!homeWanted)
            {
                home.overlayCanvas.enabled = false;
                t.localRotation = Quaternion.Slerp(t.localRotation, heldRotation, k);
                if (toggle.tablet.activeSelf || Time.unscaledTime < closedAt + home.openDuration + 0.1f) return;
            }
            t.localRotation = heldRotation;
            borrowed = false;
            ShowHome(true);
        }

        // ---------------------------------------------------------------- keys

        void ReadKeys()
        {
            if (AIHelper.IsChatOpen) return;
            bool changed = false;

            if (GameControls.SwitchAppPressed()) { storedPage = !storedPage; changed = true; }

            int side = (GameControls.NextPressed() ? 1 : 0) - (GameControls.PreviousPressed() ? 1 : 0);
            int step = Step();
            if (storedPage) step += side;
            else if (side != 0)
            {
                group = (group + side + counts.groups.Count) % counts.groups.Count;
                changed = true;
            }
            if (step != 0)
            {
                if (storedPage) storedRow = Mathf.Clamp(storedRow + step, 0, Mathf.Max(0, Stored().Count - 1));
                else row[group] = Mathf.Clamp(row[group] + step, 0, counts.groups[group].lines.Count - 1);
                changed = true;
            }
            if (changed) notice = null;
            if (GameControls.FindPressed()) { Find(); changed = true; }
            if (changed) Draw();
        }

        // Up and down: arrow keys, D-pad or mouse wheel. The arrows turn a box instead while the player holds one.
        int Step()
        {
            Mouse m = Mouse.current;
            float wheel = m != null ? m.scroll.ReadValue().y : 0f;
            if (wheel != 0f) return wheel > 0f ? -1 : 1;
            if (inspector != null && inspector.heldItem != null) return 0;

            int held = (GameControls.TipDownHeld() ? 1 : 0) - (GameControls.TipUpHeld() ? 1 : 0);
            if (held == 0) { nextRepeat = 0f; return 0; }
            if (nextRepeat == 0f) nextRepeat = Time.unscaledTime + RepeatAfter;
            else if (Time.unscaledTime >= nextRepeat) nextRepeat = Time.unscaledTime + RepeatEvery;
            else return 0;
            return held;
        }

        // F makes the picked item glow through walls (the tracker's glow). F again switches it off.
        void Find()
        {
            ItemTracker tracker = ItemTracker.Instance;
            if (tracker == null) return;
            if (storedPage)
            {
                List<TrackedRecord> stored = Stored();
                if (storedRow < stored.Count) tracker.ToggleHighlight(stored[storedRow].item);
                return;
            }

            Supply supply = counts.groups[group].lines[row[group]].supply;
            if (IsGlowing(supply.id)) { tracker.ClearHighlight(); return; }
            SupplyItem item = counts.Nearest(supply.id, toggle.tablet.transform.position);
            if (item == null) { notice = "There is none to find yet."; return; }
            tracker.ToggleHighlight(item.GetComponent<ItemInfo>());
            AIHelper.Report("Used Find on " + supply.itemName);
        }

        static bool IsGlowing(string id)
        {
            ItemInfo lit = ItemTracker.Instance != null ? ItemTracker.Instance.Highlighted : null;
            SupplyItem item = lit != null ? lit.GetComponent<SupplyItem>() : null;
            return item != null && item.id == id;
        }

        // ---------------------------------------------------------------- showing it

        static List<TrackedRecord> Stored()
        {
            return ItemTracker.Instance != null ? ItemTracker.Instance.GetRecords() : new List<TrackedRecord>();
        }

        void Count()
        {
            nextCount = Time.unscaledTime + CountEvery;
            counts.Refresh();
            Draw();
        }

        void Draw()
        {
            screen.DrawTop(counts, storedPage);
            if (storedPage)
            {
                List<TrackedRecord> stored = Stored();
                storedRow = Mathf.Clamp(storedRow, 0, Mathf.Max(0, stored.Count - 1));
                screen.DrawStored(stored, storedRow);
                return;
            }
            ManifestLine line = counts.groups[group].lines[row[group]];
            screen.DrawChecklist(counts, group, row[group], notice ?? (IsGlowing(line.supply.id) ? "It is glowing now. Follow the light." : WhatToDo(line)));
        }

        // The one sentence that says what is still missing.
        public static string WhatToDo(ManifestLine l)
        {
            if (l.Done) return "All loaded. Nothing left to do.";
            int toOrder = l.Needed - l.ordered;
            if (toOrder > 0) return "Order " + toOrder + (l.ordered > 0 ? " more" : "") + " in the shop.";
            int here = Mathf.Min(l.arrived, l.Needed) - l.loaded, ready = Mathf.Min(here, l.arrived - l.toSort - l.loaded);
            if (here > 0 && ready <= 0) return here + (here == 1 ? " has" : " have") + " to go through Alpha first.";
            here = ready;
            if (here > 0) return "Bring " + here + (l.loaded > 0 ? " more" : "") + " to the cargo container.";
            return (l.Needed - l.arrived) + " still on the way.";
        }
    }
}
