using System.Collections.Generic;
using LLASO.Sorting;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LLASO.Finish
{
    // MISSION COMPLETE, with the final time in the middle and confetti in the team's colors.
    public class WinScreen
    {
        const float W = 1920f, H = 1080f, PanelW = 1120f, PanelH = 830f;
        const int OnTop = 1100;                 // above the tablet's pop-up (1000)
        const int Pieces = 90;

        class Piece { public RectTransform on; public float x, speed, shift, swing, spin; }

        readonly GameObject root;
        readonly RectTransform frame;
        readonly TextMeshProUGUI time, items, score, balance;
        readonly List<Piece> confetti = new List<Piece>();
        float openedAt;

        public WinScreen(Transform parent, TMP_FontAsset font, UnityEngine.Events.UnityAction close)
        {
            root = new GameObject("Win Screen (made in Play)", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = OnTop;
            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(W, H);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            root.AddComponent<GraphicRaycaster>();

            Image shade = Look.Box("Shade", root.transform, 0f, 0f, 0f, 0f, new Color(0.03f, 0.02f, 0.07f, 0.8f));
            shade.raycastTarget = true;                                         // no clicks on what is behind it
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            shade.rectTransform.sizeDelta = Vector2.zero;

            Color[] colors = { Look.Purple, Look.Blue, Look.Green, Color.white };
            var random = new System.Random(379);
            for (int i = 0; i < Pieces; i++)
            {
                float size = 12f + (float)random.NextDouble() * 16f;
                Piece p = new Piece
                {
                    on = Look.Box("Confetti", root.transform, 0f, 0f, size, size * 0.6f, colors[i % colors.Length]).rectTransform,
                    x = (float)random.NextDouble(), speed = 130f + (float)random.NextDouble() * 170f, shift = (float)random.NextDouble() * 1400f,
                    swing = 20f + (float)random.NextDouble() * 40f, spin = -160f + (float)random.NextDouble() * 320f,
                };
                p.on.pivot = new Vector2(0.5f, 0.5f);
                p.on.anchorMin = p.on.anchorMax = new Vector2(p.x, 1f);         // over the whole width, also on a wide screen
                confetti.Add(p);
            }

            frame = Look.Box("Frame", root.transform, 0f, 0f, PanelW + 16f, PanelH + 16f, Look.Purple).rectTransform;
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0.5f, 0.5f);
            frame.anchoredPosition = Vector2.zero;
            Transform panel = Look.Box("Panel", frame, 8f, 8f, PanelW, PanelH, Look.Black).transform;
            Look.Box("Top", panel, 0f, 0f, PanelW, 150f, Look.Purple);
            Look.Text("Title", panel, font, 0f, 0f, PanelW, 150f, "MISSION COMPLETE", 130f, Color.white, TextAlignmentOptions.Center);
            Look.Text("Next", panel, font, 0f, 172f, PanelW, 66f, "Next stop: the Moon", 58f, Look.Soft, TextAlignmentOptions.Center);
            Transform box = Look.Box("Time Box", panel, 140f, 262f, PanelW - 280f, 246f, Look.Panel).transform;
            Look.Text("Final Time", box, font, 0f, 14f, PanelW - 280f, 56f, "FINAL TIME", 54f, Look.Soft, TextAlignmentOptions.Center);
            time = Look.Text("Time", box, font, 0f, 64f, PanelW - 280f, 170f, "", 180f, Look.Green, TextAlignmentOptions.Center);
            score = Look.Text("Score", panel, font, 0f, 520f, PanelW, 76f, "", 70f, Look.Green, TextAlignmentOptions.Center);
            items = Look.Text("Items", panel, font, 0f, 600f, PanelW, 56f, "", 48f, Color.white, TextAlignmentOptions.Center);
            balance = Look.Text("Balance", panel, font, 0f, 652f, PanelW, 50f, "", 42f, Look.Soft, TextAlignmentOptions.Center);

            Image image = Look.Box("Keep Playing", panel, (PanelW - 420f) / 2f, 716f, 420f, 92f, Look.Blue);
            image.raycastTarget = true;
            Button b = image.gameObject.AddComponent<Button>();
            b.targetGraphic = image;
            Navigation n = b.navigation;
            n.mode = Navigation.Mode.None;
            b.navigation = n;
            ColorBlock c = b.colors;
            c.normalColor = c.selectedColor = c.disabledColor = Color.white;
            c.highlightedColor = new Color(0.82f, 0.82f, 0.82f);
            c.pressedColor = new Color(0.6f, 0.6f, 0.6f);
            b.colors = c;
            b.onClick.AddListener(close);
            Look.Text("Text", image.transform, font, 0f, 0f, 420f, 92f, "Keep playing", 64f, Color.white, TextAlignmentOptions.Center);
            root.SetActive(false);
        }

        public void Show(string finalTime, int shipped, int needed, int points, int forBalance)
        {
            time.text = finalTime;
            score.text = "SCORE " + points + " / 100";
            items.text = shipped >= needed ? "All " + needed + " items are packed and loaded" : shipped + " of " + needed + " items are on board";
            balance.text = forBalance >= 10 ? "Left and right are balanced: +10" : forBalance > 0 ? "Left and right are nearly balanced: +" + forBalance : "One side is too heavy: no balance bonus";
            openedAt = Time.unscaledTime;
            root.SetActive(true);
            Move();
        }

        public void Hide() { root.SetActive(false); }

        // Every frame while it is open.
        public void Move()
        {
            float t = Time.unscaledTime - openedAt, k = Mathf.Clamp01(t / 0.3f);
            frame.localScale = Vector3.one * Mathf.Lerp(0.8f, 1f, 1f - (1f - k) * (1f - k));
            foreach (Piece p in confetti)
            {
                p.on.anchoredPosition = new Vector2(Mathf.Sin(t * 1.7f + p.shift) * p.swing, 40f - Mathf.Repeat(t * p.speed + p.shift, 1400f));
                p.on.localRotation = Quaternion.Euler(0f, 0f, p.shift + t * p.spin);
            }
        }
    }
}
