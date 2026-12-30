using System.Collections.Generic;
using LLASO.Orders;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LLASO.Manifest
{
    // Draws the manifest on the tablet's screen. Everything is measured from the top left of a 1920 x 1193 screen.
    // A solid block behind a number means that this step is finished, so it can be read without telling colors apart.
    public class ManifestScreen
    {
        const int Rows = 9, StoredRows = 12;
        const float Rail = 470f, TableX = 494f, RowH = 62f, RowGap = 4f, ColumnW = 134f, FirstColumn = 706f, BarX = 152f, BarW = 176f, TotalW = 730f;

        static readonly Color Purple = new Color32(141, 58, 219, 255);      // the Pixel Packers colors
        static readonly Color Blue = new Color32(27, 81, 223, 255);
        static readonly Color Green = new Color32(10, 214, 0, 255);
        static readonly Color Black = new Color32(8, 7, 14, 255);
        static readonly Color Panel = new Color32(26, 22, 44, 255);
        static readonly Color DeepPurple = new Color32(84, 28, 138, 255);
        static readonly Color Soft = new Color32(196, 184, 226, 255);
        static readonly Color Faint = new Color32(134, 124, 166, 255);
        static readonly Color Warning = new Color32(255, 128, 120, 255);
        static readonly string[] Columns = { "NEEDED", "ORDERED", "ARRIVED", "PACKED", "LOADED" };

        class DayTab { public Image back, ready, loaded; public TextMeshProUGUI name, count; }
        class Row { public GameObject root; public Image back, kind; public TextMeshProUGUI name; public Image[] block; public TextMeshProUGUI[] number; }
        class StoredRow { public GameObject root; public Image back; public TextMeshProUGUI name, place, state; }

        readonly TMP_FontAsset font;
        readonly GameObject root, checklist, stored;
        readonly Image[] tabBack = new Image[2];
        readonly TextMeshProUGUI[] tabText = new TextMeshProUGUI[2];
        readonly TextMeshProUGUI total, time, listTitle, itemName, itemPlace, itemContents, itemToDo, storedEmpty, storedMore, keys;
        readonly Image totalBar, scrollThumb;
        readonly GameObject scroll;
        readonly List<DayTab> days = new List<DayTab>();
        readonly Row[] rows = new Row[Rows];
        readonly StoredRow[] storedRows = new StoredRow[StoredRows];
        readonly Transform dayParent;
        int firstRow, firstStored, shownDay = -1;

        public ManifestScreen(RectTransform like, TMP_FontAsset font)
        {
            this.font = font;
            root = new GameObject("Manifest Canvas (made in Play)", typeof(RectTransform));
            root.layer = like.gameObject.layer;
            RectTransform r = (RectTransform)root.transform;
            r.SetParent(like.parent, false);
            root.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            r.sizeDelta = like.sizeDelta;
            r.localPosition = like.localPosition;
            r.localRotation = like.localRotation;
            r.localScale = like.localScale;
            float h = like.sizeDelta.y;

            Box("Background", r, 0f, 0f, 1920f, h, Black);
            Box("Top", r, 0f, 0f, 1920f, 112f, Purple);
            Text("Title", r, 44f, 0f, 800f, 112f, "CARGO MANIFEST", 84f, Color.white);
            for (int i = 0; i < 2; i++)
            {
                tabBack[i] = Box("Tab", r, 1130f + i * 385f, 20f, 365f, 72f, DeepPurple);
                tabText[i] = Text("Text", tabBack[i].transform, 0f, 0f, 365f, 72f, i == 0 ? "CHECKLIST" : "STORED ITEMS", 48f, Color.white, TextAlignmentOptions.Center);
            }
            total = Text("Total", r, 44f, 124f, 640f, 84f, "", 60f, Color.white);
            Box("Total Bar", r, 700f, 146f, TotalW, 40f, Panel);
            totalBar = Box("Total Fill", r, 700f, 146f, 0f, 40f, Green);
            time = Text("Time", r, 1456f, 124f, 420f, 84f, "", 60f, LLASO.Finish.MissionFinish.Red, TextAlignmentOptions.MidlineRight);
            keys = Text("Keys", r, 44f, h - 72f, 1832f, 62f, "", 42f, Soft);

            // ---- checklist
            checklist = Page("Checklist", r, h);
            Transform c = checklist.transform;
            dayParent = c;
            listTitle = Text("Item", c, TableX + 22f, 226f, 660f, 56f, "", 48f, Color.white);
            for (int i = 0; i < Columns.Length; i++)
                Text(Columns[i], c, TableX + FirstColumn + i * ColumnW, 226f, ColumnW, 56f, Columns[i], 40f, i == 3 && !ManifestCounts.Packing ? Faint : Soft, TextAlignmentOptions.Center);
            for (int i = 0; i < Rows; i++)
            {
                Row w = rows[i] = new Row { block = new Image[Columns.Length], number = new TextMeshProUGUI[Columns.Length] };
                w.back = Box("Row", c, TableX, 286f + i * (RowH + RowGap), 1386f, RowH, Panel);
                w.root = w.back.gameObject;
                w.kind = Box("Kind", w.root.transform, 0f, 0f, 16f, RowH, Soft);
                w.name = Text("Name", w.root.transform, 32f, 0f, FirstColumn - 40f, RowH, "", 48f, Color.white);
                for (int k = 0; k < Columns.Length; k++)
                {
                    w.block[k] = Box("Block", w.root.transform, FirstColumn + k * ColumnW + 24f, 8f, ColumnW - 48f, RowH - 16f, Green);
                    w.number[k] = Text("Number", w.root.transform, FirstColumn + k * ColumnW, 0f, ColumnW, RowH, "", 50f, Color.white, TextAlignmentOptions.Center);
                }
            }
            float listH = Rows * (RowH + RowGap) - RowGap;
            Image track = Box("Scroll", c, 1886f, 286f, 12f, listH, Panel);
            scroll = track.gameObject;
            scrollThumb = Box("Thumb", track.transform, 0f, 0f, 12f, listH, Soft);

            Image detail = Box("Detail", c, TableX, 292f + listH, 1404f, h - 80f - (292f + listH), Panel);
            Box("Edge", detail.transform, 0f, 0f, 10f, h - 80f - (292f + listH), Purple);
            itemName = Text("Name", detail.transform, 34f, 8f, 900f, 60f, "", 56f, Color.white);
            itemPlace = Text("Place", detail.transform, 940f, 8f, 440f, 60f, "", 42f, Soft, TextAlignmentOptions.MidlineRight);
            itemContents = Text("Contents", detail.transform, 34f, 66f, 1346f, 50f, "", 38f, Soft);
            itemContents.overflowMode = TextOverflowModes.Ellipsis;
            itemToDo = Text("To Do", detail.transform, 34f, 122f, 1346f, 64f, "", 54f, Green);

            // ---- stored items
            stored = Page("Stored", r, h);
            Transform s = stored.transform;
            Text("Item", s, 44f, 226f, 500f, 56f, "ITEM", 42f, Soft);
            Text("Place", s, 860f, 226f, 500f, 56f, "PLACE", 42f, Soft);
            for (int i = 0; i < StoredRows; i++)
            {
                StoredRow w = storedRows[i] = new StoredRow();
                w.back = Box("Row", s, 24f, 286f + i * (RowH + RowGap), 1872f, RowH, Panel);
                w.root = w.back.gameObject;
                w.name = Text("Name", w.root.transform, 20f, 0f, 800f, RowH, "", 48f, Color.white);
                w.place = Text("Place", w.root.transform, 836f, 0f, 620f, RowH, "", 48f, Color.white);
                w.state = Text("State", w.root.transform, 1452f, 0f, 400f, RowH, "", 44f, Color.white, TextAlignmentOptions.MidlineRight);
                w.name.overflowMode = w.place.overflowMode = TextOverflowModes.Ellipsis;
            }
            storedMore = Text("More", s, 1300f, 226f, 576f, 56f, "", 42f, Soft, TextAlignmentOptions.MidlineRight);
            storedEmpty = Text("Empty", s, 260f, 420f, 1400f, 260f,
                "Nothing stored yet.\nPut an item in the cargo container,\nscan it with Q and store its place with T.", 60f, Soft, TextAlignmentOptions.Center);
        }

        public void Show(bool on) { root.SetActive(on); }

        // ---------------------------------------------------------------- filling it in

        public void DrawTop(ManifestCounts counts, bool storedPage)
        {
            Set(total, counts.Loaded + " of " + counts.Needed + " items loaded");
            Set(time, LLASO.Finish.MissionFinish.Word + LLASO.Finish.MissionFinish.TimeText);
            Width(totalBar, TotalW * Share(counts.Loaded, counts.Needed));
            for (int i = 0; i < 2; i++)
            {
                bool on = (i == 1) == storedPage;
                tabBack[i].color = on ? Color.white : DeepPurple;
                tabText[i].color = on ? Black : Color.white;
            }
            checklist.SetActive(!storedPage);
            stored.SetActive(storedPage);
            Set(keys, storedPage ? "Up / Down  item      F  find it      Tab  checklist      M  close"
                                 : "[  ]  day      Up / Down  item      F  find it      Tab  stored items      M  close");
        }

        public void DrawChecklist(ManifestCounts counts, int day, int picked, string toDo)
        {
            for (int i = 0; i < counts.days.Count; i++)
            {
                if (i == days.Count) days.Add(MakeDay(i, counts.days.Count));
                ManifestDay d = counts.days[i];
                DayTab t = days[i];
                t.back.color = i == day ? Blue : Panel;
                Set(t.name, "DAY " + d.day);
                Set(t.count, d.Loaded ? "LOADED" : d.Ready ? "READY" : d.ready + "/" + d.needed);
                t.count.color = i == day ? Color.white : d.Ready || d.Loaded ? Green : Soft;
                Width(t.ready, BarW * Share(d.ready, d.needed));
                Width(t.loaded, BarW * Share(d.loaded, d.needed));
            }

            ManifestDay shown = counts.days[day];
            List<ManifestLine> lines = shown.lines;
            Set(listTitle, "DAY " + shown.day + ", " + shown.needed + (shown.needed == 1 ? " ITEM" : " ITEMS"));
            if (day != shownDay) { shownDay = day; firstRow = 0; }
            firstRow = Scroll(firstRow, picked, Rows, lines.Count);
            for (int i = 0; i < Rows; i++)
            {
                int n = firstRow + i;
                rows[i].root.SetActive(n < lines.Count);
                if (n < lines.Count) DrawRow(rows[i], lines[n], n == picked);
            }
            scroll.SetActive(lines.Count > Rows);
            float listH = Rows * (RowH + RowGap) - RowGap;
            RectTransform thumb = scrollThumb.rectTransform;
            thumb.sizeDelta = new Vector2(12f, listH * Mathf.Min(1f, (float)Rows / lines.Count));
            thumb.anchoredPosition = new Vector2(0f, -listH * firstRow / lines.Count);

            ManifestLine l = lines[picked];
            Set(itemName, l.supply.itemName);
            Set(itemPlace, l.supply.cold ? "BLUE SECTION, COLD" : l.supply.fragile ? "RED SECTION, FRAGILE" : "RED SECTION");
            Set(itemContents, l.supply.contents);
            Set(itemToDo, toDo);
        }

        void DrawRow(Row w, ManifestLine l, bool picked)
        {
            w.back.color = picked ? Blue : Panel;
            w.kind.color = CargoKind.Of(l.supply).color;         // the color of its CTB
            Set(w.name, l.supply.itemName);
            Set(w.number[0], l.Needed.ToString());
            w.block[0].enabled = false;
            Step(w, 1, l.ordered, l.Needed, picked);
            Step(w, 2, l.arrived, l.Needed, picked);
            if (l.ToPack) Step(w, 3, l.packed, l.Needed, picked);
            else
            {
                w.block[3].enabled = false;
                Set(w.number[3], "-");
                w.number[3].color = picked ? Soft : Faint;
            }
            Step(w, 4, l.loaded, l.Needed, picked);
        }

        static void Step(Row w, int column, int count, int needed, bool picked)
        {
            bool done = count >= needed;
            w.block[column].enabled = done;
            Set(w.number[column], count.ToString());
            w.number[column].color = done ? Black : count > 0 ? Color.white : picked ? Soft : Faint;
        }

        public void DrawStored(List<TrackedRecord> list, int picked)
        {
            firstStored = Scroll(firstStored, picked, StoredRows, list.Count);
            for (int i = 0; i < StoredRows; i++)
            {
                StoredRow w = storedRows[i];
                int n = firstStored + i;
                w.root.SetActive(n < list.Count);
                if (n >= list.Count) continue;
                TrackedRecord r = list[n];
                bool moved = ItemTracker.Instance.CurrentLocation(r) != r.location;
                bool glowing = ItemTracker.Instance.Highlighted == r.item;
                w.back.color = n == picked ? Blue : Panel;
                Set(w.name, r.itemName);
                Set(w.place, r.location);
                Set(w.state, glowing ? "GLOWING" : moved ? "MOVED, RESCAN" : r.wrongZone ? "WRONG ZONE" : "OK");
                w.state.color = glowing || !(moved || r.wrongZone) ? (n == picked ? Color.white : Green) : n == picked ? Color.white : Warning;
            }
            storedEmpty.gameObject.SetActive(list.Count == 0);
            Set(storedMore, list.Count > StoredRows ? (picked + 1) + " of " + list.Count : "");
        }

        // ---------------------------------------------------------------- small helpers

        // Keeps the picked line on the screen, and one more line in the direction it is going.
        static int Scroll(int first, int picked, int visible, int count)
        {
            first = Mathf.Clamp(first, picked - visible + 2, picked - 1);
            return Mathf.Clamp(first, 0, Mathf.Max(0, count - visible));
        }

        static float Share(int part, int whole) { return whole > 0 ? Mathf.Clamp01((float)part / whole) : 0f; }

        static void Set(TextMeshProUGUI t, string text) { if (t.text != text) t.text = text; }

        static void Width(Image bar, float w) { bar.rectTransform.sizeDelta = new Vector2(w, bar.rectTransform.sizeDelta.y); }

        // The bar fills up twice: light while things get ready to load, then green while they are loaded.
        DayTab MakeDay(int i, int count)
        {
            float bottom = 292f + Rows * (RowH + RowGap) - RowGap + 187f, step = (bottom - 226f) / count, h = step - 5f;
            Image back = Box("Day", dayParent, 0f, 226f + i * step, Rail, h, Panel);
            Transform t = back.transform;
            float y = (h - 14f) / 2f;
            Box("Bar", t, BarX, y, BarW, 14f, Black);
            return new DayTab
            {
                back = back,
                name = Text("Name", t, 28f, 0f, 130f, h, "", 44f, Color.white),
                ready = Box("Ready", t, BarX, y, 0f, 14f, Soft),
                loaded = Box("Loaded", t, BarX, y, 0f, 14f, Green),
                count = Text("Count", t, 332f, 0f, 122f, h, "", 40f, Soft, TextAlignmentOptions.MidlineRight),
            };
        }

        GameObject Page(string name, Transform parent, float h)
        {
            GameObject g = new GameObject(name, typeof(RectTransform));
            g.layer = root.layer;
            Place((RectTransform)g.transform, parent, 0f, 0f, 1920f, h);
            return g;
        }

        Image Box(string name, Transform parent, float x, float y, float w, float h, Color color)
        {
            GameObject g = new GameObject(name, typeof(RectTransform));
            g.layer = root.layer;
            Place((RectTransform)g.transform, parent, x, y, w, h);
            Image i = g.AddComponent<Image>();
            i.color = color;
            i.raycastTarget = false;
            return i;
        }

        TextMeshProUGUI Text(string name, Transform parent, float x, float y, float w, float h, string text, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
        {
            GameObject g = new GameObject(name, typeof(RectTransform));
            g.layer = root.layer;
            Place((RectTransform)g.transform, parent, x, y, w, h);
            TextMeshProUGUI t = g.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            t.richText = false;
            t.text = text;
            return t;
        }

        static void Place(RectTransform r, Transform parent, float x, float y, float w, float h)
        {
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
        }
    }
}
