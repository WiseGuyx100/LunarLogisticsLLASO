using System;
using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Orders;
using LLASO.Packing;
using LLASO.Saving;
using LLASO.Sorting;
using LLASO.Storage;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LLASO.Robots
{
    // Charlie's Max Upgrade "Machine Love": everything that Charlie gives the robots, the player gets too.
    //   Nullscape, LLASO Company      works faster: a whole day's order with one click (SupplyShop), up to five items or three CTBs in the
    //                                 hands and robots too (PlayerHands), and the scanner approves items and seals CTBs
    //   What doesn't kill you...      walks and runs faster (HeavyCarry)
    //   Lieutenant                    gets charged. As long as that lasts, the tablet does everything from anywhere (HangarStations.Buffs)
    //   Retirement                    gets charged without a limit, and a click overcharges robots
    //   Major                         a click fixes and charges a robot, without a minigame
    //   One for All                   a robot learns its job from one good example
    //   Colonel                       all of that everywhere
    // Near Charlie, and for a while after that. SupportRobot adds this.
    [DefaultExecutionOrder(-205)]       // before everybody who looks at the keys
    public class PlayerBuffs : MonoBehaviour
    {
        // ---- the numbers to play with ----
        const float Lasts = 90f;                                // seconds that the buffs stay after the player left Charlie, long enough for the office
        const float Quick = 1.6f;                               // times the player's speed
        const float ChargeSeconds = 30f, OverSeconds = 20f;     // from empty to full: with Lieutenant, with Retirement
        const float FullLasts = 240f;                           // seconds that a full charge lasts away from Charlie
        const float Ready = 0.1f;                               // from this charge on the tablet works
        const float ClickReach = 5f, OnTop = 0.5f;              // metres, and how much a click adds to a full battery with Retirement
        public const int MostItems = 5, MostCtbs = 3;

        public static PlayerBuffs Instance { get; private set; }

        float until = -1f, charge;
        bool charged, near;
        bool toldBuffs, toldCharge;                             // for the first time, in this saved game
        ItemInspector inspector;
        ScannerToggle scanner;
        CharacterController player;
        ComputerFocus focus;

        static bool Loves { get { return Instance != null && CharlieUpgrades.MachineLove && SupportRobot.Instance != null; } }
        static bool Now { get { return Loves && Time.time < Instance.until; } }

        public static bool Works { get { return Now && (CharlieUpgrades.Nullscape || CharlieUpgrades.Company); } }
        public static float Speed { get { return Now && CharlieUpgrades.Kill ? Quick : 1f; } }
        public static bool Fixes { get { return Now && CharlieUpgrades.Major; } }
        public static bool Teaches { get { return Now && CharlieUpgrades.OneForAll; } }
        public static bool Charged { get { return Loves && Instance.charged; } }
        public static float Charge { get { return Instance != null ? Instance.charge : 0f; } }
        public static bool Loved { get { return Loves; } }
        public static bool IsNear { get { return Loves && Instance.near; } }
        // How long the buffs last without Charlie.
        public static float Left { get { return Now ? Instance.until - Time.time : 0f; } }

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        [Serializable] class Memory { public float charge; public bool charged, toldBuffs, toldCharge; }

        void Start()
        {
            inspector = FindFirstObjectByType<ItemInspector>();
            scanner = FindFirstObjectByType<ScannerToggle>();
            if (DeliveryManager.Instance != null) focus = DeliveryManager.Instance.GetComponent<ComputerFocus>();
            FirstPersonPickup hands = FindFirstObjectByType<FirstPersonPickup>();
            if (hands != null) player = hands.GetComponentInParent<CharacterController>();
            if (hands != null) gameObject.AddComponent<PlayerHands>().SetUp(hands, inspector, player);
            GameSave.Also("PlayerBuffs", () => JsonUtility.ToJson(new Memory { charge = charge, charged = charged, toldBuffs = toldBuffs, toldCharge = toldCharge }), text =>
            {
                Memory m = string.IsNullOrEmpty(text) ? new Memory() : JsonUtility.FromJson<Memory>(text);
                charge = Mathf.Max(0f, m.charge);
                charged = m.charged;
                toldBuffs = m.toldBuffs;
                toldCharge = m.toldCharge;
                until = -1f;
                sealing.Clear();
            });
        }

        // Where the player is, or null. While they steer a robot, that is still where they stand.
        Vector3? Place { get { return player != null ? player.transform.position : (Vector3?)null; } }

        static void Tell(string words, float seconds) { if (CartStation.Instance != null) CartStation.Instance.Tell(words, seconds); }

        // Can the player do something in the world now?
        public bool Free
        {
            get
            {
                return Camera.main != null && !AIHelper.IsChatOpen && RobotControlHub.Controlled == null && (focus == null || !focus.InUse) && !TabletToggle.IsOut && !CartStation.IsPushing &&
                       (PackingStation.Instance == null || !PackingStation.Instance.IsOpen);
            }
        }

        void Update()
        {
            Seal();
            if (!Loves) { near = charged = false; charge = 0f; until = -1f; return; }
            Vector3? at = Place;
            bool was = Now;
            near = at != null && SupportRobot.Covers(at.Value);
            if (near) until = Time.time + Lasts;
            if (!was && near && !toldBuffs) { toldBuffs = true; Tell("Charlie's buffs work on you now! Tablet, key 5: see what you can do.", 8f); }
            Fill();
            if (!Free) return;
            GameObject held = inspector != null && inspector.heldItem != null ? inspector.heldItem.gameObject : null;
            if (Works && scanner != null && scanner.IsEquipped && inspector != null && inspector.isActiveAndEnabled && GameControls.ScanInfoPressed()) Scan(held);
            Mouse m = Mouse.current;
            if (Fixes && held == null && m != null && m.leftButton.wasPressedThisFrame) Click();
        }

        void Fill()
        {
            bool over = CharlieUpgrades.Retirement;
            if (!CharlieUpgrades.Recharges) { charge = 0f; charged = false; return; }
            if (near && (over || charge < 1f))
            {
                charge += Time.deltaTime / (over ? OverSeconds : ChargeSeconds);
                if (!over) charge = Mathf.Min(1f, charge);
            }
            else if (!near) charge = Mathf.Max(0f, charge - Time.deltaTime / FullLasts);
            if (!charged && charge >= Ready)
            {
                charged = true;
                Tell(toldCharge ? "You're charged!" : "You're charged! Check your tablet: press 5 there.", toldCharge ? 3f : 9f);
                toldCharge = true;
            }
            else if (charged && charge <= 0f)
            {
                charged = false;
                Tell("Your charge is empty. Charlie has more.", 5f);
            }
        }

        // ---------------------------------------------------------------- the scanner

        readonly List<CtbBag> sealing = new List<CtbBag>();     // their lids are still closing

        // The same key as the scanner's own. It approves a supply like Alpha does, and mends a broken one. A CTB it closes and seals, like Bravo.
        void Scan(GameObject held)
        {
            Ray view = inspector.playerCamera != null ? inspector.playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)) : new Ray(Camera.main.transform.position, Camera.main.transform.forward);
            GameObject at = held;
            float far = inspector.lookDistance;
            CtbBag ctb = null;
            if (held == null)
            {
                RaycastHit hit;
                if (Physics.Raycast(view, out hit, far))
                {
                    ItemInfo info = hit.collider.GetComponentInParent<ItemInfo>();
                    at = info != null ? info.gameObject : null;
                    far = hit.distance + 0.05f;
                }
                if (PackingStation.Instance != null)
                    foreach (CtbBag b in PackingStation.Instance.Bags)
                    {
                        float d;
                        SupplyItem inside;
                        if (b != null && b.IsOpen && b.Hit(view, out d, out inside) && d <= far + 0.6f && d <= inspector.lookDistance) ctb = b;
                    }
            }
            if (ctb == null && at != null) ctb = at.GetComponent<CtbBag>();
            if (ctb != null)
            {
                if (ctb.IsOpen && ctb.Count == 0) { Show(false, "EMPTY", "NOTHING TO SEAL"); return; }
                if (ctb.IsOpen) ctb.Close();
                if (!ctb.Scanned && !sealing.Contains(ctb)) sealing.Add(ctb);
                Show(true, "SEALED", ctb.Kind.name);
                return;
            }
            SupplyItem item = at != null ? at.GetComponent<SupplyItem>() : null;
            if (item == null || item.Packed || AlphaStation.Instance == null) return;
            bool broken = item.damaged;
            if (AlphaStation.Instance.Approve(item)) Show(true, broken ? "FIXED" : "APPROVED", item.itemName);
            else Show(false, "CART FULL", "TAKE THE CART AWAY");
        }

        void Show(bool good, string title, string detail)
        {
            if (scanner == null) return;
            if (good) scanner.ShowScanSuccess(title, detail); else scanner.ShowScanFail(title, detail);
            shows = good ? title : "";
            showsDetail = detail;
            showsBad = good ? "" : title;
            showIn = 1;                                         // the scanner's own answer comes later in this frame
        }
        string shows = "", showsBad = "", showsDetail = "";
        int showIn;

        void LateUpdate()
        {
            if (showIn == 0) return;
            showIn = 0;
            if (scanner == null) return;
            if (shows != "") scanner.ShowScanSuccess(shows, showsDetail); else scanner.ShowScanFail(showsBad, showsDetail);
        }

        void Seal()
        {
            for (int i = sealing.Count - 1; i >= 0; i--)
            {
                CtbBag b = sealing[i];
                if (b != null && (b.IsOpen || b.Busy)) { if (!b.Busy) sealing.RemoveAt(i); continue; }      // somebody opened it again
                sealing.RemoveAt(i);
                if (b == null) continue;
                b.Scanned = true;
                b.ShowLatches(BravoStation.Latches(b.Kind));
                AIHelper.Report("Sealed the " + b.name + " with the scanner");
            }
        }

        // ---------------------------------------------------------------- a click on a robot

        void Click()
        {
            Transform eyes = Camera.main.transform;
            Ray view = new Ray(eyes.position, eyes.forward);
            RaycastHit wall;
            float reach = ClickReach;
            if (Physics.Raycast(view, out wall, ClickReach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) reach = wall.distance + 0.8f;
            RobotPower found = null;
            Breakable body = null;
            float best = float.PositiveInfinity;
            foreach (RobotPower p in RobotPower.All)
            {
                Breakable b = Breakdowns.Find(p.Name);
                if (b == null || !p.Robot.gameObject.activeInHierarchy) continue;
                float d = RobotTalk.Distance(p.Robot, b.middle, b.size, view, reach);
                if (d >= best) continue;
                best = d;
                found = p;
                body = b;
            }
            float other;
            StationPower.Cell cell = StationPower.LookedAt(view, reach, out other);
            if (cell != null && other < best)
            {
                cell.Fill();
                if (CharlieUpgrades.Retirement) cell.level += OnTop;
                Tell(cell.name + ": " + Percent(cell.level), 2f);
                return;
            }
            if (found == null) return;
            if (body.Broken) { if (body.CanMend) Breakdowns.Instance.MendedByHand(body); return; }
            found.Refill();
            if (CharlieUpgrades.Retirement) found.Give(OnTop, true);
            Tell(found.Name + ": " + Percent(found.Own), 2f);
        }

        public static string Percent(float part) { return Mathf.RoundToInt(part * 100f) + "%"; }

        // ---------------------------------------------------------------- how much charge there is

        static readonly Color Gold = new Color32(255, 210, 60, 255), Green = new Color32(10, 214, 0, 255), Dark = new Color32(14, 12, 24, 220), Purple = new Color32(141, 58, 219, 255);

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !Charged || CartStation.AtScreen || RobotControlHub.Controlled != null || (focus != null && focus.InUse)) return;
            float u = Screen.height / 1080f, x = 28f * u, y = Screen.height - 52f * u, w = 240f * u, h = 24f * u;
            Box(new Rect(x - 4f * u, y - 4f * u, w + 8f * u, h + 8f * u), Purple);
            Box(new Rect(x, y, w, h), Dark);
            Box(new Rect(x, y, w * Mathf.Clamp01(charge), h), charge > 1f ? Gold : Green);
            if (style == null) style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            style.fontSize = Mathf.Max(10, Mathf.RoundToInt(18f * u));
            style.normal.textColor = Color.white;
            GUI.Label(new Rect(x, y, w, h), "Your charge: " + Percent(charge), style);
        }
        static GUIStyle style;

        static void Box(Rect r, Color c)
        {
            Color was = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = was;
        }
    }
}
