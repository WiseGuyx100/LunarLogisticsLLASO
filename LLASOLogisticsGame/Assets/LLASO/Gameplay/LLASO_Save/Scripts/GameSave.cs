using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using LLASO.Carts;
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
    //   training   what Alpha, Delta, Hotel and Bob have learned
    //   mission    money, orders, trucks, belts, carts, the red racks, CTBs, rolling racks, and every supply that lies around
    // The file is on this computer only (LLASO > Saved Game > Show the Save File). Start again with the SAVED GAME button on the
    // office computer, or in the same menu.
    //
    // DeliveryManager adds this when the game starts, so there is nothing to set up in the scene.
    [DefaultExecutionOrder(-210)]       // sees Esc before anything else does
    public class GameSave : MonoBehaviour
    {
        public const int Version = 5;           // of these scripts
        public const int Format = 1;            // of the file
        const float Every = 15f;                // seconds between two saves

        public static GameSave Instance { get; private set; }

        public static string FilePath { get { return Path.Combine(Application.persistentDataPath, "LLASO_Save.json"); } }
        static string OlderPath { get { return FilePath + ".older"; } }        // the one before, in case the newest can't be read
        static string BrokenPath { get { return FilePath + ".broken"; } }
        static string BeforePath { get { return FilePath + ".before-new-game"; } }

        DeliveryManager deliveries;
        SupplyShop shop;
        SaveFile file = new SaveFile();
        readonly Dictionary<string, Supply> catalog = new Dictionary<string, Supply>();
        string written;
        int startBudget;
        bool loaded, canSaveMission, warned;
        float nextSave;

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

        void Awake() { Instance = this; }

        IEnumerator Start()
        {
            deliveries = GetComponent<DeliveryManager>();
            shop = FindFirstObjectByType<SupplyShop>(FindObjectsInactive.Include);
            if (shop != null) startBudget = shop.budget;
            for (int i = 0; i < 3; i++) yield return null;                   // the stations set themselves up in the first two frames
            Load();
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void OnApplicationQuit() { SaveNow(); }                             // also when Play is stopped in the editor

        void OnDisable() { CloseScreen(true); }

        // ---------------------------------------------------------------- saving

        // Other scripts can call this too, for example right before another scene is loaded.
        public void SaveNow()
        {
            if (!loaded) return;                    // or an empty game would replace the saved one
            nextSave = Time.unscaledTime + Every;
            try
            {
                Collect();
                string text = JsonUtility.ToJson(file);
                if (text == written) return;
                file.savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
                text = JsonUtility.ToJson(file);
                WriteFile(text);
                written = text;
            }
            catch (Exception e)
            {
                if (!warned) Debug.LogWarning("Saved game: it couldn't be saved. " + e);
                warned = true;
            }
        }

        // First next to the old one, so there is always a complete file.
        static void WriteFile(string text)
        {
            string fresh = FilePath + ".new";
            File.WriteAllText(fresh, text);
            if (File.Exists(FilePath))
            {
                File.Copy(FilePath, OlderPath, true);
                File.Delete(FilePath);
            }
            File.Move(fresh, FilePath);
        }

        void Collect()
        {
            AlphaStation alpha = AlphaStation.Instance;
            if (alpha != null && alpha.Ready) file.training.alpha = alpha.WriteLessons();
            if (CartRobot.Instance != null) file.training.delta = CartRobot.Instance.Save();
            if (PackRobot.Instance != null) file.training.hotel = PackRobot.Instance.Save();
            if (BobCrane.Instance != null) file.training.bob = BobCrane.Instance.Save();
            foreach (Extra e in extras)
            {
                string text = e.save();
                AlsoState state = file.training.also.Find(a => a.name == e.name);
                if (state == null) file.training.also.Add(state = new AlsoState { name = e.name });
                state.text = text ?? "";
            }
            if (!canSaveMission || !StationsReady()) return;

            Mission m = new Mission();
            if (shop != null) m.budget = shop.budget;
            HashSet<SupplyItem> inTrucks = deliveries.InTrucks();
            var numbers = new Dictionary<SupplyItem, int>();
            foreach (SupplyItem i in AllItems())
            {
                if (i.Gone || inTrucks.Contains(i)) continue;
                numbers[i] = m.items.Count;
                m.items.Add(new ItemState { id = i.id, damaged = i.damaged, inspected = i.inspected, at = BobCrane.PlaceToSave(i.transform), turn = i.transform.rotation });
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
            file.mission = m;
            file.hasMission = true;
        }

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
            foreach (Supply s in SupplyCatalog.Read(csv)) catalog[s.id] = s;

            SaveFile found = ReadFile();
            canSaveMission = StationsReady();
            if (!canSaveMission) Debug.LogWarning("Saved game: the shop, the carts, the packing station or the rolling racks aren't in this scene, so only what the robots learned is saved.");
            if (found == null) { loaded = true; ConnectButton(); Debug.Log("Saved game: version " + Version + " is running. A new game starts."); return; }

            file = found;
            string problem = null;
            try { ApplyTraining(); }
            catch (Exception e) { problem = e.ToString(); }
            if (canSaveMission && file.hasMission)
                try { ApplyMission(); }
                catch (Exception e) { problem = e.ToString(); }
            if (problem != null)
            {
                KeepCopy(BrokenPath);                           // before the next save replaces it
                Debug.LogWarning("Saved game: a part of it couldn't be loaded. A copy is kept at " + BrokenPath + "\n" + problem);
                Tell("Saved game: a part of it couldn't be loaded.", 10f);
            }
            else
            {
                Tell("Welcome back! Your saved game is loaded.", 5f);
                Debug.Log("Saved game: version " + Version + " is running. Loaded the game from " + file.savedAt + ", with " + (file.hasMission ? file.mission.items.Count : 0) + " supplies.\n" + FilePath);
            }
            loaded = true;
            nextSave = Time.unscaledTime + Every;
            ConnectButton();
        }

        static SaveFile ReadFile()
        {
            bool broken = false;
            foreach (string path in new[] { FilePath, OlderPath })
            {
                if (!File.Exists(path)) continue;
                try
                {
                    SaveFile f = JsonUtility.FromJson<SaveFile>(File.ReadAllText(path));
                    if (f == null || f.version < 1 || f.version > Format || f.training == null || f.mission == null) throw new Exception("not a save file of this version");
                    if (broken) Debug.LogWarning("Saved game: using the one before it.");
                    return f;
                }
                catch (Exception e)
                {
                    if (!broken) KeepCopy(BrokenPath);
                    broken = true;
                    Debug.LogWarning("Saved game: " + path + " can't be read. " + e.Message);
                }
            }
            return null;
        }

        static void KeepCopy(string to)
        {
            try { if (File.Exists(FilePath)) File.Copy(FilePath, to, true); }
            catch (Exception e) { Debug.LogWarning("Saved game: no copy could be made. " + e.Message); }
        }

        void ApplyTraining()
        {
            if (AlphaStation.Instance != null && AlphaStation.Instance.Ready) AlphaStation.Instance.ReadLessons(file.training.alpha);
            if (CartRobot.Instance != null) CartRobot.Instance.Load(file.training.delta);
            if (PackRobot.Instance != null) PackRobot.Instance.Load(file.training.hotel);
            if (BobCrane.Instance != null) BobCrane.Instance.Load(file.training.bob);
            foreach (Extra e in extras)
            {
                AlsoState state = file.training.also.Find(a => a.name == e.name);
                Give(e, state != null ? state.text : "");
            }
        }

        // Clears the whole warehouse and puts everything back the way it is in "file". All in one frame.
        void ApplyMission()
        {
            Mission m = file.mission;
            if (CartRobot.Instance != null) CartRobot.Instance.StartFresh();
            if (PackRobot.Instance != null) PackRobot.Instance.StartFresh();
            if (RackRobot.Instance != null) RackRobot.Instance.StartFresh();
            if (BobCrane.Instance != null) BobCrane.Instance.StartFresh();
            if (Breakdowns.Instance != null) Breakdowns.Instance.StartFresh();
            LoadingStation.Instance.Clear();
            PackingStation.Instance.Clear();
            CartStation.Instance.Clear();
            deliveries.Clear();
            foreach (SupplyItem i in AllItems()) i.Remove();

            var items = new List<SupplyItem>();
            foreach (ItemState state in m.items)
            {
                Supply s;
                if (!catalog.TryGetValue(state.id, out s)) { items.Add(null); continue; }        // not in the catalog any more
                SupplyItem item = SupplyItem.Create(s, transform, state.damaged);
                item.inspected = state.inspected;
                item.transform.SetPositionAndRotation(state.at, state.turn);
                item.LeaveBelt();
                items.Add(item);
            }
            List<SupplyItem> sorted = deliveries.Read(m, items, catalog);
            CartStation.Instance.Read(m, items, sorted);
            LoadingStation.Instance.Read(m, items, PackingStation.Instance.Read(m, items));
            if (shop != null) shop.StartWith(file.hasMission ? m.budget : startBudget);
            Physics.SyncTransforms();
        }

        // For the stations, when they read their part. A number outside of the list gives null.
        public static T At<T>(List<T> list, int i) where T : class { return i >= 0 && i < list.Count ? list[i] : null; }

        public static Spot Spot(PlaceState p) { return new Spot { min = p.min, size = p.size, turn = Mathf.Clamp(p.turn, 0, BagSpace.Turns.Length - 1) }; }

        // ---------------------------------------------------------------- starting again

        // The warehouse is empty and the money is back. The robots only forget what they learned when "robotsToo" is on.
        public void NewGame(bool robotsToo)
        {
            if (!loaded) return;
            SaveNow();
            KeepCopy(BeforePath);
            file.hasMission = false;
            file.mission = new Mission();
            if (robotsToo)
            {
                file.training = new Training();
                ApplyTraining();
            }
            if (canSaveMission && StationsReady()) ApplyMission();
            SaveNow();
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

        // The six lines on the screen.
        public string[] Summary()
        {
            AlphaStation alpha = AlphaStation.Instance;
            CartRobot delta = CartRobot.Instance;
            PackRobot hotel = PackRobot.Instance;
            RackRobot echo = RackRobot.Instance;
            BobCrane bob = BobCrane.Instance;
            LoadingStation loading = LoadingStation.Instance;
            return new[]
            {
                loading != null && loading.Ready ? loading.Loaded + " of " + loading.Needed + " items loaded" : "-",
                alpha != null && alpha.Ready ? "Knows " + alpha.Lessons.Known + " of " + alpha.Lessons.lessons.Count : "-",
                delta == null ? "-" : delta.Lesson.known ? "Moves the carts alone" : "Watched " + delta.Lesson.inARow + " of " + delta.Lesson.need,
                hotel == null ? "-" : hotel.Lesson.known ? "Packs CTBs alone" : "Watched " + hotel.Lesson.inARow + " of " + hotel.Lesson.need,
                echo == null ? "-" : echo.Lesson.known ? "Carries the racks alone" : "Watched " + echo.Lesson.inARow + " of " + echo.Lesson.need,
                bob == null ? "-" : bob.Lesson.known ? "Lifts the heavy cargo alone" : "Watched " + bob.Lesson.inARow + " of " + bob.Lesson.need,
            };
        }

        void Update()
        {
            if (!loaded) return;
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
            SaveFile f = ReadFile();
            if (f == null) return;                              // there is none, so the next Play is a new game anyway
            KeepCopy(BeforePath);
            f.hasMission = false;
            f.mission = new Mission();
            if (robotsToo) f.training = new Training();
            WriteFile(JsonUtility.ToJson(f));
            Debug.Log("Saved game: the next Play starts " + (robotsToo ? "a new game." : "a new mission. The robots keep what they learned."));
        }
#endif
    }
}
