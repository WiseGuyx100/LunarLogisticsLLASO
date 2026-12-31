using System;
using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Loading;
using LLASO.Orders;
using LLASO.Packing;
using LLASO.PlayMode;
using LLASO.Robots;
using LLASO.Sorting;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LLASO.RobotHangar
{
    // Makes the robot hangar work. Look at something and press E:
    //   battery rack        take a charged battery, and give it to any robot
    //   upgrade console     the research tree: every item in the container is a point, and points buy upgrades
    //   paint and panels    take a can or a panel, and send a robot to the paint booth. The booth gives it its own colors back
    //   dress-up wall       hats and bow ties, worn by the robots
    //   spare parts         the right one repairs a broken robot at the repair dock at once
    //   control desk        call, charge, check or steer every robot. The screens in the hangar are live
    // Q puts back what the player carries. It starts by itself, so there is nothing to set up in the scene.
    [DefaultExecutionOrder(-198)]           // before CartStation and the player's own hands
    public partial class HangarStations : MonoBehaviour
    {
        public const int Version = 12;
        const string RootName = "LLASO_RobotHangar";
        const float Reach = 2.6f;

        public static HangarStations Instance { get; private set; }

        Transform hangar, home;
        HangarParts parts;
        ComputerFocus focus;
        ItemInspector inspector;
        public readonly List<HangarRobot> Robots = new List<HangarRobot>();
        public readonly List<HangarItem> Items = new List<HangarItem>();
        public HangarItem Carried { get; private set; }
        public string Prompt { get; private set; }
        public bool PanelOpen { get; private set; }

        Action act;                                     // what E does now. Null when the line only explains
        bool swallowed, handsKept;
        string message;
        float messageUntil, nextSlow;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartUp()
        {
            GameObject g = GameObject.Find(RootName);
            if (g != null && g.GetComponentInChildren<HangarStations>() == null) StartUp(g.transform);
        }

        public static HangarStations StartUp(Transform hangar)
        {
            HangarStations h = new GameObject("Hangar Stations (made in Play)").AddComponent<HangarStations>();
            h.SetUp(hangar);
            return h;
        }

        void SetUp(Transform root)
        {
            Instance = this;
            hangar = root;
            home = transform;
            Prompt = "";
            parts = HangarParts.Load(root);
            if (parts == null)
            {
                Debug.LogWarning("Robot hangar: Resources/HangarParts is missing, so the stations don't work. Import the whole package again.");
                enabled = false;
                return;
            }
            inspector = FindFirstObjectByType<ItemInspector>();
            focus = FindFirstObjectByType<ComputerFocus>();
        }

        // One frame later: by then the robots' own scripts stand.
        void Start()
        {
            if (parts == null) return;
            TellOthers();
            Robots.AddRange(HangarRobot.FindAll());
            Shelves();
            Machines();
            Screens();
            TabletButton();
            foreach (HangarRobot r in Robots) r.Tune();
            gameObject.AddComponent<HangarHats>().follow = Follow;
            if (!RobotLink.Keep("hangar", Write, ReadSaved)) Debug.LogWarning("Robot hangar: hats, paint and research aren't kept in the saved game with this version of LLASO_Save.");
            if (!RobotLink.Batteries) Debug.LogWarning("Robot hangar: this version of LLASO_Robots has no robot batteries, so robots can't come to a station by themselves. Steer them there.");
            Debug.Log("Robot hangar: version " + Version + " is running, with " + Robots.Count + " robots and " + Items.Count + " things to use.");
        }

        void OnDisable()
        {
            ClosePanel();
            if (closedFrame >= 0) GiveKeysBack();
            if (swallowed) GiveBackE();
            if (handsKept) RobotLink.HandsFull = handsKept = false;
        }

        void OnDestroy()
        {
            StopScreens(screens);
            screens.Clear();
            foreach (HangarRobot r in Robots) r.Paint.Remove();
            if (parts != null) parts.Remove();
            if (Instance == this) Instance = null;
        }

        // ---------------------------------------------------------------- what stands on the shelves

        Transform Place(string path)
        {
            Transform t = hangar.Find(path);
            if (t == null) Debug.LogWarning("Robot hangar: " + path + " isn't in the scene, so that station is left out.");
            return t;
        }

        // The model's parts instead of the whole model, and an item for each part whose name starts with "start".
        Dictionary<string, Transform> Open(string path, string model, string start, Thing kind, Func<string, string> name)
        {
            Transform place = Place(path);
            if (place == null) return new Dictionary<string, Transform>();
            Dictionary<string, Transform> made = parts.Swap(place, model);
            if (start != null)
                foreach (var p in made)
                    if (p.Key.StartsWith(start)) Items.Add(new HangarItem(kind, p.Key.Substring(start.Length), name(p.Key.Substring(start.Length)), p.Value));
            return made;
        }

        void Shelves()
        {
            Open("Power/BatteryRack", "BatteryRack", "battery_", Thing.Battery, k => "spare battery");
            Open("PaintAndDressUp/PaintShelf", "PaintShelf", "can_", Thing.Paint, k => k + " paint");
            Open("PaintAndDressUp/ShellRack", "ShellRack", "panel_", Thing.Panel, k => k + " body panels");
            Dictionary<string, Transform> wall = Open("PaintAndDressUp/DressUpWall", "DressUpWall", "hat_", Thing.Hat, HatName);
            foreach (var p in wall) if (p.Key.StartsWith("bow_")) Items.Add(new HangarItem(Thing.Bow, p.Key.Substring(4), p.Key.Substring(4) + " bow tie", p.Value));
            Open("Workshop/WheelRack", "WheelRack", "wheel", Thing.Spare, k => "spare wheel");
            Open("Workshop/PartsRack", "PartsRack", "cable", Thing.Spare, k => "roll of cable");
            Open("Workshop/ToolChest", "ToolChest", "toolbox", Thing.Spare, k => "toolbox");
        }

        static string HatName(string key)
        {
            switch (key)
            {
                case "cat": return "cat ears";
                case "party": return "party hat";
                case "top": return "top hat";
                case "crown": return "crown";
                case "prop": return "propeller hat";
                case "chef": return "chef's hat";
                default: return "hard hat";
            }
        }

        // ---------------------------------------------------------------- every frame

        void Update()
        {
            if (parts == null) return;
            float dt = Time.deltaTime;
            foreach (HangarItem i in Items) if (i.Kind == Thing.Battery && i.Home && i.Charge < 1f) i.Charge = Mathf.Min(1f, i.Charge + dt / ChargeTime);
            WorkJobs(dt);
            DrawScreens();
            if (Time.time >= nextSlow)
            {
                nextSlow = Time.time + 1f;
                foreach (HangarRobot r in Robots) { r.Tune(); r.Paint.Wear(); }
                CountPoints();
            }

            if (PanelOpen) { PanelKeys(); return; }
            if (closedFrame >= 0)
            {
                if (Time.frameCount > closedFrame + 1) GiveKeysBack();
                return;
            }
            if (Carried != null && (CartStation.IsPushing || (inspector != null && inspector.heldItem != null))) PutBack();        // both hands are needed
            TabletKeys();
            if (PanelOpen) return;
            LookAround();
            Keyboard k = Keyboard.current;
            if (UsePressed() && Prompt != "")
            {
                SwallowE();                                 // also when it only explains: then the thing stays in the player's hands
                if (act != null) act();
            }
            else if (Carried != null && k != null && k.qKey.wasPressedThisFrame && CanUse()) PutBack();
        }

        void Follow()
        {
            if (parts == null) return;
            foreach (HangarRobot r in Robots) r.Follow(home);
        }

        void LateUpdate()
        {
            if (swallowed) GiveBackE();
            if (parts == null) return;
            Camera eyes = View();
            if (Carried != null && eyes != null) Carried.Hold(eyes.transform);
            MoveMachines();
            bool full = Carried != null || (Prompt != "" && act != null);
            if (full != handsKept) RobotLink.HandsFull = handsKept = full;
        }

        bool CanUse()
        {
            return View() != null && (focus == null || !focus.InUse) && RobotControlHub.Controlled == null && !AIHelper.IsChatOpen && !CartStation.IsPushing &&
                   (inspector == null || inspector.heldItem == null) && (PackingStation.Instance == null || !PackingStation.Instance.IsOpen);
        }

        // ---------------------------------------------------------------- what the player looks at

        void Say(string words, Action does)
        {
            Prompt = words;
            act = does;
        }

        void LookAround()
        {
            Prompt = "";
            act = null;
            if (!CanUse()) return;
            Transform eyes = View().transform;
            Ray view = new Ray(eyes.position, eyes.forward);
            RaycastHit hit;
            float reach = Reach;
            if (Physics.Raycast(view, out hit, Reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) reach = Mathf.Min(reach, hit.distance + 0.35f);      // not through walls

            HangarRobot robot = null;
            HangarItem item = null;
            float near = float.PositiveInfinity;
            StationPower.Cell cell = null;
            if (Carried != null && Carried.Kind == Thing.Battery) cell = StationPower.LookedAt(view, Mathf.Max(reach, 3.5f), out near);        // these don't drive to a charger
            if (Carried != null)
                foreach (HangarRobot r in Robots)
                {
                    float d = r.Distance(view, reach);
                    if (d < near) { near = d; robot = r; cell = null; }
                }
            foreach (HangarItem i in Items)
            {
                float d = i.Distance(view, reach);
                if (d < near) { near = d; item = i; robot = null; cell = null; }
            }
            if (cell != null) { WithStation(cell); return; }
            if (robot != null) { WithRobot(robot); return; }
            if (item != null) { AtShelf(item); return; }
            AtMachine(view, reach);
        }

        void AtShelf(HangarItem i)
        {
            if (i == Carried) { Say("Put it back", PutBack); return; }
            if (i.On != null) { Say("Take the " + i.Name + " back from " + i.On.Name, i.PutBack); return; }
            if (i.Kind == Thing.Battery && i.Charge < 1f) { Say("Still charging, " + Percent(i.Charge), null); return; }
            Say("Take the " + i.Name, () => Take(i));
        }

        void Take(HangarItem i)
        {
            PutBack();
            Carried = i;
            i.Carried = true;
            message = null;
        }

        void PutBack()
        {
            if (Carried == null) return;
            Carried.PutBack();
            Carried = null;
        }

        // The player carries something, and looks at a robot.
        void WithRobot(HangarRobot r)
        {
            HangarItem i = Carried;
            switch (i.Kind)
            {
                case Thing.Battery:
                    if (r.Broken) Say(r.Name + " is broken. A battery won't help.", null);
                    else if (r.Level > 0.97f) Say(r.Name + "'s battery is full.", null);
                    else Say("Give " + r.Name + " the battery", () => GiveBattery(r));
                    break;
                case Thing.Hat:
                case Thing.Bow:
                    HangarItem old = i.Kind == Thing.Hat ? r.Hat : r.Bow;
                    Say((old != null ? "Swap it for " + r.Name + "'s " + old.Name : "Put the " + i.Name + " on " + r.Name), () => Dress(r, i));
                    break;
                case Thing.Paint:
                case Thing.Panel:
                    if (JobOf(r) != null || r.Broken) Say(Busy(r), null);
                    else Say(i.Kind == Thing.Paint ? "Paint " + r.Name + " " + i.Key : "Give " + r.Name + " " + i.Key + " panels", () => SendForPaint(r, i));
                    break;
                case Thing.Spare:
                    if (i.Name == "toolbox" && !r.Broken)
                    {
                        if (r.CheckedUntil > Time.time) Say(r.Name + " was checked already.", null);
                        else Say("Check " + r.Name + " with the toolbox", () => CheckHere(r));
                        break;
                    }
                    if (!AtDock(r)) Say(r.Broken ? r.Name + " has to be at the repair dock first." : r.Name + " isn't broken.", null);
                    else if (Needs(r) != i.Name) Say(r.Name + " needs the " + Needs(r) + ".", null);
                    else Say("Repair " + r.Name + " with the " + i.Name, () => Repair(r));
                    break;
            }
        }

        // Alpha, Bravo, Golf and Bob need batteries after "What doesn't kill you...".
        void WithStation(StationPower.Cell c)
        {
            if (c.level > 0.97f) { Say(c.name + "'s battery is full.", null); return; }
            Say("Give " + c.name + " the battery, it has " + Percent(c.level), () =>
            {
                HangarItem battery = Carried;
                c.Fill();
                PutBack();
                battery.Charge = 0f;
                Sparkle(c.at(), "glow_green");
                Tell(c.name + " is full of power again.", 3f);
            });
        }

        void GiveBattery(HangarRobot r)
        {
            HangarItem battery = Carried;
            r.Refill();
            PutBack();
            battery.Charge = 0f;
            Sparkle(r.Top, "glow_green");
            Tell(r.Name + " is full of power again.", 3f);
        }

        public void Dress(HangarRobot r, HangarItem i)
        {
            HangarItem old = i.Kind == Thing.Hat ? r.Hat : r.Bow;
            if (old != null) old.PutBack();
            if (i == Carried) Carried = null;
            i.PutBack();
            i.On = r;
            if (i.Kind == Thing.Hat) r.Hat = i; else r.Bow = i;
        }

        // ---------------------------------------------------------------- keys and view, in the same way as the other stations

        static bool UsePressed()
        {
            Keyboard k = Keyboard.current;
            Gamepad p = Gamepad.current;
            return (k != null && k.eKey.wasPressedThisFrame) || (p != null && p.buttonEast.wasPressedThisFrame);
        }

        static Camera View()
        {
            if (Camera.main != null) return Camera.main;
            foreach (Camera c in FindObjectsByType<Camera>(FindObjectsSortMode.None)) if (c.isActiveAndEnabled && c.targetTexture == null) return c;
            return null;
        }

        // The other scripts don't listen while the chat is open. One frame of that, and this E was only ours.
        void SwallowE()
        {
            AIHelper.IsChatOpen = true;
            swallowed = true;
        }

        void GiveBackE()
        {
            swallowed = false;
            if (!PanelOpen && closedFrame < 0) AIHelper.IsChatOpen = false;
        }

        public void Tell(string words, float seconds)
        {
            message = words;
            messageUntil = Time.unscaledTime + seconds;
        }

        static string Percent(float part) { return Mathf.RoundToInt(part * 100f) + "%"; }

        void OnGUI()
        {
            if (parts == null || Event.current.type != EventType.Repaint) return;
            if (CartStation.AtScreen)
            {
                if (message != null && Time.unscaledTime < messageUntil) CartStation.Small(message);
                return;
            }
            if (PanelOpen || (focus != null && focus.InUse)) return;
            Tags();
            float size = Mathf.Max(20, Mathf.RoundToInt(Screen.height * 0.038f)), h = size * 2.1f, y = Screen.height * 0.72f;
            if (message != null && Time.unscaledTime < messageUntil) CartStation.Line(message, null, Screen.height * 0.16f, size, h);
            if (Prompt != "") CartStation.Line(Prompt, act != null ? "E" : null, y, size, h);
            if (Carried != null) CartStation.Line("Put the " + Carried.Name + " back", "Q", y + h + size * 0.45f, size, h);
        }

        // An antenna shows where the robot is, also behind walls.
        void Tags()
        {
            Camera eyes = View();
            if (eyes == null || RobotControlHub.Controlled != null) return;
            foreach (HangarRobot r in Robots)
            {
                if (!r.Antenna) continue;
                Vector3 at = eyes.WorldToScreenPoint(r.Top + Vector3.up * 0.9f);
                if (at.z < 4f) continue;                    // close by it has its own sign
                float size = Mathf.Max(12f, Screen.height * 0.018f), w = size * 9f;
                Rect box = new Rect(at.x - w * 0.5f, Screen.height - at.y - size, w, size * 2f);
                Color old = GUI.color;
                GUI.color = new Color(0.04f, 0.05f, 0.13f, 0.8f);
                GUI.DrawTexture(box, Texture2D.whiteTexture);
                GUI.color = r.Color;
                GUI.DrawTexture(new Rect(box.x, box.yMax - 3f, w * r.Level, 3f), Texture2D.whiteTexture);
                GUI.color = Color.white;
                if (tagged == null) tagged = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                tagged.fontSize = Mathf.RoundToInt(size);
                tagged.normal.textColor = Color.white;
                GUI.Label(box, new GUIContent(r.Name + "  " + Mathf.RoundToInt(Vector3.Distance(eyes.transform.position, r.Position)) + " m"), tagged);
                GUI.color = old;
            }
        }

        static GUIStyle tagged;
    }
}
