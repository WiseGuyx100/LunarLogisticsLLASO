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
        int day, storedRow;         // day is a place in counts.days
        int[] row;                  // the picked item, kept for every day
        int currentDay = -1;
        float nextRepeat;
        string notice;              // answer to F, until something else is picked

        public bool IsReading { get { return reading; } }

        void Start()
        {
            toggle = FindFirstObjectByType<TabletToggle>();
            home = FindFirstObjectByType<TabletUI>();
            inspector = FindFirstObjectByType<ItemInspector>();
            counts = new ManifestCounts(catalog, FindFirstObjectByType<GridContainer>());
            row = new int[counts.days.Count];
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
            counts.Refresh();
            GoToCurrentDay();
            Count();
            AIHelper.Report("Opened the manifest on the tablet (" + counts.Loaded + " of " + counts.Needed + " needed items are in the cargo container, " + (counts.DayToPack > 0 ? "day " + counts.DayToPack + " is being packed)" : counts.DayToLoad > 0 ? "day " + counts.DayToLoad + " is being loaded)" : "everything is loaded)"));
        }

        // Opens on the day to work on: the first one that isn't packed, or once all are, the first one that isn't loaded.
        void GoToCurrentDay()
        {
            int now = counts.DayToPack > 0 ? counts.DayToPack : counts.DayToLoad;
            if (now == currentDay) return;                      // still the same one: stay where the player was reading
            currentDay = now;
            if (now > 0) day = counts.days.FindIndex(d => d.day == now);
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
                day = (day + side + counts.days.Count) % counts.days.Count;
                changed = true;
            }
            if (step != 0)
            {
                if (storedPage) storedRow = Mathf.Clamp(storedRow + step, 0, Mathf.Max(0, Stored().Count - 1));
                else row[day] = Mathf.Clamp(row[day] + step, 0, counts.days[day].lines.Count - 1);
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

            ManifestLine line = counts.days[day].lines[row[day]];
            Supply supply = line.supply;
            if (IsGlowing(line)) { tracker.ClearHighlight(); return; }
            SupplyItem item = counts.Nearest(supply.id, line.day, toggle.tablet.transform.position);
            if (item == null) { notice = "There is none to find yet."; return; }
            tracker.ToggleHighlight(item.GetComponentInParent<ItemInfo>(true));        // the CTB, when it is packed
            AIHelper.Report("Used Find on " + supply.itemName);
        }

        static bool IsGlowing(ManifestLine line)
        {
            ItemInfo lit = ItemTracker.Instance != null ? ItemTracker.Instance.Highlighted : null;
            if (lit == null) return false;
            foreach (SupplyItem item in lit.GetComponentsInChildren<SupplyItem>(true)) if (item.id == line.supply.id && (item.Day == 0 || item.Day == line.day)) return true;
            return false;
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
            ManifestLine line = counts.days[day].lines[row[day]];
            screen.DrawChecklist(counts, day, row[day], notice ?? (IsGlowing(line) ? "It is glowing now. Follow the light." : WhatToDo(line, counts.DayToLoad)));
        }

        // The one sentence that says what is still missing. "dayToLoad" is the day that has to go in the container now.
        public static string WhatToDo(ManifestLine l, int dayToLoad)
        {
            if (l.Done) return "All loaded. Nothing left to do.";
            int toOrder = l.Needed - l.ordered, toSort = l.arrived - l.sorted, coming = l.Needed - l.arrived;
            if (toOrder > 0) return "Order " + toOrder + (l.ordered > 0 ? " more" : "") + " in the shop.";
            int toPack = l.ToPack ? l.sorted - l.packed : 0;
            CargoKind kind = CargoKind.Of(l.supply);
            if (toPack > 0) return "Pack " + toPack + (l.packed > 0 ? " more" : "") + " in " + (kind.colorName == "orange" ? "an " : "a ") + kind.colorName + " CTB for day " + l.day + ".";
            if (toSort > 0) return toSort + (toSort == 1 ? " has" : " have") + " to go through Alpha first.";
            if (l.inOpenCtb > 0) return "Close the CTB with " + (l.inOpenCtb == 1 ? "it." : "them.");
            if (coming > 0) return coming + " still on the way.";
            if (l.day != dayToLoad) return "Ready. Day " + dayToLoad + " goes in the container first.";
            if (l.ToPack) return ManifestCounts.OnRack != null ? "Put the CTB on a rolling rack and roll it in." : "Bring the CTB to the cargo container.";
            return "Bring " + (l.Needed - l.loaded) + (l.loaded > 0 ? " more" : "") + (ManifestCounts.OnRack != null ? " to a rolling rack." : " to the cargo container.");
        }
    }
}
