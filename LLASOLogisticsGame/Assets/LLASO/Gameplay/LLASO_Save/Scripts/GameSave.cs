using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using LLASO.Carts;
using LLASO.Finish;
using LLASO.Loading;
using LLASO.Orders;
using LLASO.Packing;
using LLASO.Robots;
using LLASO.Sorting;
using LLASO.Storage;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LLASO.Saving
{
    // Saved games. Saves by itself every few seconds and when the game stops, and loads by itself when it starts.
    //   training   what the robots have learned
    //   mission    the time played, money, orders, trucks, belts, carts, the red racks, CTBs, rolling racks, and every supply that lies around
    // There is always more than one complete file, because any of them can be cut off, locked or damaged:
    //   LLASO_Save.json   .new (not in place yet)   .older (the one before)   .last-play (as it was when the last Play started)
    // The newest one that really loads is used. The file is on this computer only (LLASO > Saved Game > Show the Save File). Start again with the SAVED GAME button on the
    // office computer, or in the same menu.
    //
    // DeliveryManager adds this when the game starts, so there is nothing to set up in the scene.
    [DefaultExecutionOrder(-210)]       // sees Esc before anything else does
    public class GameSave : MonoBehaviour
    {
        public const int Version = 10;           // of these scripts
        public const int Format = 1;            // of the file
        const float Every = 15f;                // seconds between two saves
        const float Again = 3f;                 // seconds until the next try, when it didn't work
        const float Patience = 5f;              // seconds to wait for the stations when the game starts

        public static GameSave Instance { get; private set; }

        public static string FilePath { get { return Path.Combine(Application.persistentDataPath, "LLASO_Save.json"); } }
        static string OlderPath { get { return FilePath + ".older"; } }        // the one before, in case the newest can't be read
        static string FreshPath { get { return FilePath + ".new"; } }
        static string LastPlayPath { get { return FilePath + ".last-play"; } }
        static string BrokenPath { get { return FilePath + ".broken"; } }
        static string BeforePath { get { return FilePath + ".before-new-game"; } }

        DeliveryManager deliveries;
        SupplyShop shop;
        SaveFile file = new SaveFile();
        readonly Dictionary<string, Supply> catalog = new Dictionary<string, Supply>();
        string written;
        int startBudget;
        bool loaded, canSaveMission;
        float nextSave;
        string trouble;                         // what goes wrong with saving right now

        // What the robots of this pack learned. A robot that wakes up late still gets its training, and until then what the file
        // says about it stays as it is.
        class Learner { public Func<bool> here; public Action load, save; public bool has; }
        Learner[] learners;

        // Other packs can keep something with the training: a name, and how to write and read it as text. "load" gets an empty text when
        // everything starts all over. It may be called at any time, also after the game was loaded.
        class Extra { public string name; public Func<string> save; public Action<string> load; }
        static readonly List<Extra> extras = new List<Extra>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void NoExtras() { extras.Clear(); }

        public static void Also(string name, Func<string> save, Action<string> load)
        {
            extras.RemoveAll(e => e.name == name);
            Extra extra = new Extra { name = name, save = save, load = load };
            extras.Add(extra);
            AlsoState state = Instance != null && Instance.loaded ? Instance.file.training.also.Find(a => a.name == name) : null;
            if (state != null) Give(extra, state.text);
        }

        static void Give(Extra e, string text)
        {
            try { e.load(text ?? ""); }                         // it shouldn't stop the rest from loading
            catch (Exception x) { Debug.LogWarning("Saved game: " + e.name + " couldn't be loaded. " + x); }
        }

        void Awake()
        {
            Instance = this;
            if (GetComponent<MissionFinish>() == null) gameObject.AddComponent<MissionFinish>();        // the timer, and winning
        }

        IEnumerator Start()
        {
            deliveries = GetComponent<DeliveryManager>();
            shop = FindFirstObjectByType<SupplyShop>(FindObjectsInactive.Include);
            if (shop != null) startBudget = shop.budget;
            learners = new[]
            {
                new Learner { here = () => AlphaStation.Instance != null && AlphaStation.Instance.Ready, load = () => AlphaStation.Instance.ReadLessons(file.training.alpha), save = () => file.training.alpha = AlphaStation.Instance.WriteLessons() },
                new Learner { here = () => CartRobot.Instance != null, load = () => CartRobot.Instance.Load(file.training.delta), save = () => file.training.delta = CartRobot.Instance.Save() },
                new Learner { here = () => PackRobot.Instance != null, load = () => PackRobot.Instance.Load(file.training.hotel), save = () => file.training.hotel = PackRobot.Instance.Save() },
                new Learner { here = () => BobCrane.Instance != null, load = () => BobCrane.Instance.Load(file.training.bob), save = () => file.training.bob = BobCrane.Instance.Save() },
            };
            for (int i = 0; i < 3; i++) yield return null;                   // the stations set themselves up in the first two frames
            for (float t = 0f; t < Patience && !StationsReady(); t += Time.unscaledDeltaTime) yield return null;       // or a bit later, on a slow computer
            Load();
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void OnApplicationQuit() { Save(20); }                              // also when Play is stopped in the editor

        void OnDisable() { CloseScreen(true); }

        // ---------------------------------------------------------------- saving

        // Other scripts can call this too, for example right before another scene is loaded.
        public void SaveNow() { Save(3); }

        void Save(int tries)
        {
            if (!loaded) return;                    // or an empty game would replace the saved one
            nextSave = Time.unscaledTime + Every;
            string problem;
            try
            {
                problem = Collect();
                string text = JsonUtility.ToJson(file);
                if (text != written)
                {
                    file.savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
                    text = JsonUtility.ToJson(file);
                    WriteFile(text, tries);
                    written = text;
                }
            }
            catch (Exception e)
            {
                problem = e.ToString();
                nextSave = Time.unscaledTime + Again;
            }
            if ((problem != null) == (trouble != null)) return;
            trouble = problem;                      // only when it starts and when it is over, not every few seconds
            if (problem != null) Debug.LogWarning("Saved game: not everything could be saved. It keeps trying. " + problem);
            else Debug.Log("Saved game: saving works again.");
            Tell(problem != null ? "Not everything could be saved. It keeps trying." : "Saving works again.", 8f);
        }

        // First next to the old one, so there is always a complete file. When it stops halfway, the next Play finds the new one.
        static void WriteFile(string text, int tries)
        {
            Parse(text);                                                    // never replace a good file with one that can't be read
            Patiently(tries, () => File.WriteAllText(FreshPath, text));
            Patiently(tries, () =>
            {
                if (File.Exists(FilePath))
                {
                    if (Readable(FilePath)) TryCopy(FilePath, OlderPath);       // a damaged one must not replace the good one before it
                    File.Delete(FilePath);
                }
                File.Move(FreshPath, FilePath);
            });
        }

        // A virus scanner or a backup program can hold a file for a moment.
        static void Patiently(int tries, Action what)
        {
            for (int i = 1; ; i++)
                try { what(); return; }
                catch (Exception e)
                {
                    if (i >= tries || !(e is IOException || e is UnauthorizedAccessException)) throw;
                    System.Threading.Thread.Sleep(25);
                }
        }

        static SaveFile Parse(string text)
        {
            SaveFile f = JsonUtility.FromJson<SaveFile>(text);
            if (f == null || f.version < 1 || f.version > Format || string.IsNullOrEmpty(f.savedAt) || f.training == null || f.mission == null) throw new Exception("not a save file of this version");
            return f;
        }

        static bool Readable(string path)
        {
            try { return Parse(File.ReadAllText(path)) != null; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { throw; }      // it is only locked
            catch (Exception) { return false; }
        }

        static bool TryCopy(string from, string to)
        {
            try { File.Copy(from, to, true); return true; }
            catch (Exception e) { Debug.LogWarning("Saved game: no copy could be made. " + e.Message); return false; }
        }

        // What can't be collected keeps what the file already had, and doesn't stop the rest. Returns what went wrong, or null.
        string Collect()
        {
            string problem = null;
            foreach (Learner l in learners)
                try { if (l.has && l.here()) l.save(); }
                catch (Exception x) { problem = x.ToString(); }
            foreach (Extra e in extras)
                try
                {
                    string text = e.save();
                    AlsoState state = file.training.also.Find(a => a.name == e.name);
                    if (state == null) file.training.also.Add(state = new AlsoState { name = e.name });
                    state.text = text ?? "";
                }
                catch (Exception x) { problem = e.name + ": " + x; }
            if (!canSaveMission || !StationsReady()) return problem;
            try { CollectMission(); }
            catch (Exception x) { problem = x.ToString(); }
            return problem;
        }

        void CollectMission()
        {
            Mission m = new Mission();
            if (shop != null) m.budget = shop.budget;
            if (MissionFinish.Instance != null) MissionFinish.Instance.Write(m);
            HashSet<SupplyItem> inTrucks = deliveries.InTrucks();
            var numbers = new Dictionary<SupplyItem, int>();
            foreach (SupplyItem i in AllItems())
            {
                if (i.Gone || inTrucks.Contains(i)) continue;
                numbers[i] = m.items.Count;
                m.items.Add(new ItemState { id = i.id, damaged = i.damaged, inspected = i.inspected, bonus = i.bonus, wise = i.wise, at = Real(BobCrane.PlaceToSave(i.transform)), turn = Real(i.transform.rotation) });
            }
            Func<SupplyItem, int> number = i =>
            {
                int n;
                return i != null && numbers.TryGetValue(i, out n) ? n : -1;
            };
            deliveries.Write(m, number);
            CartStation.Instance.Write(m, number);
            if (StorageStation.Instance != null) StorageStation.Instance.Write(m, number);
            LoadingStation.Instance.Write(m, number, PackingStation.Instance.Write(m, number));
            m.robots = RobotStates.Write();
            file.mission = m;
            file.hasMission = true;
        }

        // Physics can go wrong, and a place that is no number can't be read again.
        static bool IsReal(float f) { return !float.IsNaN(f) && !float.IsInfinity(f); }
        Vector3 Real(Vector3 v) { return IsReal(v.x) && IsReal(v.y) && IsReal(v.z) ? v : deliveries.InspectionPoint; }
        static Quaternion Real(Quaternion q) { return IsReal(q.x + q.y + q.z + q.w) ? q : Quaternion.identity; }

        static SupplyItem[] AllItems() { return FindObjectsByType<SupplyItem>(FindObjectsInactive.Include, FindObjectsSortMode.None); }

        // A mission is only loaded and saved as a whole.
        bool StationsReady()
        {
            return deliveries != null && deliveries.Ready && CartStation.Instance != null && CartStation.Instance.Ready &&
                   PackingStation.Instance != null && PackingStation.Instance.Ready && LoadingStation.Instance != null && LoadingStation.Instance.Ready;
        }

        // ---------------------------------------------------------------- loading

        void Load()
        {
            AlphaStation alpha = AlphaStation.Instance;
            TextAsset csv = shop != null ? shop.catalog : alpha != null ? alpha.catalog : null;
            try { foreach (Supply s in SupplyCatalog.Read(csv)) catalog[s.id] = s; }
            catch (Exception e) { Debug.LogWarning("Saved game: the item catalog can't be read. " + e); }

            List<string> from;
            List<SaveFile> found = ReadFiles(out from);
            canSaveMission = StationsReady() && catalog.Count > 0;          // without the catalog every supply would be gone, for good
            if (!canSaveMission) Debug.LogWarning("Saved game: the item catalog, the shop, the carts, the packing station or the rolling racks aren't in this scene, so only what the robots learned is saved. A saved mission stays in the file.");
            if (found.Count == 0)
            {
                foreach (Learner l in learners) l.has = l.here();
                ForgetLogin();                               // a new game begins at the login
                loaded = true;
                ConnectButton();
                Debug.Log("Saved game: version " + Version + " is running. A new game starts.");
                return;
            }

            // The newest one, or else the one before it. When none of them loads completely: as much as possible of the newest one.
            string first = null, problem = null;
            int used = 0;
            for (; used < found.Count; used++)
            {
                file = found[used];
                problem = Apply(false);
                if (problem == null) break;
                if (first == null) first = problem;
            }
            if (problem != null)
            {
                file = found[used = 0];
                Apply(true);
            }
            int lost = canSaveMission && file.hasMission ? file.mission.items.FindAll(i => !catalog.ContainsKey(i.id)).Count : 0;
            if (first != null || lost > 0)
            {
                string copy = KeepBroken(from[0]);                          // before the next save replaces it
                Debug.LogWarning("Saved game: " + (lost > 0 ? lost + " supplies aren't in the item catalog any more. " : "") + (first == null ? "" : problem == null ? "The newest one couldn't be loaded, so the one before it is used. " : "A part of it couldn't be loaded. ") + "A copy is kept at " + copy + "\n" + first);
                Tell(first != null && problem == null ? "Welcome back! The newest save was damaged, so this is the one before it." : "Saved game: a part of it couldn't be loaded.", 10f);
            }
            else
            {
                Tell("Welcome back! Your saved game is loaded.", 5f);
                Debug.Log("Saved game: version " + Version + " is running. Loaded the game from " + file.savedAt + ", with " + (file.hasMission ? file.mission.items.Count : 0) + " supplies.\n" + FilePath);
            }
            if (problem == null) TryCopy(from[used], LastPlayPath);
            loaded = true;
            nextSave = Time.unscaledTime + Every;
            ConnectButton();
        }

        // Puts "file" in the game. Returns what went wrong, or null. With "anyway" it goes on after a problem.
        string Apply(bool anyway)
        {
            string problem = null;
            try { ApplyTraining(); }
            catch (Exception e) { problem = e.ToString(); }
            if (canSaveMission && file.hasMission && (problem == null || anyway))
                try { ApplyMission(anyway); }
                catch (Exception e) { problem = e.ToString(); }
            return problem;
        }

        // Every file that can be read, the newest one first, and where it came from.
        static List<SaveFile> ReadFiles(out List<string> from)
        {
            var all = new List<SaveFile>();
            from = new List<string>();
            foreach (string path in new[] { FilePath, FreshPath, OlderPath, LastPlayPath })
            {
                if (!File.Exists(path)) continue;
                try
                {
                    SaveFile f = null;
                    Patiently(20, () => f = Parse(File.ReadAllText(path)));
                    // Usually .new is gone. When it is complete, only the last step of that save was missing.
                    bool newest = path == FreshPath && all.Count > 0 && string.CompareOrdinal(f.savedAt, all[0].savedAt) >= 0;
                    all.Insert(newest ? 0 : all.Count, f);
                    from.Insert(newest ? 0 : from.Count, path);
                }
                catch (Exception e)
                {
                    if (path == FreshPath) continue;                        // that save was cut off, the others are complete
                    if (path == FilePath) KeepBroken(path);
                    Debug.LogWarning("Saved game: " + path + " can't be read. " + e.Message);
                }
            }
            return all;
        }

        // Each one gets a name of its own, so a second accident doesn't replace the copy of the first one.
        static string KeepBroken(string path)
        {
            string to = BrokenPath + DateTime.Now.ToString("-yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture);
            TryCopy(path, to);
            return to;
        }

        void ApplyTraining()
        {
            foreach (Learner l in learners)
            {
                l.has = l.here();
                if (l.has) l.load();
            }
            foreach (Extra e in extras)
            {
                AlsoState state = file.training.also.Find(a => a.name == e.name);
                Give(e, state != null ? state.text : "");
            }
        }

        List<RobotState> late;                                  // of robots that weren't there yet

        // A robot that wasn't there yet when the game was loaded.
        void TeachLate()
        {
            if (late != null && late.Count > 0)
                try { late = RobotStates.Read(late); }
                catch (Exception e) { late = null; Debug.LogWarning("Saved game: a robot couldn't go back to where it was. " + e); }
            foreach (Learner l in learners)
            {
                if (l.has || !l.here()) continue;
                l.has = true;
                try { l.load(); }
                catch (Exception e) { Debug.LogWarning("Saved game: a robot couldn't get its training back. " + e); }
            }
        }

        // Clears the whole warehouse and puts everything back the way it is in "file". All in one frame.
        void ApplyMission(bool anyway = false)
        {
            Mission m = file.mission;
            Action<Action> step = what =>
            {
                try { what(); }
                catch (Exception e) { if (!anyway) throw; Debug.LogWarning("Saved game: a part is left out. " + e); }
            };
            late = null;
            if (CartRobot.Instance != null) step(CartRobot.Instance.StartFresh);
            if (PackRobot.Instance != null) step(PackRobot.Instance.StartFresh);
            if (RackRobot.Instance != null) step(RackRobot.Instance.StartFresh);
            if (SupportRobot.Instance != null) step(SupportRobot.Instance.StartFresh);
            if (BobCrane.Instance != null) step(BobCrane.Instance.StartFresh);
            if (Breakdowns.Instance != null) step(Breakdowns.Instance.StartFresh);
            step(LoadingStation.Instance.Clear);
            step(PackingStation.Instance.Clear);
            step(CartStation.Instance.Clear);
            step(deliveries.Clear);
            foreach (SupplyItem i in AllItems()) i.Remove();

            var items = new List<SupplyItem>();
            foreach (CtbState c in m.ctbs) c.at = InTheBuilding(c.at, Vector3.one * 0.6f);
            foreach (ItemState state in m.items)
            {
                Supply s;
                if (!catalog.TryGetValue(state.id, out s)) { items.Add(null); continue; }        // not in the catalog any more
                SupplyItem item = SupplyItem.Create(s, transform, state.damaged);
                item.inspected = state.inspected;
                if (state.bonus) item.MakeBonus();
                item.wise = state.wise;
                item.transform.SetPositionAndRotation(InTheBuilding(state.at, s.size), state.turn);
                item.LeaveBelt();
                items.Add(item);
            }
            var sorted = new List<SupplyItem>();
            var ctbs = new List<CtbBag>();
            step(() => sorted = deliveries.Read(m, items, catalog));
            step(() => CartStation.Instance.Read(m, items, sorted));
            step(() => ctbs = PackingStation.Instance.Read(m, items));
            step(() => LoadingStation.Instance.Read(m, items, ctbs));
            if (shop != null) step(() => shop.StartWith(file.hasMission ? m.budget : startBudget));
            if (MissionFinish.Instance != null) step(() => MissionFinish.Instance.Read(m));
            Physics.SyncTransforms();
            // everything stands in its place now, so the robots can go on with it. In a new mission they start at their stations
            step(() => { if (m.robots == null || m.robots.Count == 0) RobotStates.Home(); else late = RobotStates.Read(m.robots); });
        }

        // What fell through the floor would keep falling. It comes back on the warehouse floor.
        Vector3 InTheBuilding(Vector3 at, Vector3 size)
        {
            Vector3 middle = deliveries.InspectionPoint, free;
            if (at.y > middle.y - 4f) return at;
            Physics.SyncTransforms();
            return BobCrane.Instance != null && BobCrane.Instance.FreeFloor(middle, size, out free) ? free + Vector3.up * size.y * 0.5f : middle + Vector3.up;
        }

        // For the stations, when they read their part. A number outside of the list gives null.
        public static T At<T>(List<T> list, int i) where T : class { return i >= 0 && i < list.Count ? list[i] : null; }

        public static Spot Spot(PlaceState p) { return new Spot { min = p.min, size = p.size, turn = Mathf.Clamp(p.turn, 0, BagSpace.Turns.Length - 1) }; }

        // ---------------------------------------------------------------- starting again

        // The office computer asks for the login again. An older ComputerScreen doesn't know that yet, and stays as it is.
        static void ForgetLogin()
        {
            System.Reflection.MethodInfo forget = typeof(ComputerScreen).GetMethod("ForgetLogin", Type.EmptyTypes);
            if (forget != null) forget.Invoke(null, null);
        }

        // The warehouse is empty and the money is back. The robots only forget what they learned when "robotsToo" is on.
        public void NewGame(bool robotsToo)
        {
            if (!loaded) return;
            SaveNow();
            TryCopy(FilePath, BeforePath);
            file.hasMission = false;
            file.mission = new Mission();
            if (robotsToo)
            {
                file.training = new Training();
                ApplyTraining();
            }
            if (canSaveMission && StationsReady()) ApplyMission();
            SaveNow();
            ForgetLogin();                                   // a new game begins at the login
            Tell(robotsToo ? "A new game. The robots have to learn everything again." : "A new mission. The robots still know their jobs.", 6f);
        }

        static void Tell(string text, float seconds) { if (CartStation.Instance != null) CartStation.Instance.Tell(text, seconds); }

        // ---------------------------------------------------------------- the SAVED GAME button on the office computer

        const string Label = "SAVED GAME";
        Button button;
        SaveScreen screen;
        bool open;
        int closedFrame = -1;
        ComputerScreen[] computers = new ComputerScreen[0];

        public bool IsOpen { get { return open; } }

        // Takes the last button on the desktop that has no job yet. The scene itself isn't changed.
        void ConnectButton()
        {
            if (shop == null || shop.mainPanels == null) return;
            foreach (Button b in shop.mainPanels.GetComponentsInChildren<Button>(true))
            {
                TMP_Text text = b.GetComponentInChildren<TMP_Text>(true);
                if (text != null && text.text != null && text.text.Contains("BUTTON ONE")) button = b;
            }
            if (button == null)
            {
                Debug.Log("Saved game: every button on the computer's desktop is in use. A new game can be started with LLASO > Saved Game.");
                return;
            }
            button.GetComponentInChildren<TMP_Text>(true).text = Label;
            button.onClick.AddListener(OpenScreen);
            computers = FindObjectsByType<ComputerScreen>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        }

        public void OpenScreen()
        {
            if (open || !loaded) return;
            SaveNow();
            if (screen == null) screen = new SaveScreen(transform, AlphaStation.Instance != null ? AlphaStation.Instance.font : null, this);
            screen.Show(Summary());
            open = true;
            closedFrame = -1;
            foreach (ComputerScreen c in computers) if (c != null) c.inputLocked = true;       // Esc closes this first, not the computer
        }

        public void CloseScreen() { CloseScreen(false); }

        void CloseScreen(bool atOnce)
        {
            if (open)
            {
                open = false;
                screen.Hide();
                closedFrame = Time.frameCount;
            }
            if (atOnce && closedFrame >= 0) GiveKeysBack();
        }

        // Not in the same frame, or the computer would react to the same Esc.
        void GiveKeysBack()
        {
            closedFrame = -1;
            foreach (ComputerScreen c in computers) if (c != null) c.inputLocked = false;
        }

        // The eight lines on the screen.
        public string[] Summary()
        {
            AlphaStation alpha = AlphaStation.Instance;
            BravoStation bravo = BravoStation.Instance;
            CartRobot delta = CartRobot.Instance;
            PackRobot hotel = PackRobot.Instance;
            RackRobot echo = RackRobot.Instance;
            GolfRobot golf = GolfRobot.Instance;
            BobCrane bob = BobCrane.Instance;
            LoadingStation loading = LoadingStation.Instance;
            return new[]
            {
                loading != null && loading.Ready ? loading.Loaded + " of " + loading.Needed + " items loaded" : "-",
                alpha != null && alpha.Ready ? "Knows " + alpha.Lessons.Known + " of " + alpha.Lessons.lessons.Count : "-",
                bravo != null ? "Checks " + bravo.Known + " of " + bravo.Lessons.Count + " CTB sizes alone" : "-",
                delta == null ? "-" : delta.Lesson.known ? "Moves the carts alone" : "Watched " + delta.Lesson.inARow + " of " + delta.Lesson.need,
                hotel == null ? "-" : hotel.Lesson.known ? "Packs CTBs alone" : "Watched " + hotel.Lesson.inARow + " of " + hotel.Lesson.need,
                echo == null ? "-" : echo.Lesson.known ? "Carries the racks alone" : "Watched " + echo.Lesson.inARow + " of " + echo.Lesson.need,
                golf == null ? "-" : golf.Lesson.known ? "Installs the racks alone" : "Watched " + golf.Lesson.inARow + " of " + golf.Lesson.need,
                bob == null ? "-" : bob.Lesson.known ? "Lifts the heavy cargo alone" : "Watched " + bob.Lesson.inARow + " of " + bob.Lesson.need,
            };
        }

        void Update()
        {
            if (!loaded) return;
            TeachLate();
            if (Time.unscaledTime >= nextSave) SaveNow();
            if (open)
            {
                Keyboard k = Keyboard.current;
                if ((k != null && k.escapeKey.wasPressedThisFrame) || button == null || !button.gameObject.activeInHierarchy) CloseScreen(false);
            }
            else if (closedFrame >= 0 && Time.frameCount > closedFrame + 1) GiveKeysBack();
        }

        // ---------------------------------------------------------------- LLASO > Saved Game

#if UNITY_EDITOR
        const string Menu = "LLASO/Saved Game/";

        [UnityEditor.MenuItem(Menu + "New Mission (robots keep their training)")]
        static void MenuNewMission() { MenuNew(false); }

        [UnityEditor.MenuItem(Menu + "Start All Over (robots forget everything)")]
        static void MenuStartOver() { MenuNew(true); }

        [UnityEditor.MenuItem(Menu + "Show the Save File")]
        static void MenuShow() { UnityEditor.EditorUtility.RevealInFinder(File.Exists(FilePath) ? FilePath : Application.persistentDataPath); }

        static void MenuNew(bool robotsToo)
        {
            if (!UnityEditor.EditorUtility.DisplayDialog("Saved game", robotsToo ? "Clear the mission, and let the robots forget everything they learned?" :
                "Clear the mission? The robots keep what they learned.", "Yes", "Cancel")) return;
            if (Application.isPlaying)
            {
                if (Instance != null) Instance.NewGame(robotsToo);
                return;
            }
            List<string> from;
            List<SaveFile> found = ReadFiles(out from);
            if (found.Count == 0) return;                       // there is none, so the next Play is a new game anyway
            SaveFile f = found[0];
            TryCopy(from[0], BeforePath);
            f.hasMission = false;
            f.mission = new Mission();
            if (robotsToo) f.training = new Training();
            WriteFile(JsonUtility.ToJson(f), 20);
            ForgetLogin();
            Debug.Log("Saved game: the next Play starts " + (robotsToo ? "a new game." : "a new mission. The robots keep what they learned."));
        }
#endif
    }
}
