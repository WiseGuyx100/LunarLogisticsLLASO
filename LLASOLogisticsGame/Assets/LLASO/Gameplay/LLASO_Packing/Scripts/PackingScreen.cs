using LLASO.Orders;
using LLASO.Robots;
using LLASO.Sorting;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LLASO.Packing
{
    // The CTB screen between the packing benches: fourteen days, six sizes (and Adaptive with Bravo's upgrade), one color for each kind of cargo, one button.
    public class PackingScreen
    {
        const float W = 1680f, H = 1030f, CardH = 470f, PerMetre = 230f;
        const int OnTop = 950;              // the same height as Alpha's screen

        class Card { public Image back; public TextMeshProUGUI name; public Image rimTop, rimLeft, rimRight; }

        class Tab { public Image ring, top; public TextMeshProUGUI name, left; }

        readonly GameObject root;
        readonly Card[] cards;
        readonly Image hotel;
        readonly TextMeshProUGUI hotelText;
        public bool HasAdaptive { get; private set; }
        readonly Tab[] tabs = new Tab[CargoKind.All.Length - 1];            // all but water and gas, which never go in a CTB
        int picked;
        readonly Image[] dayBack = new Image[MissionDays.Count + 1];
        readonly TextMeshProUGUI[] dayText = new TextMeshProUGUI[MissionDays.Count + 1];
        readonly PackingStation station;
        readonly TextMeshProUGUI says, toPack;

        public int PickedSize { get; private set; }
        public CargoKind PickedCargo { get { return CargoKind.All[picked]; } }
        public int PickedDay { get; private set; }

        public PackingScreen(Transform parent, TMP_FontAsset font, PackingStation station)
        {
            this.station = station;
            PickedDay = MissionDays.Count;
            HasAdaptive = CtbUpgrades.Adaptive;
            cards = new Card[CtbKinds.All.Length + (HasAdaptive ? 1 : 0)];
            float CardW = Mathf.Floor((W - 64f - 14f * (cards.Length - 1)) / cards.Length), small = HasAdaptive ? 32f : 38f;
            root = new GameObject("CTB Screen (made in Play)", typeof(RectTransform));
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

            Image frame = Look.Box("Frame", root.transform, 0f, 0f, W + 12f, H + 12f, Look.Purple);
            RectTransform f = frame.rectTransform;
            f.anchorMin = f.anchorMax = f.pivot = new Vector2(0.5f, 0.5f);
            f.anchoredPosition = Vector2.zero;
            Transform panel = Look.Box("Panel", f, 6f, 6f, W, H, Look.Black).transform;

            Look.Box("Top", panel, 0f, 0f, W, 96f, Look.Purple);
            Look.Text("Title", panel, font, 36f, 0f, 900f, 96f, "PICK A CTB", 84f, Color.white);
            Button close = Clickable(Look.Box("Close", panel, W - 236f, 16f, 216f, 64f, Look.Black));
            Look.Text("Text", close.transform, font, 0f, 0f, 216f, 64f, "Esc  close", 42f, Color.white, TextAlignmentOptions.Center);
            close.onClick.AddListener(station.Close);

            Look.Text("Day", panel, font, 36f, 112f, 110f, 76f, "DAY", 60f, Look.Soft);
            foreach (int d in MissionDays.InOrder)
            {
                int n = d;
                dayBack[d] = Look.Box("Day " + d, panel, 148f + (MissionDays.Count - d) * 108f, 112f, 96f, 76f, Look.Panel);
                Clickable(dayBack[d]).onClick.AddListener(() => PickDay(n));
                dayText[d] = Look.Text("Text", dayBack[d].transform, font, 0f, 0f, 96f, 76f, d.ToString(), 60f, Color.white, TextAlignmentOptions.Center);
            }

            for (int i = 0; i < cards.Length; i++)
            {
                int n = i;
                CtbKind k = CtbKinds.At(i);
                Card c = cards[i] = new Card { back = Look.Box("Size " + k.name, panel, 32f + i * (CardW + 14f), 208f, CardW, CardH, Look.Panel) };
                Clickable(c.back).onClick.AddListener(() => PickSize(n));
                Transform t = c.back.transform;
                Look.Text("Key", t, font, 16f, 6f, 60f, 44f, (i + 1).ToString(), 40f, Look.Soft);

                // seen from the front, all at the same scale. The strip on top is how deep it is.
                float w = k.size.x * PerMetre, h = k.size.y * PerMetre, deep = k.size.z * PerMetre * 0.35f;
                float x = (CardW - w) / 2f, y = 250f - h;
                Look.Box("Lid", t, x + 8f, y - deep, w - 16f, deep, Look.Dim);
                Look.Box("Front", t, x, y, w, h, new Color32(84, 90, 104, 255));
                c.rimTop = Look.Box("Rim", t, x, y, w, 10f, Look.Purple);
                c.rimLeft = Look.Box("Rim", t, x + w * 0.14f, y, 10f, h, Look.Purple);
                c.rimRight = Look.Box("Rim", t, x + w * 0.86f - 10f, y, 10f, h, Look.Purple);

                if (k.adaptive)                                                 // nobody knows how it will look: a white edge and a question mark
                {
                    foreach (Image rim in new[] { c.rimTop, c.rimLeft, c.rimRight }) rim.enabled = false;
                    const float bigger = 34f;
                    Look.Box("Outline", t, x - 4f, y - bigger - 4f, w + 8f, h + bigger + 8f, Color.white);
                    Look.Box("Shaded", t, x, y - bigger, w, h + bigger, new Color32(40, 44, 58, 255));
                    Look.Text("What", t, font, x, y - bigger, w, h + bigger, "?", 92f, Color.white, TextAlignmentOptions.Center);
                }
                c.name = Look.Text("Name", t, font, 0f, 262f, CardW, 90f, k.name, k.adaptive ? 58f : 96f, Color.white, TextAlignmentOptions.Center);
                Look.Text("Size", t, font, 0f, 356f, CardW, 48f, k.adaptive ? "Starts as a 1U" : Cm(k.size.x) + " x " + Cm(k.size.z) + " x " + Cm(k.size.y) + (HasAdaptive ? "" : " cm"), small, Color.white, TextAlignmentOptions.Center);
                Look.Text("Limit", t, font, 0f, 404f, CardW, 48f, k.adaptive ? "never gets full" : "up to " + k.limit.ToString("0.#") + " kg", small, Color.white, TextAlignmentOptions.Center);
            }

            for (int i = 0; i < tabs.Length; i++)
            {
                int n = i;
                CargoKind kind = CargoKind.All[i];
                Tab c = tabs[i] = new Tab { ring = Look.Box("Kind " + kind.name, panel, 32f + i * 232f, 698f, 222f, 146f, Look.Black) };
                Clickable(c.ring).onClick.AddListener(() => PickCargo(n));
                c.top = Look.Box("Color", c.ring.transform, 8f, 8f, 206f, 72f, kind.color);
                c.name = Look.Text("Name", c.top.transform, font, 0f, 0f, 206f, 72f, kind.name, 44f, kind.Ink, TextAlignmentOptions.Center);
                Image low = Look.Box("Low", c.ring.transform, 8f, 80f, 206f, 58f, Look.Panel);
                c.left = Look.Text("Left", low.transform, font, 0f, 0f, 206f, 58f, "", 40f, Color.white, TextAlignmentOptions.Center);
            }

            Button go = Clickable(Look.Box("Go", panel, 1056f, 880f, 592f, 114f, Look.Green));
            Look.Text("Text", go.transform, font, 0f, 0f, 592f, 114f, "Enter  put it on the bench", 52f, Look.Black, TextAlignmentOptions.Center);
            go.onClick.AddListener(station.Confirm);
            hotel = Look.Box("Hotel", panel, W - 236f - 520f, 16f, 500f, 64f, Look.Black);
            Clickable(hotel).onClick.AddListener(SwitchHotel);
            hotelText = Look.Text("Text", hotel.transform, font, 0f, 0f, 500f, 64f, "", 38f, Color.white, TextAlignmentOptions.Center);
            hotelText.richText = true;
            hotel.gameObject.SetActive(HasAdaptive && PackRobot.Instance != null);
            says = Look.Text("Says", panel, font, 36f, 948f, 990f, 60f, "", 48f, Look.Warning);
            toPack = Look.Text("To Pack", panel, font, 36f, 872f, 990f, 64f, "", 60f, Color.white);
            Draw();
        }

        static string Cm(float metres) { return Mathf.RoundToInt(metres * 100f).ToString(); }

        static Button Clickable(Image i)
        {
            i.raycastTarget = true;
            Button b = i.gameObject.AddComponent<Button>();
            b.targetGraphic = i;
            Navigation none = b.navigation;
            none.mode = Navigation.Mode.None;                                   // Enter must not press the last clicked button too
            b.navigation = none;
            return b;
        }

        public void Show(bool on)
        {
            root.SetActive(on);
            Say("");
        }

        public void Say(string text) { says.text = text; }

        public void PickSize(int size) { if (size < cards.Length) PickedSize = size; Draw(); }

        // Hotel always packs in Adaptive ones, unless somebody says no here.
        public void SwitchHotel()
        {
            if (!HasAdaptive || PackRobot.Instance == null) return;
            PackRobot.Instance.PicksSizes = !PackRobot.Instance.PicksSizes;
            Draw();
        }

        public void Remove() { Object.Destroy(root); }

        public void PickCargo(int cargo) { picked = cargo; Draw(); }

        // To the next kind that this day still needs, or just to the next one when there is none.
        public void StepCargo(int step)
        {
            for (int i = 1; i <= tabs.Length; i++)
            {
                int n = (picked + step * i + tabs.Length * i) % tabs.Length;
                if (station.ToPack(PickedDay) > 0 && station.ToPack(PickedDay, CargoKind.All[n]) == 0) continue;
                PickCargo(n);
                return;
            }
        }

        public void PickDay(int day)
        {
            PickedDay = day;
            if (station.ToPack(day) > 0 && station.ToPack(day, PickedCargo) == 0) StepCargo(1);
            Draw();
        }

        void Draw()
        {
            says.text = "";
            if (PackRobot.Instance != null) hotelText.text = "H  Hotel: " + (PackRobot.Instance.PicksSizes ? "<color=#FFD23C>normal sizes</color>" : "<color=#0AD600>Adaptive</color>");
            for (int d = 1; d <= MissionDays.Count; d++)
            {
                dayBack[d].color = d == PickedDay ? Look.Blue : Look.Panel;
                dayText[d].color = station.KnowsDays && station.ToPack(d) == 0 && d != PickedDay ? Look.Green : Color.white;
            }
            int left = station.ToPack(PickedDay);
            toPack.text = !station.KnowsDays ? "" : "Day " + PickedDay + ": " + (left > 0 ? CtbBag.Items(left) + " left to pack" : "all packed");
            for (int i = 0; i < cards.Length; i++)
            {
                cards[i].back.color = i == PickedSize ? Look.Blue : Look.Panel;
                cards[i].rimTop.color = cards[i].rimLeft.color = cards[i].rimRight.color = PickedCargo.color;
            }
            for (int i = 0; i < tabs.Length; i++)
            {
                CargoKind kind = CargoKind.All[i];
                int n = station.ToPack(PickedDay, kind);
                bool none = station.KnowsDays && station.Needs(PickedDay, kind) == 0;       // nothing of this kind on that day
                tabs[i].ring.color = i == picked ? Color.white : Look.Black;
                tabs[i].top.color = none ? kind.color * new Color(0.3f, 0.3f, 0.3f, 1f) : kind.color;
                tabs[i].name.color = none ? Look.Soft : kind.Ink;
                tabs[i].left.text = !station.KnowsDays ? "" : none ? "-" : n > 0 ? n + " to pack" : "packed";
                tabs[i].left.color = !none && n == 0 ? Look.Green : none ? Look.Soft : Color.white;
            }
        }
    }
}
