using System;
using System.Collections.Generic;
using LLASO.Robots;
using UnityEngine;

namespace LLASO.RobotHangar
{
    // A robot as the hangar knows it: how big it is, what its upgrades do, what it wears, and its battery.
    public class HangarRobot
    {
        class Body
        {
            public string name, control;
            public Vector3 min, max, hat, bow;          // where a hat stands and where the middle of a bow tie is
            public float hatSize, bowSize, tilt;        // tilt: degrees forward, on a sloping forehead
            public bool edge;                           // hat.z is where its brim ends: as far to the front as a flat top allows
            public Color32 color;
        }

        // Metres, seen from the robot's own zero (+Z is its front). Measured on the team's models at their size in the scene.
        static readonly Body[] Bodies =
        {
            new Body { name = "Delta", control = "DeltaBotRemoteControl", min = new Vector3(-0.79f, 0f, -0.8f), max = new Vector3(0.79f, 0.58f, 0.83f),
                hat = new Vector3(0f, 0.58f, 0.68f), edge = true, hatSize = 1.6f, bow = new Vector3(0f, 0.25f, 0.81f), bowSize = 1.15f, color = new Color32(10, 214, 0, 255) },
            new Body { name = "Charlie", control = "InspectorBotRemoteControl", min = new Vector3(-0.76f, -0.04f, -0.85f), max = new Vector3(0.76f, 1.87f, 1.48f),
                hat = new Vector3(0f, 1.765f, 1.15f), hatSize = 1.3f, bow = new Vector3(0f, 0.45f, 0.92f), bowSize = 1.2f, color = new Color32(190, 120, 255, 255) },
            new Body { name = "Echo", control = "EchoBotRemoteControl", min = new Vector3(-0.91f, 0f, -1.21f), max = new Vector3(0.91f, 1.06f, 1.28f),
                hat = new Vector3(0f, 1.06f, 1.08f), edge = true, hatSize = 2f, bow = new Vector3(0f, 0.52f, 1.23f), bowSize = 1.5f, color = new Color32(43, 185, 222, 255) },
            new Body { name = "Hotel", control = "HotelBotRemoteControl", min = new Vector3(-0.73f, 0f, -0.91f), max = new Vector3(0.73f, 2.82f, 1.14f),
                hat = new Vector3(0f, 1.5f, 0.45f), tilt = 17f, hatSize = 1.35f, bow = new Vector3(0f, 0.9f, 0.8f), bowSize = 1.4f, color = new Color32(90, 150, 255, 255) },
            new Body { name = "Foxtrot", control = "FoxtrotBotRemoteControl", min = new Vector3(-1.22f, 0f, -2.16f), max = new Vector3(1.22f, 3.47f, 3.36f),
                hat = new Vector3(0f, 2.66f, 0.84f), edge = true, hatSize = 1.7f, bow = new Vector3(0f, 1.73f, 0.86f), bowSize = 1.6f, color = new Color32(255, 190, 40, 255) },
        };

        public readonly string Name;
        public readonly Color32 Color;
        public readonly MonoBehaviour Control;
        public readonly RobotPaint Paint;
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
        float usualView, hatTop, lookAgain;
        Transform sign;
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

        // ---------------------------------------------------------------- what its upgrades do

        public bool Antenna { get; private set; }
        bool headlight;

        // Call this after every change, and now and then: the check-up ends by itself.
        public void Tune()
        {
            float speed = 1f, work = 1f, size = 1f, drain = 1f, sturdy = 1f, mend = 1f, view = 0f;
            Antenna = headlight = false;
            foreach (Upgrade u in ResearchTree.All)
            {
                if (u.robot != Name || !HangarStations.Researched(u.id)) continue;
                speed += u.speed;
                work += u.work;
                size += u.battery;
                drain *= 1f - u.lessPower;
                sturdy += u.sturdy;
                mend += u.repair;
                view += u.view;
                headlight |= u.lamp;
                Antenna |= u.antenna;
            }
            RobotLink.Factor(power, "Speed", speed);
            RobotLink.Factor(power, "Work", work);
            RobotLink.Factor(power, "Size", size);
            RobotLink.Factor(power, "Drain", drain);
            RobotLink.Factor(power, "Sturdy", sturdy * (Time.time < CheckedUntil ? 2f : 1f));
            RobotLink.Factor(power, "Mend", mend);
            if (top != null) top.SetValue(Control, topSpeed * speed);
            if (eye == null)
            {
                eye = Control.GetComponentInChildren<Camera>(true);
                if (eye != null) usualView = eye.fieldOfView;
            }
            if (eye != null) eye.fieldOfView = usualView + view;
        }

        // Hats, bow ties and the lamp aren't put into the robot itself. Its own scripts measure it, and would take them for a part of it.
        public void Follow(Transform home)
        {
            bool hidden = Steered;                      // the player looks out of its eyes
            if (Hat != null)
            {
                Bounds b = Hat.Shown.GetComponent<MeshFilter>().sharedMesh.bounds;
                Vector3 at = body.hat;
                if (body.edge) at.z -= b.max.z * body.hatSize;
                Wear(Hat, at, body.tilt, body.hatSize, hidden);
                hatTop = body.hat.y + b.max.y * body.hatSize;
                if (!hidden) LiftSign();
            }
            Wear(Bow, body.bow, 0f, body.bowSize, hidden);
            if (headlight && lamp == null)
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
            lamp.enabled = headlight && !Broken && Level > 0.01f;
            lamp.transform.SetPositionAndRotation(At(new Vector3(0f, Mathf.Clamp(Tall * 0.6f, 0.45f, 1.6f), body.max.z + 0.05f)), Turn * Quaternion.Euler(12f, 0f, 0f));
        }

        // How high it is with everything on.
        public float Height { get { return Hat != null ? Mathf.Max(Tall, hatTop) : Tall; } }

        // The sign with its name floats above the robot. A tall hat would hide the words. The robot's scripts put it back in every frame.
        void LiftSign()
        {
            if (sign == null)
            {
                if (Time.time < lookAgain) return;
                lookAgain = Time.time + 1f;
                GameObject g = GameObject.Find(Name + "'s Sign");
                if (g == null) return;
                sign = g.transform;
            }
            float low = Control.transform.position.y + hatTop + 0.42f;
            if (sign.position.y < low) sign.position = new Vector3(sign.position.x, low, sign.position.z);
        }

        void Wear(HangarItem worn, Vector3 at, float tilt, float size, bool hidden)
        {
            if (worn == null) return;
            worn.Shown.gameObject.SetActive(!hidden);
            worn.Shown.SetPositionAndRotation(At(at), Turn * Quaternion.Euler(tilt, 0f, 0f));
            worn.Shown.localScale = Vector3.one * size;
        }
    }
}
