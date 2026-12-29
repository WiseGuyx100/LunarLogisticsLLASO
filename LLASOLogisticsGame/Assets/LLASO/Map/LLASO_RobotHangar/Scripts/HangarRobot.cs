using System;
using System.Collections.Generic;
using LLASO.Robots;
using UnityEngine;

namespace LLASO.RobotHangar
{
    // One thing that can be built into a robot. The ten of them stand on the wall of modules.
    public class Module
    {
        public string key, name, brief, does;

        public static readonly Module[] All =
        {
            new Module { key = "battery", name = "Big battery", brief = "+50% battery", does = "Works half as long again on one charge" },
            new Module { key = "motor", name = "Strong motor", brief = "+20% speed", does = "Drives 20% faster" },
            new Module { key = "eye", name = "Wide eye", brief = "Wide view", does = "Sees more when you steer it" },
            new Module { key = "grip", name = "Better gripper", brief = "+25% work", does = "Handles its load 25% faster" },
            new Module { key = "armor", name = "Armor", brief = "Half the breakdowns", does = "Breaks down half as often" },
            new Module { key = "antenna", name = "Antenna", brief = "Seen through walls", does = "Shows you where it is, through walls" },
            new Module { key = "lamp", name = "Headlight", brief = "Headlight", does = "Lights up the way ahead" },
            new Module { key = "chip", name = "Repair chip", brief = "Quick repairs", does = "Is repaired twice as fast" },
            new Module { key = "thruster", name = "Booster", brief = "+15% speed", does = "Drives 15% faster" },
            new Module { key = "cooler", name = "Cooler", brief = "-25% power use", does = "Uses 25% less power" },
        };

        public static Module Of(string key) { return Array.Find(All, m => m.key == key); }
    }

    // A robot as the hangar knows it: how big it is, what is built into it, what it wears, and its battery.
    public class HangarRobot
    {
        public const int Most = 3;                      // modules in one robot

        class Body { public string name, control; public Vector3 min, max, hat, bow; public float hatSize, bowSize; public Color32 color; }

        // Metres, seen from the robot's own zero (+Z is its front). Measured on the team's models at their size in the scene.
        static readonly Body[] Bodies =
        {
            new Body { name = "Delta", control = "DeltaBotRemoteControl", min = new Vector3(-0.79f, 0f, -0.8f), max = new Vector3(0.79f, 0.58f, 0.83f),
                hat = new Vector3(0f, 0.58f, -0.45f), hatSize = 0.9f, bow = new Vector3(0f, 0.42f, 0.85f), bowSize = 1f, color = new Color32(10, 214, 0, 255) },
            new Body { name = "Charlie", control = "InspectorBotRemoteControl", min = new Vector3(-0.76f, -0.04f, -0.85f), max = new Vector3(0.76f, 1.87f, 1.48f),
                hat = new Vector3(0f, 1.77f, 1.13f), hatSize = 0.8f, bow = new Vector3(0f, 0.5f, 0.89f), bowSize = 1f, color = new Color32(190, 120, 255, 255) },
            new Body { name = "Echo", control = "EchoBotRemoteControl", min = new Vector3(-0.91f, 0f, -1.21f), max = new Vector3(0.91f, 1.06f, 1.28f),
                hat = new Vector3(0f, 1.06f, 0.9f), hatSize = 1.1f, bow = new Vector3(0f, 0.62f, 1.22f), bowSize = 1.2f, color = new Color32(43, 185, 222, 255) },
            new Body { name = "Hotel", control = "HotelBotRemoteControl", min = new Vector3(-0.73f, 0f, -0.91f), max = new Vector3(0.73f, 2.82f, 1.14f),
                hat = new Vector3(0f, 2.06f, -0.2f), hatSize = 1f, bow = new Vector3(0f, 1.2f, 0.9f), bowSize = 1.1f, color = new Color32(90, 150, 255, 255) },
            new Body { name = "Foxtrot", control = "FoxtrotBotRemoteControl", min = new Vector3(-1.22f, 0f, -2.16f), max = new Vector3(1.22f, 3.47f, 3.36f),
                hat = new Vector3(0.3f, 2.66f, 0.35f), hatSize = 1.3f, bow = new Vector3(0f, 2.3f, 0.9f), bowSize = 1.4f, color = new Color32(255, 190, 40, 255) },
        };

        public readonly string Name;
        public readonly Color32 Color;
        public readonly MonoBehaviour Control;
        public readonly RobotPaint Paint;
        public readonly List<string> Modules = new List<string>();
        public readonly float Tall;
        public string Purple = "", Hull = "";           // names of colors, "" is its own
        public HangarItem Hat, Bow;                     // the things from the wall that it wears
        public float CheckedUntil;                      // it was looked over, so it breaks down less often for a while

        readonly Body body;
        readonly Transform model;                       // Foxtrot's own zero is 3 m behind its model until its other scripts have moved it
        readonly object power;
        readonly System.Reflection.FieldInfo top;
        readonly float topSpeed;
        Camera eye;
        float usualView;
        Light lamp;

        HangarRobot(Body body, MonoBehaviour control)
        {
            this.body = body;
            Control = control;
            Name = body.name;
            Color = body.color;
            Tall = body.max.y;
            Paint = new RobotPaint(Name, control.transform);
            MeshRenderer r = Name == "Foxtrot" ? control.GetComponentInChildren<MeshRenderer>(true) : null;
            model = r != null ? r.transform : control.transform;
            top = control.GetType().GetField("maxSpeed");
            if (top != null && top.FieldType == typeof(float)) topSpeed = (float)top.GetValue(control);
            else top = null;
            power = RobotLink.Of(Name);
        }

        // The five that drive. One that isn't in the scene is left out.
        public static List<HangarRobot> FindAll()
        {
            var found = new List<HangarRobot>();
            MonoBehaviour[] all = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
            foreach (Body b in Bodies)
                foreach (MonoBehaviour m in all)
                    if (m is IComputerLinkRobot && m.GetType().Name == b.control) { found.Add(new HangarRobot(b, m)); break; }
            return found;
        }

        // ---------------------------------------------------------------- where it is

        public Vector3 Position { get { return new Vector3(model.position.x, Control.transform.position.y, model.position.z); } }
        public Quaternion Turn { get { return Quaternion.Euler(0f, Pose2.Of(Control.transform).turn, 0f); } }
        public Vector3 At(Vector3 seenFromIt) { return Position + Turn * seenFromIt; }
        public Vector3 Top { get { return At(new Vector3(0f, Tall, 0f)); } }
        public bool Steered { get { return ((IComputerLinkRobot)Control).IsControlled; } }
        public bool Broken { get { return RobotLink.BrokenRobot == Control.transform; } }

        public float Distance(Ray view, float reach)
        {
            Quaternion back = Quaternion.Inverse(Turn);
            float d;
            var box = new Bounds((body.min + body.max) * 0.5f, body.max - body.min);
            return box.IntersectRay(new Ray(back * (view.origin - Position), back * view.direction), out d) && d <= reach ? Mathf.Max(0f, d) : float.PositiveInfinity;
        }

        public bool Near(Vector3 place, float metres)
        {
            Vector3 d = Position - place;
            return d.x * d.x + d.z * d.z < metres * metres;
        }

        // ---------------------------------------------------------------- its battery

        public float Level { get { return RobotLink.Level(power); } }
        public bool Low { get { return RobotLink.Low(power); } }
        public bool Charging { get { return RobotLink.Charging(power); } }
        public bool Visiting { get { return RobotLink.Visiting(power); } }
        public bool AtVisit { get { return RobotLink.AtVisit(power); } }
        public void Refill() { RobotLink.Refill(power); }
        public bool Visit(Pose2 place, Func<bool> stay) { return RobotLink.Visit(power, place, stay); }
        public void EndVisit() { RobotLink.EndVisit(power); }

        // ---------------------------------------------------------------- what is built in

        public bool Has(string module) { return Modules.Contains(module); }

        // Call this after every change, and now and then: the check-up ends by itself.
        public void Tune()
        {
            float speed = 1f + (Has("motor") ? 0.2f : 0f) + (Has("thruster") ? 0.15f : 0f);
            RobotLink.Factor(power, "Speed", speed);
            RobotLink.Factor(power, "Work", Has("grip") ? 1.25f : 1f);
            RobotLink.Factor(power, "Size", Has("battery") ? 1.5f : 1f);
            RobotLink.Factor(power, "Drain", Has("cooler") ? 0.75f : 1f);
            RobotLink.Factor(power, "Sturdy", (Has("armor") ? 2f : 1f) * (Time.time < CheckedUntil ? 2f : 1f));
            RobotLink.Factor(power, "Mend", Has("chip") ? 2f : 1f);
            if (top != null) top.SetValue(Control, topSpeed * speed);
            if (eye == null)
            {
                eye = Control.GetComponentInChildren<Camera>(true);
                if (eye != null) usualView = eye.fieldOfView;
            }
            if (eye != null) eye.fieldOfView = usualView + (Has("eye") ? 20f : 0f);
        }

        // Hats, bow ties and the lamp aren't put into the robot itself. Its own scripts measure it, and would take them for a part of it.
        public void Follow(Transform home, Transform player)
        {
            bool hidden = Steered;                      // the player looks out of its eyes
            Wear(Hat, body.hat, body.hatSize, hidden);
            Wear(Bow, body.bow, body.bowSize, hidden);
            if (Has("lamp") && lamp == null)
            {
                lamp = new GameObject(Name + " Headlight").AddComponent<Light>();
                lamp.transform.SetParent(home, false);
                lamp.type = LightType.Spot;
                lamp.range = 11f;
                lamp.spotAngle = 75f;
                lamp.intensity = 6f;
                lamp.color = new Color(1f, 0.95f, 0.82f);
                lamp.shadows = LightShadows.None;
            }
            if (lamp == null) return;
            lamp.enabled = Has("lamp") && !Broken && Level > 0.01f;
            lamp.transform.SetPositionAndRotation(At(new Vector3(0f, Mathf.Clamp(Tall * 0.6f, 0.45f, 1.6f), body.max.z + 0.05f)), Turn * Quaternion.Euler(12f, 0f, 0f));
        }

        void Wear(HangarItem worn, Vector3 at, float size, bool hidden)
        {
            if (worn == null) return;
            worn.Shown.gameObject.SetActive(!hidden);
            worn.Shown.SetPositionAndRotation(At(at), Turn);
            worn.Shown.localScale = Vector3.one * size;
        }
    }
}
