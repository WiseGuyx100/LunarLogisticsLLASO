using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Orders;
using LLASO.PlayMode;
using LLASO.Robots;
using LLASO.Saving;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LLASO.Sorting
{
    // Alpha sorts what comes over the belt. Every supply stops under the scanner. As long as Alpha doesn't know its group,
    // the player has to say what it is, with E on Alpha or with the button on the computer. After a few right answers in
    // a row Alpha does that group alone.
    [DefaultExecutionOrder(-200)]       // takes the E before FirstPersonPickup does, or it would pull the supply out of Alpha
    public class AlphaStation : MonoBehaviour, IPlayModeLook
    {
        public static AlphaStation Instance { get; private set; }

        public const int Version = 13;

        [Header("VERSION 10 (December 30, 2026). These fill in by themselves.")]
        public TextAsset catalog;
        public TMP_FontAsset font;
        public Transform alpha;
        [Tooltip("The button on the computer's desktop.")]
        public Button desktopButton;

        [Header("Teaching")]
        [Tooltip("Right answers in a row before Alpha does a group alone.")]
        [Range(1, 10)] public int rightInARow = 3;

        [Header("Times in seconds")]
        public float scanTime = 1f;
        public float answerTime = 0.9f;             // how long the player sees the answer
        public float aloneTime = 0.4f;              // the same, when Alpha did it alone

        [Tooltip("How many times as long Alpha takes for what it knows. 2 = 100% slower. The research tree makes it faster.")]
        [Range(1f, 5f)] public float knownTakes = 2f;

        [Header("Using it")]
        public float reach = 3f;

        enum Step { Empty, Scanning, Asking, Answered }

        DeliveryManager deliveries;
        ComputerFocus focus;
        AlphaBody body;
        SortingScreen screen;
        ItemStage stage;
        ItemInspector inspector;
        SortingLessons lessons;
        CartStation carts;          // where the sorted supplies go
        readonly List<Behaviour> lookedAway = new List<Behaviour>();
        ComputerScreen[] computers;

        Step step;
        SupplyItem item;
        float until;
        bool alone;                 // Alpha did this one without help
        string says = "";
        Tone tone;
        bool open, fromComputer;
        int closedFrame = -1;
        bool prompt, ready;
        float openedAt, messageUntil;
        string message;             // shown in the game, so nobody has to look for it in the Console

        public bool Ready { get { return ready; } }
        public SortingLessons Lessons { get { return lessons; } }
        public bool IsOpen { get { return open; } }
        public bool IsAsking { get { return step == Step.Asking; } }

        void Start()
        {
            Instance = this;
            deliveries = DeliveryManager.Instance;
            if (catalog == null)
            {
                SupplyShop shop = FindFirstObjectByType<SupplyShop>(FindObjectsInactive.Include);
                if (shop != null) catalog = shop.catalog;
            }
            if (deliveries == null || !deliveries.Ready || catalog == null)
            {
                Tell(deliveries == null ? "Alpha: LLASO_Orders isn't in the scene. Run LLASO > Build Shop Deliveries." :
                     !deliveries.Ready ? "Alpha: the delivery belts weren't found. Is LLASO_Warehouse_Playable switched on?" :
                     "Alpha: the item catalog is missing. Run LLASO > Build Sorting Station.", 20f);
                Debug.LogError(message);
                return;
            }
            lessons = new SortingLessons(SupplyCatalog.Read(catalog)) { needInARow = rightInARow };
            focus = deliveries.GetComponent<ComputerFocus>();
            inspector = FindFirstObjectByType<ItemInspector>();
            computers = FindObjectsByType<ComputerScreen>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (alpha == null) alpha = AlphaBody.FindNear(deliveries.InspectionPoint);
            body = new AlphaBody(alpha, deliveries.InspectionPoint, font);
            if (alpha == null) Debug.LogWarning("Alpha isn't standing at the belts, so it has no monitor and no scan light. Its screen still opens with E at the belts.");
            if (desktopButton != null) desktopButton.onClick.AddListener(() => Open(true));
            deliveries.StartInspecting();
            carts = CartStation.StartUp(gameObject, deliveries, font);
            AlphaOrders.StartUp(gameObject, deliveries, catalog);
            ready = true;
            Say("Ready.", Tone.Normal);
            Debug.Log("Alpha: sorting station version " + Version + " is running. Robot: " + (alpha != null ? alpha.name : "not found") + ".");
        }

        // LLASO > Transform to Play Mode: Alpha's monitor, and everything that starts together with it.
        public void ShowInScene(PlayLook look)
        {
            DeliveryManager from = FindFirstObjectByType<DeliveryManager>();
            LineLayout plan = from != null ? from.Plan() : null;
            if (plan == null) return;
            Vector3 place = plan.trunk.Point(plan.trunk.Length / 2f);
            Transform robot = alpha != null ? alpha : AlphaBody.FindNear(place);
            if (robot != null)
            {
                AlphaBody shown = new AlphaBody(robot, place, font);
                shown.MoveUnder(look.Group("Alpha"));
                shown.Show("", "Ready.", Tone.Normal);
            }
            CartStation.ShowInScene(look, from, plan, font);
        }

        void Update()
        {
            if (!ready) return;
            Work();
            if (open) ReadKeys();
            else
            {
                string why = null;
                prompt = closedFrame < 0 && LookingAtAlpha(out why);
                if (closedFrame < 0 && UsePressed())
                {
                    if (prompt) Open(false);
                    else if (why != null) Tell(why, 4f);
                }
            }
            if (!open && closedFrame >= 0 && Time.frameCount > closedFrame + 1) GiveKeysBack();
            body.Animate((step == Step.Scanning && says != StationPower.Words) || Time.time < flashUntil, AlphaUpgrades.ThreeAtOnce);
        }

        void OnDisable()
        {
            Close();
            if (closedFrame >= 0) GiveKeysBack();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (stage != null) stage.Remove();
        }

        // ---------------------------------------------------------------- the work

        const float AllOfThem = 2.2f;       // metres of belt that are scanned at once with Alpha Wolf III
        const float Rushing = 0.7f;         // with "Who's the alpha?" they are done this far before the middle, so nothing has to stop
        float flashUntil;

        float Boost { get { return SupportRobot.Boost(deliveries.InspectionPoint) * AlphaUpgrades.Speed; } }      // Charlie is close, and the research tree

        // One for All: Charlie is close, and knows them all.
        bool Charlie { get { return CharlieHands.Covers(deliveries.InspectionPoint); } }
        bool Can(string group, bool damaged) { return lessons.Knows(group, damaged) || Charlie; }
        bool Can(Lesson lesson) { return lessons.Knows(lesson) || Charlie; }

        // How far away Alpha is when the player looks at it, for a battery.
        public float Distance(Ray view, float far) { float d; return ready && !open && body.Bounds.IntersectRay(view, out d) && d <= far ? Mathf.Max(0f, d) : float.PositiveInfinity; }

        // The player's own scanner did it (Charlie's "Machine Love"). It counts like one of Alpha's. False: no room in its cart now.
        public bool Approve(SupplyItem one)
        {
            if (!ready || one == null || one.Packed) return false;
            if (one.damaged) one.Fix(AlphaUpgrades.Boss && AlphaUpgrades.OrdersBroken);
            if (AlphaUpgrades.KnowsAll) one.wise = true;
            if (one.Approved) return true;
            if (!deliveries.InFrontOfAlpha(1000f).Contains(one)) { one.inspected = true; return true; }      // in the player's hands
            if (!MayGo(one)) return false;
            Finish(one);
            if (one != item) return true;
            item = null;
            step = Step.Empty;
            if (stage != null) stage.Show(null);
            Say("Next one, please.", Tone.Normal);
            return true;
        }

        float Seconds(float time, bool known) { return AlphaUpgrades.Boss ? 0f : time * (known ? knownTakes : 1f) / Boost; }

        void Fix(SupplyItem broken)
        {
            if (broken.damaged && AlphaUpgrades.Boss) broken.Fix(AlphaUpgrades.OrdersBroken);
        }

        // On to its cart, or back to the seller.
        void Finish(SupplyItem done)
        {
            if (done.damaged) { deliveries.SendBack(done); return; }
            if (AlphaUpgrades.KnowsAll) done.wise = true;                       // the robots learn from it at once
            deliveries.Pass(done);
            if (carts != null) carts.Expect(done);
        }

        bool MayGo(SupplyItem next) { return next.damaged || carts == null || carts.HasRoom(next); }

        // Everything Alpha knows goes through without stopping. What it doesn't know, or what has no room in its cart, still stops.
        void Rush()
        {
            foreach (SupplyItem next in deliveries.InFrontOfAlpha(Rushing))
            {
                bool wasBroken = next.damaged;
                Fix(next);
                if (!Can(next.Supply.group, next.damaged) || !MayGo(next)) return;
                Finish(next);
                flashUntil = Time.time + 0.3f;
                if (next == item) { item = null; step = Step.Empty; }
                Say(wasBroken ? next.itemName + ": fixed!" : next.itemName, Tone.Good);
            }
        }

        // Alpha Wolf III: up to two more that stand right behind it, as long as it knows them.
        void FinishTheOthers()
        {
            int more = 0;
            foreach (SupplyItem next in deliveries.InFrontOfAlpha(AllOfThem))
            {
                if (more == 2 || !Can(next.Supply.group, next.damaged) || !MayGo(next)) return;
                Finish(next);
                more++;
            }
        }

        void Work()
        {
            if (lessons.knowsAll != AlphaUpgrades.KnowsAll || lessons.fixes != AlphaUpgrades.Boss)
            {
                lessons.knowsAll = AlphaUpgrades.KnowsAll;
                lessons.fixes = AlphaUpgrades.Boss;
                Draw();
            }
            if (StationPower.Empty("Alpha") && !Charlie)
            {
                if (says != StationPower.Words) Say(StationPower.Words, Tone.Bad);
                until = Mathf.Max(until, Time.time + 0.5f);     // it goes on with that one when it has a battery
                return;
            }
            if (says == StationPower.Words) Say(step == Step.Asking ? "What is this?" : "Ready.", step == Step.Asking ? Tone.Question : Tone.Normal);
            if (AlphaUpgrades.Boss) Rush();
            SupplyItem now = deliveries.UnderAlpha();
            if (now != item || (now == null && step != Step.Empty))      // next one, or the player took it
            {
                item = now;
                step = now != null ? Step.Scanning : Step.Empty;
                if (now != null)
                {
                    bool wasBroken = now.damaged;
                    Fix(now);
                    if (wasBroken && !now.damaged) flashUntil = Time.time + 0.3f;
                    until = Time.time + Seconds(scanTime, Can(now.Supply.group, now.damaged));
                }
                if (stage != null) stage.Show(open ? item : null);
                if (now != null) lessons.Ask(now.Supply.group, now.damaged);
                Say(now != null ? "Scanning..." : "Ready.", Tone.Normal);
                return;
            }
            if (item == null) return;
            if (step == Step.Asking && Can(lessons.Current))                  // researched while the question was open, or Charlie came
            {
                step = Step.Scanning;
                until = Time.time;
            }
            if (Time.time < until) return;

            if (step == Step.Scanning)
            {
                Lesson lesson = lessons.Current;
                alone = Can(lesson);
                if (alone)
                {
                    step = Step.Answered;
                    until = Time.time + Seconds(aloneTime, true);
                    Say(item.damaged ? "Damaged. I'm sending it back." : lesson.name + (lessons.Knows(lesson) ? ". I know this one." : ". Thanks, Charlie!"), Tone.Good);
                }
                else
                {
                    step = Step.Asking;
                    bool strange = item.damaged && lessons.Knows(item.Supply.group, false);     // it would have done this one alone
                    Say(strange ? "Something is different about this one." : "What is this?", Tone.Question);
                }
            }
            else if (step == Step.Answered)
            {
                if (!MayGo(item))
                {
                    string wait = carts.FullCart(item);
                    if (says != wait) Say(wait, Tone.Question);
                    return;                                 // it stays here until the player takes the full cart away
                }
                SupplyItem done = item;
                item = null;
                step = Step.Empty;
                if (stage != null) stage.Show(null);
                Finish(done);
                if (alone && AlphaUpgrades.ThreeAtOnce) FinishTheOthers();
                Say("Next one, please.", Tone.Normal);
            }
        }

        // The buttons on the screen, and the keys 1 to 5. Can also be called from other scripts.
        const float AfterWrong = 1.5f;                          // seconds it doesn't listen after a wrong answer, so guessing takes longer than looking
        float thinksUntil;

        public void Pick(string choice)
        {
            if (step != Step.Asking || says == StationPower.Words || lessons.tried.Contains(choice) || Time.time < thinksUntil) return;
            Lesson lesson = lessons.Current;
            bool learned;
            Answer answer = lessons.Try(choice, out learned);
            if (answer == Answer.Right)
            {
                step = Step.Answered;
                alone = false;
                until = Time.time + answerTime * (learned ? 1.8f : 1f);
                if (learned) Say(item.damaged ? "I can spot damage alone now!" : lesson.name + "! I can do these alone now!", Tone.Good);
                else Say(item.damaged ? "Damaged. I'm sending it back." : lesson.name + ". Got it.", Tone.Good);
                if (learned) AIHelper.Report("Taught the robot Alpha: " + lesson.name + " (" + lessons.Known + " of " + lessons.lessons.Count + " lessons done)");
                return;
            }
            thinksUntil = Time.time + AfterWrong;
            Say(answer == Answer.WrongGroup ? "That doesn't look right." :
                answer == Answer.NotDamaged ? "I can't see any damage." : "Look at it again. Is it okay?", Tone.Bad);
        }

        // For saved games. An empty list forgets everything.
        public List<LessonState> WriteLessons()
        {
            var all = new List<LessonState>();
            foreach (Lesson l in lessons.lessons) all.Add(new LessonState { name = l.name, inARow = l.inARow, known = l.known });
            return all;
        }

        public void ReadLessons(List<LessonState> saved)
        {
            foreach (Lesson l in lessons.lessons)
            {
                LessonState s = saved.Find(x => x.name == l.name);
                l.known = s != null && s.known;
                l.inARow = s == null ? 0 : l.known ? s.inARow : Mathf.Clamp(s.inARow, 0, lessons.needInARow - 1);
            }
            Draw();
        }

        void Say(string text, Tone newTone)
        {
            says = text;
            tone = newTone;
            body.Show(step == Step.Asking ? "?" : step == Step.Empty ? "" : item.itemName, text, tone);
            Draw();
        }

        void Draw()
        {
            if (!open) return;
            bool asking = step == Step.Asking;
            screen.Draw(item, lessons, says, tone, asking, step == Step.Answered ? lessons.RightAnswer : null, step == Step.Answered && alone);
        }

        // ---------------------------------------------------------------- opening and closing

        // Standing close is enough, as long as Alpha is roughly in front of the player. "why" says what is in the way, but only
        // to a player who really stands at Alpha.
        bool LookingAtAlpha(out string why)
        {
            why = null;
            Camera cam = View();
            if (cam == null || (focus != null && focus.InUse) || RobotControlHub.Controlled != null || AIHelper.IsChatOpen || CartStation.IsPushing) return false;
            Vector3 eye = cam.transform.position, forward = cam.transform.forward;
            Ray ray = new Ray(eye, forward);
            float distance;
            bool aimed = body.Bounds.IntersectRay(ray, out distance) && distance <= reach;
            Vector3 to = body.Bounds.ClosestPoint(eye) - eye, middle = body.Bounds.center - eye;
            to.y = middle.y = forward.y = 0f;
            bool near = to.magnitude <= reach && Vector3.Dot(forward.normalized, middle.normalized) > 0.7f;
            if (!aimed && !near) return false;
            if (CartStation.Distance(ray) < (aimed ? distance : float.PositiveInfinity)) return false;       // that E is for the cart

            if (inspector != null && inspector.heldItem != null)
            {
                why = "Your hands are free now. Press E again for Alpha.";
                return false;
            }
            // A supply right in front of the player: E picks that one up. One that lies inside Alpha stays there.
            RaycastHit hit;
            if (Physics.Raycast(ray, out hit, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                !body.Bounds.Contains(hit.point) && hit.transform.GetComponentInParent<ItemInfo>() != null) return false;
            return true;
        }

        static Camera View()
        {
            if (Camera.main != null) return Camera.main;
            foreach (Camera c in FindObjectsByType<Camera>(FindObjectsSortMode.None))
                if (c.isActiveAndEnabled && c.targetTexture == null) return c;
            return null;
        }

        static bool UsePressed()
        {
            Keyboard k = Keyboard.current;
            Gamepad p = Gamepad.current;
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.E)) return true;           // the computer listens to this one
#endif
            return (k != null && k.eKey.wasPressedThisFrame) || (p != null && p.buttonEast.wasPressedThisFrame);
        }

        public void Open(bool computer)
        {
            if (open || !ready) return;
            try
            {
                if (screen == null) screen = new SortingScreen(transform, font, this);
                if (stage == null) stage = new ItemStage();
                screen.Show(true, stage.Picture);
                stage.Show(item);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                Tell("Alpha's screen couldn't open: " + e.Message, 15f);
                return;
            }
            open = true;
            openedAt = Time.unscaledTime;
            fromComputer = computer;

            if (computer) foreach (ComputerScreen c in computers) c.inputLocked = true;     // Esc closes this first, not the computer
            else
            {
                TabletToggle tablet = FindFirstObjectByType<TabletToggle>();
                if (tablet != null) tablet.SetOut(false);
                if (focus != null) focus.ToolsOff();
                AIHelper.IsChatOpen = true;             // the team's switch for "no walking and no keys now"
                LookAway(true);
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            Draw();
        }

        public void Close()
        {
            if (!open) return;
            open = false;
            closedFrame = Time.frameCount;
            screen.Show(false, null);
            stage.Show(null);
            if (fromComputer) return;
            LookAway(false);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        // Not in the same frame: the computer would react to the same Esc, and the player's hands to the same E.
        void GiveKeysBack()
        {
            closedFrame = -1;
            if (!fromComputer)
            {
                AIHelper.IsChatOpen = false;
                if (focus != null) focus.ToolsOn();
                return;
            }
            fromComputer = false;
            foreach (ComputerScreen c in computers) if (c != null) c.inputLocked = false;
        }

        // The mouse moves the pointer now, not the head. Found by name, so this doesn't depend on Cinemachine.
        void LookAway(bool on)
        {
            if (!on)
            {
                foreach (Behaviour b in lookedAway) if (b != null) b.enabled = true;
                lookedAway.Clear();
                return;
            }
            foreach (Behaviour b in FindObjectsByType<Behaviour>(FindObjectsSortMode.None))
                if (b.enabled && b.GetType().Name == "CinemachineInputAxisController")
                {
                    b.enabled = false;
                    lookedAway.Add(b);
                }
        }

        void ReadKeys()
        {
            stage.Turn();
            // The computer was left some other way
            if (fromComputer && (desktopButton == null || !desktopButton.gameObject.activeInHierarchy)) { Close(); return; }
            Keyboard k = Keyboard.current;
            if (k == null) return;
            if (k.escapeKey.wasPressedThisFrame || (k.eKey.wasPressedThisFrame && Time.unscaledTime > openedAt + 0.25f)) { Close(); return; }
            if (k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame) Pick(lessons.choices[0]);
            else if (k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame) Pick(lessons.choices[1]);
            else if (k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame) Pick(lessons.choices[2]);
            else if (k.digit4Key.wasPressedThisFrame || k.numpad4Key.wasPressedThisFrame) Pick(lessons.choices[3]);
            else if (k.digit5Key.wasPressedThisFrame || k.numpad5Key.wasPressedThisFrame) Pick(SortingLessons.Damage);
        }

        // ---------------------------------------------------------------- "E  Alpha", in the same look as the doors

        static GUIStyle style;

        void Tell(string text, float seconds)
        {
            message = text;
            messageUntil = Time.unscaledTime + seconds;
        }

#if UNITY_EDITOR
        // Fills in the robot as soon as the scripts are loaded, without the menu.
        void OnValidate()
        {
            if (alpha != null || Application.isPlaying) return;
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this == null || alpha != null || Application.isPlaying || !gameObject.scene.IsValid()) return;
                GameObject spot = GameObject.Find("LLASO_Warehouse_Playable/RobotSpots/Spot_Alpha");
                if (spot == null) return;
                alpha = AlphaBody.FindNear(spot.transform.position);
                if (alpha != null) UnityEditor.EditorUtility.SetDirty(this);
            };
        }
#endif

        void OnGUI()
        {
            if (open || Event.current.type != EventType.Repaint) return;
            bool telling = message != null && Time.unscaledTime < messageUntil;
            if (!prompt && !telling) return;
            if (CartStation.AtScreen)
            {
                if (telling) CartStation.Small(message);
                return;
            }
            int size = Mathf.Max(20, Mathf.RoundToInt(Screen.height * 0.038f));
            if (style == null) style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            style.fontSize = size;
            if (telling)
            {
                GUIContent words = new GUIContent(message);
                style.fontSize = Mathf.RoundToInt(size * 0.75f);
                Vector2 room = style.CalcSize(words) + new Vector2(size, size * 0.8f);
                Rect box = new Rect((Screen.width - room.x) / 2f, Screen.height * 0.72f, room.x, room.y);
                Fill(new Rect(box.x - 3f, box.y - 3f, box.width + 6f, box.height + 6f), new Color(1f, 0.69f, 0.08f, 0.95f));
                Fill(box, new Color(0.04f, 0.05f, 0.13f, 0.92f));
                style.normal.textColor = Color.white;
                GUI.Label(box, words, style);
                return;
            }
            GUIContent label = new GUIContent("Alpha");
            float text = style.CalcSize(label).x, pad = size * 0.6f, key = size * 1.5f;
            float w = pad * 2.8f + key + text, h = key + pad;
            Rect panel = new Rect((Screen.width - w) / 2f, Screen.height * 0.72f, w, h);
            Fill(new Rect(panel.x - 3f, panel.y - 3f, w + 6f, h + 6f), new Color(0.55f, 0.23f, 0.86f, 0.95f));
            Fill(panel, new Color(0.04f, 0.05f, 0.13f, 0.92f));
            Rect cap = new Rect(panel.x + pad, panel.y + pad / 2f, key, key);
            Fill(new Rect(cap.x - 2f, cap.y - 2f, key + 4f, key + 4f), new Color(0.04f, 0.84f, 0f));
            Fill(cap, Color.white);
            style.normal.textColor = new Color(0.04f, 0.05f, 0.13f);
            GUI.Label(cap, "E", style);
            style.normal.textColor = Color.white;
            GUI.Label(new Rect(cap.xMax + pad * 0.8f, panel.y, text + 4f, h), label, style);
        }

        static void Fill(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
