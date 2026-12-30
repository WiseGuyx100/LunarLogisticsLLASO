using LLASO.Sorting;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LLASO.Saving
{
    // The SAVED GAME screen on the office computer, in the same look as Alpha's screen.
    public class SaveScreen
    {
        const float W = 1080f, H = 966f;
        const int OnTop = 950;              // above the computer (900), below the tablet's pop-up (1000)
        static readonly string[] Names = { "Mission", "Alpha", "Bravo", "Delta", "Hotel", "Echo", "Golf", "Bob" };
        const string Mission = "New mission", Everything = "Start all over", Sure = "Sure? Click again";

        readonly GameObject root;
        readonly TMP_FontAsset font;
        readonly TextMeshProUGUI[] lines = new TextMeshProUGUI[Names.Length];
        readonly TextMeshProUGUI mission, everything;
        int asked;                          // which button was clicked once: 1 or 2

        public SaveScreen(Transform parent, TMP_FontAsset font, GameSave save)
        {
            this.font = font;
            root = new GameObject("Saved Game Screen (made in Play)", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = OnTop;
            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            root.AddComponent<GraphicRaycaster>();

            Image shade = Look.Box("Shade", root.transform, 0f, 0f, 0f, 0f, new Color(0f, 0f, 0f, 0.55f));
            shade.raycastTarget = true;                                         // no clicks on what is behind it
            RectTransform s = shade.rectTransform;
            s.anchorMin = Vector2.zero;
            s.anchorMax = Vector2.one;
            s.sizeDelta = Vector2.zero;
            RectTransform f = Look.Box("Frame", root.transform, 0f, 0f, W + 12f, H + 12f, Look.Purple).rectTransform;
            f.anchorMin = f.anchorMax = f.pivot = new Vector2(0.5f, 0.5f);
            f.anchoredPosition = Vector2.zero;
            Transform panel = Look.Box("Panel", f, 6f, 6f, W, H, Look.Black).transform;

            Look.Box("Top", panel, 0f, 0f, W, 96f, Look.Purple);
            Look.Text("Title", panel, font, 36f, 0f, 700f, 96f, "SAVED GAME", 84f, Color.white);
            Clickable("Close", panel, W - 236f, 16f, 216f, 64f, Look.Black, "Esc  close", 42f).onClick.AddListener(save.CloseScreen);

            for (int i = 0; i < lines.Length; i++)
            {
                Transform row = Look.Box("Row", panel, 32f, 114f + i * 72f, W - 64f, 64f, Look.Panel).transform;
                Look.Text("Name", row, font, 24f, 0f, 260f, 64f, Names[i], 50f, Look.Soft);
                lines[i] = Look.Text("Text", row, font, 300f, 0f, W - 388f, 64f, "", 50f, Color.white);
            }

            mission = Choice(panel, 32f, Look.Blue, "The robots keep their training.", () => Click(1, save));
            everything = Choice(panel, 32f + 516f, Look.Purple, "The robots forget everything.", () => Click(2, save));
            root.SetActive(false);
        }

        TextMeshProUGUI Choice(Transform panel, float x, Color color, string what, UnityEngine.Events.UnityAction click)
        {
            Button b = Clickable("Choice", panel, x, 702f, 500f, 140f, color, "", 64f);
            b.onClick.AddListener(click);
            Look.Text("What", panel, font, x, 854f, 500f, 60f, what, 40f, Look.Soft, TextAlignmentOptions.Center);
            return b.GetComponentInChildren<TextMeshProUGUI>(true);
        }

        Button Clickable(string name, Transform parent, float x, float y, float w, float h, Color color, string text, float size)
        {
            Image image = Look.Box(name, parent, x, y, w, h, color);
            image.raycastTarget = true;
            Button b = image.gameObject.AddComponent<Button>();
            b.targetGraphic = image;
            Navigation n = b.navigation;
            n.mode = Navigation.Mode.None;          // or Enter and Space would press the last button again
            b.navigation = n;
            ColorBlock colors = b.colors;
            colors.normalColor = colors.selectedColor = colors.disabledColor = Color.white;
            colors.highlightedColor = new Color(0.82f, 0.82f, 0.82f);
            colors.pressedColor = new Color(0.6f, 0.6f, 0.6f);
            b.colors = colors;
            Look.Text("Text", image.transform, font, 0f, 0f, w, h, text, size, Color.white, TextAlignmentOptions.Center);
            return b;
        }

        void Click(int which, GameSave save)
        {
            if (asked != which) { Ask(which); return; }
            save.NewGame(which == 2);
            Show(save.Summary());
        }

        void Ask(int which)
        {
            asked = which;
            mission.text = which == 1 ? Sure : Mission;
            everything.text = which == 2 ? Sure : Everything;
        }

        public void Show(string[] summary)
        {
            for (int i = 0; i < lines.Length; i++) lines[i].text = summary[i];
            Ask(0);
            root.SetActive(true);
        }

        public void Hide() { root.SetActive(false); }
    }
}
