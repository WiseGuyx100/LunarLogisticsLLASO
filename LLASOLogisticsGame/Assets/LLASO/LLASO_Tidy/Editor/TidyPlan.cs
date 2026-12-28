using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace LLASO.Tidy
{
    // One file or folder that can move.
    public class TidyMove
    {
        public string group, from, to;
        public string stay;                 // why it has to stay where it is, or null
        public bool on = true;
    }

    // What belongs where, and what the project looks like right now. This only looks, it changes nothing.
    public class TidyPlan
    {
        public const string Gameplay = "LLASO gameplay packs", Map = "LLASO map packs", Robots = "Robots", Vehicles = "Vehicles",
            Downloads = "Downloads lying loose in Assets", Nature = "Trees, grass and terrain", Packs = "Asset packs",
            Other = "Scenes, scripts and settings", Leftovers = "Leftovers: nothing in the project uses these";

        // From, to. A folder that only holds another folder of the same name is unwrapped.
        static readonly string[][] Rules =
        {
            new[] { Gameplay, "LLASO_Carts", "LLASO/Gameplay/LLASO_Carts" },
            new[] { Gameplay, "LLASO_Loading", "LLASO/Gameplay/LLASO_Loading" },
            new[] { Gameplay, "LLASO_Packing", "LLASO/Gameplay/LLASO_Packing" },
            new[] { Gameplay, "LLASO_PlayMode", "LLASO/Gameplay/LLASO_PlayMode" },
            new[] { Gameplay, "LLASO_Robots", "LLASO/Gameplay/LLASO_Robots" },
            new[] { Gameplay, "LLASO_Save", "LLASO/Gameplay/LLASO_Save" },
            new[] { Gameplay, "LLASO_Sorting", "LLASO/Gameplay/LLASO_Sorting" },
            new[] { Gameplay, "Scenes/TestGame/Scripts/LLASO_Orders", "LLASO/Gameplay/LLASO_Orders" },
            new[] { Gameplay, "Scenes/TestGame/Scripts/LLASO_Manifest", "LLASO/Gameplay/LLASO_Manifest" },

            new[] { Map, "Prefabs/LLASO_Exterior", "LLASO/Map/LLASO_Exterior" },
            new[] { Map, "Prefabs/LLASO_L2Rooms", "LLASO/Map/LLASO_L2Rooms" },
            new[] { Map, "Prefabs/LLASO_Lobby", "LLASO/Map/LLASO_Lobby" },
            new[] { Map, "Prefabs/LLASO_Office", "LLASO/Map/LLASO_Office" },
            new[] { Map, "Prefabs/LLASO_OpenArea", "LLASO/Map/LLASO_OpenArea" },
            new[] { Map, "Prefabs/LLASO_RobotHangar", "LLASO/Map/LLASO_RobotHangar" },
            new[] { Map, "Prefabs/LLASO_Town", "LLASO/Map/LLASO_Town" },
            new[] { Map, "Prefabs/LLASO_Warehouse_Playable", "LLASO/Map/LLASO_Warehouse_Playable" },
            new[] { Map, "LLASO_MoonLook", "LLASO/Map/LLASO_MoonLook" },

            new[] { Robots, "Prefabs/PixelPackers_InspectionRobot", "Robots/Alpha" },
            new[] { Robots, "Prefabs/BravoRobot", "Robots/Bravo" },
            new[] { Robots, "Prefabs/PP_InspectorBot", "Robots/Charlie" },
            new[] { Robots, "Prefabs/DeltaAsset/PixelPackers_TransportBot_NoFace", "Robots/Delta" },
            new[] { Robots, "Prefabs/EchoAsset/PixelPackers_TransportBot", "Robots/Echo" },
            new[] { Robots, "Prefabs/FoxtrotAsset/PixelPackers_LiftBot", "Robots/Foxtrot" },
            new[] { Robots, "Prefabs/GolfAsset/PixelPackers_RailArm", "Robots/Golf" },
            new[] { Robots, "Prefabs/HotelAsset/PixelPackers_InstallerRobot", "Robots/Hotel" },
            new[] { Robots, "LLASO_Downloads/Bob", "Robots/Bob" },
            new[] { Robots, "Prefabs/LunarAMR.cs", "Robots/LunarAMR.cs" },

            new[] { Vehicles, "Prefabs/ElectricTug_CyberHex_V6", "Vehicles/Scripts/ElectricTug_CyberHex_V6" },
            new[] { Vehicles, "Prefabs/HexGorillaCart_Small", "Vehicles/Scripts/HexGorillaCart_Small" },
            new[] { Vehicles, "Prefabs/HexPackMule_Medium", "Vehicles/Scripts/HexPackMule_Medium" },

            new[] { Nature, "Grass", "Environment/Grass" },
            new[] { Nature, "Tree.prefab", "Environment/Trees/Tree.prefab" },
            new[] { Nature, "Tree_Textures", "Environment/Trees/Tree_Textures" },       // Unity looks for these next to the tree
            new[] { Nature, "Prefabs/Tree", "Environment/Trees/Tree" },
            new[] { Nature, "New Terrain.asset", "Environment/Terrain/New Terrain.asset" },
            new[] { Nature, "NewLayer.terrainlayer", "Environment/Terrain/NewLayer.terrainlayer" },

            new[] { Packs, "Sci Fi Modular Pack", "Asset Packs/Sci Fi Modular Pack" },
            new[] { Packs, "Lunar Landscape 3D", "Asset Packs/Lunar Landscape 3D" },
            new[] { Packs, "UnityTechnologies", "Asset Packs/UnityTechnologies" },
            new[] { Packs, "Solodream", "Asset Packs/Solodream" },

            new[] { Other, "GameTest_WarehouseLighting.unity", "Scenes/GameTest_WarehouseLighting.unity" },
            new[] { Other, "Ai-try", "Scenes/Ai-try" },
            new[] { Other, "CameraControls", "Scenes/TestGame/Scripts/CameraControls" },
            new[] { Other, "InputSystem_Actions.inputactions", "Settings/InputSystem_Actions.inputactions" },
            new[] { Other, "WarehouseLamp.mat", "Materials/Warehouse/WarehouseLamp.mat" },
            new[] { Other, "WarehouseCeilingLamp.mat", "Materials/Warehouse/WarehouseCeilingLamp.mat" },
            new[] { Other, "Warehouse_ModelLighting.prefab", "Prefabs/Warehouse_ModelLighting.prefab" },
            new[] { Other, "Readme.asset", "Leftovers/Unity Template/Readme.asset" },
            new[] { Other, "TutorialInfo", "Leftovers/Unity Template/TutorialInfo" },
            new[] { Other, "_Recovery", "Leftovers/Recovered Scenes" },
        };

        // Downloaded folders that were dropped straight into Assets. Loose files there are found by their type.
        static readonly string[] LooseFolders =
        {
            "first-aid-kit (1)", "free-garage-door-roll-up-door", "hanging-flag-united-states", "iphone-and-wireless-charger",
            "mini-cooler", "modular_electricity_poles_2k.blend (1)", "mounted_fluorescent_lights_2k.blend (1)", "platform-trolley (1)",
            "simple-exit-sign", "simple-platform-trolley", "sticky-notes", "telescope", "trashbag_2k.blend", "white-board-asset"
        };

        static readonly HashSet<string> LooseTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".fbx", ".obj", ".glb", ".blend", ".dae", ".step", ".sldprt", ".igs", ".max", ".3ds", ".stl",
            ".rar", ".zip", ".7z", ".jpg", ".jpeg", ".png", ".tga", ".tif"
        };

        // Something that runs, or that Unity finds by its name or place, is never called a leftover.
        static readonly HashSet<string> NeverLeftover = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".cs", ".dll", ".asmdef", ".asmref", ".shader", ".cginc", ".hlsl", ".compute", ".shadergraph"
        };

        public readonly List<TidyMove> moves = new List<TidyMove>();
        public readonly List<string> empty = new List<string>();        // folders with nothing in them

        string[] files;                                                 // every file in Assets
        HashSet<string> folders;
        List<string> spoken;                                            // the places that scripts name in their code

        public static TidyPlan Look()
        {
            TidyPlan plan = new TidyPlan();
            plan.ReadProject();
            foreach (string[] r in Rules) plan.Add(r[0], "Assets/" + r[1], "Assets/" + r[2]);
            plan.AddDownloads();
            plan.FindEmpty();
            return plan;
        }

        void ReadProject()
        {
            string[] all = AssetDatabase.GetAllAssetPaths().Where(p => p.StartsWith("Assets/")).ToArray();
            folders = new HashSet<string>(all.Where(AssetDatabase.IsValidFolder));
            files = all.Where(p => !folders.Contains(p)).ToArray();

            spoken = new List<string>();
            foreach (string p in files)
            {
                if (!p.EndsWith(".cs") || p.EndsWith("/TidyPlan.cs")) continue;
                foreach (Match m in Regex.Matches(File.ReadAllText(p), "\"(Assets/[^\"\\n]+)\"")) spoken.Add(m.Groups[1].Value.TrimEnd('/'));
            }
        }

        bool Exists(string path) { return folders.Contains(path) || Array.IndexOf(files, path) >= 0; }

        void Add(string group, string from, string to)
        {
            if (!Exists(from)) return;
            from = Unwrap(from);
            TidyMove m = new TidyMove { group = group, from = from, to = to };
            m.stay = WhyStay(from, to);
            if (m.stay != null) m.on = false;
            moves.Add(m);
        }

        // LLASO_Town/LLASO_Town/... becomes LLASO_Town/...
        string Unwrap(string path)
        {
            while (folders.Contains(path))
            {
                string inner = path + "/" + Path.GetFileName(path);
                if (!folders.Contains(inner)) break;
                if (files.Any(f => f.StartsWith(path + "/") && !f.StartsWith(inner + "/"))) break;
                path = inner;
            }
            return path;
        }

        string WhyStay(string from, string to)
        {
            if (Exists(to)) return "there is already something at " + Short(to);
            foreach (string s in spoken)
                if ((s == from || s.StartsWith(from + "/")) && Exists(s)) return "a script looks for it at exactly this place";

            // Windows can't open very long paths.
            int root = Application.dataPath.Length - "Assets".Length, extra = to.Length - from.Length;
            if (extra > 0 && files.Any(f => (f == from || f.StartsWith(from + "/")) && root + f.Length + extra + ".meta".Length > 250))
                return "its path would get too long for Windows";
            return null;
        }

        void AddDownloads()
        {
            HashSet<string> planned = new HashSet<string>(moves.Select(m => m.from));
            List<string> loose = new List<string>(), kept = new List<string>();

            foreach (string name in LooseFolders) if (folders.Contains("Assets/" + name)) loose.Add("Assets/" + name);
            foreach (string f in files) if (Parent(f) == "Assets" && LooseTypes.Contains(Path.GetExtension(f)) && !planned.Contains(f)) loose.Add(f);

            foreach (string place in new[] { "Assets/LLASO_Downloads", "Assets/LLASO_Downloads/Extras" })
            {
                kept.AddRange(folders.Where(f => Parent(f) == place && f != "Assets/LLASO_Downloads/Extras" && !planned.Contains(f)));
                kept.AddRange(files.Where(f => Parent(f) == place));
            }
            foreach (string place in new[] { "Assets/Scenes", "Assets/Scenes/TestGame", "Assets/Scenes/TestGame/Scripts" })
                kept.AddRange(files.Where(f => Parent(f) == place && (LooseTypes.Contains(Path.GetExtension(f)) || f.EndsWith(".terrainlayer"))));

            HashSet<string> unused = Unused(loose.Concat(kept).ToList());
            foreach (string f in loose)
                if (unused.Contains(f)) Add(Leftovers, f, Free("Assets/Leftovers/" + Path.GetFileName(f)));
                else Add(Downloads, f, "Assets/LLASO_Downloads/Extras/" + Path.GetFileName(f));
            foreach (string f in kept)
                if (unused.Contains(f)) Add(Leftovers, f, Free("Assets/Leftovers/" + Path.GetFileName(f)));
        }

        // Which of these does nothing else in the project use? Everything outside of them counts, so not only the open scene.
        HashSet<string> Unused(List<string> items)
        {
            HashSet<string> set = new HashSet<string>(items), unused = new HashSet<string>(items);
            Dictionary<string, string> owner = new Dictionary<string, string>();
            foreach (string f in files)
                for (string p = f; p.Length > "Assets".Length; p = Parent(p))
                    if (set.Contains(p)) { owner[f] = p; break; }

            foreach (string f in files)
                if (owner.ContainsKey(f) && NeverLeftover.Contains(Path.GetExtension(f))) unused.Remove(owner[f]);

            string[] others = files.Where(f => !owner.ContainsKey(f) && !f.StartsWith("Assets/_Recovery/") && !f.StartsWith("Assets/Leftovers/")).ToArray();
            foreach (string used in AssetDatabase.GetDependencies(others, true))
                if (owner.ContainsKey(used)) unused.Remove(owner[used]);

            // What a used download needs from another download is used too.
            for (bool again = true; again;)
            {
                again = false;
                string[] keep = files.Where(f => owner.ContainsKey(f) && !unused.Contains(owner[f])).ToArray();
                foreach (string used in AssetDatabase.GetDependencies(keep, true))
                    if (owner.ContainsKey(used) && unused.Remove(owner[used])) again = true;
            }
            return unused;
        }

        // Two leftovers can have the same name, "coffee.fbx" and "coffee.fbx": the second one becomes "coffee 2.fbx".
        string Free(string path)
        {
            string dir = Parent(path), ext = AssetExtension(path), name = Path.GetFileName(path);
            name = name.Substring(0, name.Length - ext.Length);
            string at = path;
            for (int n = 2; Exists(at) || moves.Any(m => string.Equals(m.to, at, StringComparison.OrdinalIgnoreCase)); n++) at = dir + "/" + name + " " + n + ext;
            return at;
        }

        string AssetExtension(string path)
        {
            string ext = Path.GetExtension(path);
            return LooseTypes.Contains(ext) || ext == ".terrainlayer" ? ext : "";
        }

        void FindEmpty()
        {
            HashSet<string> full = new HashSet<string>();
            foreach (string f in files) for (string p = Parent(f); p.Length > "Assets".Length; p = Parent(p)) if (!full.Add(p)) break;
            foreach (string f in folders.OrderBy(f => f)) if (!full.Contains(f) && (Parent(f) == "Assets" || full.Contains(Parent(f))) && TidyWork.Hollow(f)) empty.Add(f);
        }

        public static string Parent(string path)
        {
            int i = path.LastIndexOf('/');
            return i < 0 ? "" : path.Substring(0, i);
        }

        public static string Short(string path) { return path.StartsWith("Assets/") ? path.Substring("Assets/".Length) : path; }
    }
}
