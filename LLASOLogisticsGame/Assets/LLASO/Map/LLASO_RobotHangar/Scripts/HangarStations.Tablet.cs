using LLASO.Manifest;
using LLASO.Robots;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LLASO.RobotHangar
{
    // The research tree on the player's tablet (key 2): its last button, which was the empty Notepad. 4 opens it at once, or the arrow
    // keys pick it and Enter opens it. The tablet itself is not changed in the scene, only its button while the game plays.
    public partial class HangarStations
    {
        const string AppName = "Robot Research", AppWords = "Upgrade the robots";

        TabletUI tabletHome;
        ManifestTablet manifest;
        int appTile = -1;

        void TabletButton()
        {
            tabletHome = FindFirstObjectByType<TabletUI>();
            manifest = FindFirstObjectByType<ManifestTablet>();
            if (tabletHome == null || tabletHome.overlayTiles == null || tabletHome.overlayTiles.Length == 0) return;
            appTile = tabletHome.overlayTiles.Length - 1;
            Dress(tabletHome.overlayTiles);
            Dress(tabletHome.screenTiles);
        }

        void TabletKeys()
        {
            Keyboard k = Keyboard.current;
            if (k == null || !TabletToggle.IsOut || AIHelper.IsChatOpen || (manifest != null && manifest.IsReading)) return;
            HintWords();
            if (PlayerBuffs.Loved && (k.digit5Key.wasPressedThisFrame || k.numpad5Key.wasPressedThisFrame))
            {
                if (CanUse()) OpenBuffs(); else Tell("Free your hands first, then open Charlie's buffs.", 4f);
                return;
            }
            if (appTile < 0) return;
            bool number = k.digit4Key.wasPressedThisFrame || k.numpad4Key.wasPressedThisFrame;
            bool picked = tabletHome.HoverIndex == appTile && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame);
            if (!number && !picked) return;
            if (CanUse()) OpenResearch();
            else Tell("Free your hands first, then open the research.", 4f);
        }

        readonly System.Collections.Generic.List<TextMeshProUGUI> hints = new System.Collections.Generic.List<TextMeshProUGUI>();

        void HintWords()
        {
            string words = "Press 4 for " + AppName + (PlayerBuffs.Loved ? ", 5 for Charlie's Buffs" : "") + ", 2 to put the tablet away";
            foreach (TextMeshProUGUI t in hints) if (t != null && t.text != words) t.text = words;
        }

        // The last button of one of the tablet's two screens.
        void Dress(TabletTileFx[] tiles)
        {
            TabletTileFx tile = tiles != null && tiles.Length > appTile ? tiles[appTile] : null;
            if (tile == null) return;
            foreach (TextMeshProUGUI t in tile.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (t.name == "Name") t.text = AppName;
                if (t.name == "Description") t.text = AppWords;
            }
            Transform hint = tile.transform.parent.Find("Hint");
            TextMeshProUGUI words = hint != null ? hint.GetComponent<TextMeshProUGUI>() : null;
            if (words != null) hints.Add(words);
            HintWords();

            Transform icon = tile.iconHolder;
            if (icon == null) return;
            foreach (Transform old in icon) old.gameObject.SetActive(false);
            // A small tree, in the black and yellow of the other icons. The lines grow while the button is lit, like the Notepad's did.
            Color black = new Color32(11, 11, 16, 255), yellow = new Color32(255, 200, 61, 255);
            Vector2 root = new Vector2(-46f, 0f);
            Vector2[] ends = { new Vector2(44f, 48f), new Vector2(44f, 0f), new Vector2(44f, -48f) };
            tile.lines = new RectTransform[ends.Length];
            for (int i = 0; i < ends.Length; i++)
            {
                Vector2 way = ends[i] - root;
                RectTransform line = Shape("Line", icon, root, new Vector2(way.magnitude, 10f), black, 5);
                line.pivot = new Vector2(0f, 0.5f);
                line.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg);
                tile.lines[i] = line;
            }
            Shape("Root", icon, root, new Vector2(54f, 54f), black, 14);
            Shape("Root Light", icon, root, new Vector2(20f, 20f), yellow, 6);
            foreach (Vector2 e in ends)
            {
                Shape("Upgrade", icon, e, new Vector2(38f, 38f), black, 11);
                Shape("Light", icon, e, new Vector2(12f, 12f), yellow, 4);
            }
        }

        static RectTransform Shape(string name, Transform parent, Vector2 at, Vector2 size, Color color, int round)
        {
            GameObject g = new GameObject(name, typeof(RectTransform));
            g.layer = parent.gameObject.layer;
            RectTransform r = (RectTransform)g.transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = at;
            r.sizeDelta = size;
            Image i = g.AddComponent<Image>();
            i.sprite = TabletRoundedImage.Get(round);
            i.type = Image.Type.Sliced;
            i.color = color;
            i.raycastTarget = false;
            return r;
        }
    }
}
