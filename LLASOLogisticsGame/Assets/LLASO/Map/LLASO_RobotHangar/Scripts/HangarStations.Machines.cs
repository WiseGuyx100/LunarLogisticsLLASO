using System;
using System.Collections.Generic;
using LLASO.PlayMode;
using LLASO.Robots;
using UnityEngine;

namespace LLASO.RobotHangar
{
    // The three places where something is done to a robot: the turntable, the paint booth and the repair dock.
    public partial class HangarStations
    {
        const float ChargeTime = 60f;                       // seconds until an empty spare battery is full again
        const float Patience = 240f;                        // a robot that hasn't come by then doesn't come any more
        const float CheckLasts = 900f;
        const float PipeTop = -0.12f, PipeLong = 3.53f, ArmTips = 5.29f;        // of the ring on the ceiling
        const float RopeTop = 5.36f, RopeLong = 0.24f, HookLow = 4.80f, ReelLow = 4.98f;     // of the repair dock

        enum Where { Turntable, Booth, Dock }

        class Job
        {
            public Where where;
            public HangarRobot robot;
            public string doing;                            // on the screens, such as PAINT
            public float seconds, clock, waited, askAgain;
            public bool here, half;
            public Quaternion turn;
            public Action change, done;                     // halfway, and at the end
            public string glow = "glow_cyan";
        }

        class Machine { public string name; public Transform point; public Job job; }

        readonly Machine[] machines = { new Machine { name = "turntable" }, new Machine { name = "paint booth" }, new Machine { name = "repair dock" } };

        Transform pole, ring, bridge, rope, hook, podHologram, miniature, console, desk, booth;
        readonly List<Transform> tools = new List<Transform>(), fans = new List<Transform>();
        readonly List<GameObject> beams = new List<GameObject>();
        HangarRobot shownInPod;
        float lowered, ringTurn, dockWork, fanSpeed, podScale;
        float hangarFloor;

        void Machines()
        {
            hangarFloor = hangar.position.y;
            machines[(int)Where.Turntable].point = Place("RobotSpots/Point_Upgrade");
            machines[(int)Where.Booth].point = Place("RobotSpots/Point_Paint");
            machines[(int)Where.Dock].point = Place("RobotSpots/Point_Repair");
            Dictionary<string, Transform> made = Open("Upgrades/UpgradeRing", "UpgradeRing", null, Thing.Spare, null);
            made.TryGetValue("pole", out pole);
            made.TryGetValue("ring", out ring);
            made = Open("RepairDock/RepairDock", "RepairDock", null, Thing.Spare, null);
            made.TryGetValue("bridge", out bridge);
            made.TryGetValue("rope", out rope);
            made.TryGetValue("hook", out hook);
            foreach (var p in made) if (p.Key.StartsWith("tool_")) tools.Add(p.Value);
            foreach (var p in Open("PaintAndDressUp/PaintBooth", "PaintBooth", null, Thing.Spare, null)) if (p.Key.StartsWith("fan_")) fans.Add(p.Value);
            console = Place("Upgrades/UpgradeConsole");
            booth = Place("PaintAndDressUp/PaintBooth");
            desk = Place("ControlDesk/FleetDesk");
            podHologram = Place("Upgrades/Hologram");
            Glow(Place("Upgrades/UpgradeTurntable"), () => machines[0].job != null && machines[0].job.here);
            Glow(Place("RepairDock/RepairDock"), () => dockWork > 0.05f);
            foreach (HangarRobot r in Robots)
            {
                HangarRobot one = r;
                Glow(Place("ChargingBays/Charger_" + r.Name), () => one.Charging);
            }
        }

        // ---------------------------------------------------------------- at the desks

        void AtMachine(Ray view, float reach)
        {
            if (Looks(console, view, reach, 0.6f, 1.35f))
            {
                if (Carried != null && Carried.Kind == Thing.Module) { string key = Carried.Key; Say("Build the " + Carried.Name + " into a robot", () => PickRobot(key)); }
                else if (Carried == null) Say("Use the upgrade console", OpenUpgrades);
            }
            else if (Looks(desk, view, reach, 2.4f, 1.5f)) { if (Carried == null) Say("Use the control desk", OpenDesk); }
            else if (Looks(booth, view, reach, 3.1f, 3.9f))
            {
                if (Carried != null && (Carried.Kind == Thing.Paint || Carried.Kind == Thing.Panel)) { HangarItem i = Carried; Say(i.Kind == Thing.Paint ? "Paint a robot " + i.Key : "Give a robot " + i.Key + " panels", () => PickRobot(i)); }
                else if (Carried == null) Say("Use the paint booth", OpenBooth);
            }
        }

        static bool Looks(Transform place, Ray view, float reach, float half, float tall)
        {
            if (place == null) return false;
            Quaternion back = Quaternion.Inverse(place.rotation);
            float d;
            return new Bounds(new Vector3(0f, tall * 0.5f, 0f), new Vector3(half * 2f, tall, 0.9f)).IntersectRay(new Ray(back * (view.origin - place.position), back * view.direction), out d) && d <= reach;
        }

        int Points { get { return 2 + best / 10; } }
        int Free { get { int used = 0; foreach (HangarRobot r in Robots) used += r.Modules.Count; foreach (Machine m in machines) if (m.job != null && m.job.doing == "UPGRADE" && !m.job.half) used++; return Points - used; } }

        string PointWords()
        {
            int more = 10 - best % 10;
            return "Modules left to build in: " + Mathf.Max(0, Free) + ". One more after " + more + (more == 1 ? " more loaded item." : " more loaded items.") + " Click a module to take it out.";
        }

        void OpenUpgrades()
        {
            OpenPanel("UPGRADES", PointWords, () =>
            {
                var rows = new List<HangarPanel.Row>();
                foreach (HangarRobot r in Robots)
                {
                    HangarRobot one = r;
                    HangarPanel.Row row = RowOf(r, () => one.Modules.Count == 0 ? State(one) + ". Nothing built in yet. Take a module from the wall." : string.Join(", ", one.Modules.ConvertAll(m => Module.Of(m).brief)));
                    foreach (string m in r.Modules)
                    {
                        string key = m;
                        row.Add(Module.Of(m).name, LLASO.Sorting.Look.Purple, () => { one.Modules.Remove(key); one.Tune(); shown(); });
                    }
                    rows.Add(row);
                }
                return rows;
            });
        }

        void PickRobot(string module)
        {
            Module m = Module.Of(module);
            OpenPanel(m.name.ToUpperInvariant(), () => m.does + ".", () => Rows(r => CantBuild(r, module), "Build in", r => SendForModule(r, module)));
        }

        void PickRobot(HangarItem color)
        {
            OpenPanel(color.Name.ToUpperInvariant(), () => "Which robot gets it?", () => Rows(r => JobOf(r) != null || r.Broken ? Busy(r) : null, "Paint it", r => SendForPaint(r, color)));
        }

        // One button for every robot that can get it, and the reason for the others.
        List<HangarPanel.Row> Rows(Func<HangarRobot, string> cant, string button, Action<HangarRobot> send)
        {
            var rows = new List<HangarPanel.Row>();
            foreach (HangarRobot r in Robots)
            {
                HangarRobot one = r;
                HangarPanel.Row row = RowOf(r, () => cant(one) ?? State(one));
                if (cant(r) == null) row.Add(button, LLASO.Sorting.Look.Purple, () => { ClosePanel(); send(one); });
                rows.Add(row);
            }
            return rows;
        }

        void OpenBooth()
        {
            OpenPanel("PAINT BOOTH", () => "Take a can of paint or a body panel to give a robot a new color.", () =>
            {
                var rows = new List<HangarPanel.Row>();
                foreach (HangarRobot r in Robots)
                {
                    HangarRobot one = r;
                    HangarPanel.Row row = RowOf(r, () => one.Purple == "" && one.Hull == "" ? "Its own colors" : (one.Purple != "" ? "Paint: " + one.Purple + ". " : "") + (one.Hull != "" ? "Panels: " + one.Hull + "." : ""));
                    if ((r.Purple != "" || r.Hull != "") && JobOf(r) == null && !r.Broken) row.Add("Own colors", LLASO.Sorting.Look.Purple, () => { ClosePanel(); SendForPaint(one, "", ""); });
                    rows.Add(row);
                }
                return rows;
            });
        }

        void OpenDesk()
        {
            OpenPanel("CONTROL DESK", () => RobotLink.Batteries ? "A robot that was checked breaks down half as often for 15 minutes." : "Steer a robot with the arrow keys or WASD.", () =>
            {
                var rows = new List<HangarPanel.Row>();
                foreach (HangarRobot r in Robots)
                {
                    HangarRobot one = r;
                    HangarPanel.Row row = RowOf(r, () => "Battery " + Percent(one.Level) + ". " + State(one) + (Time.time < one.CheckedUntil ? ". Checked." : "."));
                    if (!r.Broken && JobOf(r) == null)
                    {
                        if (RobotLink.Batteries) row.Add("Charge", LLASO.Sorting.Look.Blue, () => { SendToCharge(one); shown(); }).Add("Check it", LLASO.Sorting.Look.Blue, () => { SendForCheck(one); shown(); });
                        row.Add("Steer", LLASO.Sorting.Look.Purple, () => { ClosePanel(); steer = one; });
                    }
                    rows.Add(row);
                }
                return rows;
            });
        }

        HangarRobot steer;                                  // as soon as the keys are back

        public string State(HangarRobot r)
        {
            Job j = JobOf(r);
            if (r.Broken) return AtDock(r) ? "Being repaired" : "Broken";
            if (r.Steered) return "You steer it";
            if (j != null) return (j.here ? "At the " : "On its way to the ") + machines[(int)j.where].name;
            if (r.Charging) return "Charging";
            return r.Low ? "Battery low" : "Ready";
        }

        // ---------------------------------------------------------------- sending robots

        Job JobOf(HangarRobot r)
        {
            foreach (Machine m in machines) if (m.job != null && m.job.robot == r) return m.job;
            return null;
        }

        string Busy(HangarRobot r) { return r.Broken ? r.Name + " is broken. It has to be repaired first." : r.Name + " is busy at the " + machines[(int)JobOf(r).where].name + "."; }

        // Foxtrot is too long for the turntable and the booth. It gets everything at the repair dock.
        static Where PlaceFor(HangarRobot r, Where usual) { return r.Name == "Foxtrot" ? Where.Dock : usual; }

        bool DockTaken { get { return RobotLink.BrokenRobot != null; } }

        string CantBuild(HangarRobot r, string module)
        {
            if (r.Has(module)) return r.Name + " has that already.";
            if (r.Broken || JobOf(r) != null) return Busy(r);
            if (r.Modules.Count >= HangarRobot.Most) return r.Name + " is full. Take a module out at the console.";
            return Free <= 0 ? "No modules left. Load more items into the container first." : null;
        }

        void SendForModule(HangarRobot r, string module)
        {
            Module m = Module.Of(module);
            if (!Send(r, PlaceFor(r, Where.Turntable), "UPGRADE", 5f, "glow_cyan", () => { r.Modules.Add(module); r.Tune(); }, () => Tell(r.Name + ": " + m.does.Substring(0, 1).ToLowerInvariant() + m.does.Substring(1) + " now.", 5f))) return;
            if (Carried != null && Carried.Kind == Thing.Module) PutBack();
        }

        void SendForPaint(HangarRobot r, HangarItem i) { SendForPaint(r, i.Kind == Thing.Paint ? i.Key : r.Purple, i.Kind == Thing.Panel ? i.Key : r.Hull); }

        void SendForPaint(HangarRobot r, string purple, string hull)
        {
            string color = purple != r.Purple && purple != "" ? purple : hull != r.Hull && hull != "" ? hull : "purple";
            if (!Send(r, PlaceFor(r, Where.Booth), "PAINT", 6f, color, () =>
            {
                r.Purple = purple;
                r.Hull = hull;
                StartCoroutine(r.Paint.Apply(ColorOf(purple), ColorOf(hull)));
            }, () => Tell(r.Name + " looks brand new.", 4f))) return;
            if (Carried != null && (Carried.Kind == Thing.Paint || Carried.Kind == Thing.Panel)) PutBack();
        }

        void SendForCheck(HangarRobot r)
        {
            Send(r, Where.Dock, "CHECK", 5f, "glow_amber", () => { r.CheckedUntil = Time.time + CheckLasts; r.Refill(); r.Tune(); }, () => Tell(r.Name + " is checked and full of power.", 4f));
        }

        void SendToCharge(HangarRobot r)
        {
            Transform spot = hangar.Find("RobotSpots/Spot_" + r.Name);
            float until = Time.time + Patience;
            if (spot == null || !r.Visit(Pose2.Of(spot), () => r.Level < 0.99f && Time.time < until)) Tell(r.Name + " can't come now.", 4f);
        }

        bool Send(HangarRobot r, Where where, string doing, float seconds, string glow, Action change, Action done)
        {
            Machine m = machines[(int)where];
            if (m.point == null) return false;
            if (m.job != null || (where == Where.Dock && DockTaken))
            {
                Tell("The " + m.name + " is in use. Wait a moment.", 4f);
                return false;
            }
            m.job = new Job { where = where, robot = r, doing = doing, seconds = seconds, glow = glow, change = change, done = done };
            Call(m);
            Tell(r.Near(m.point.position, 0.7f) ? r.Name + " is at the " + m.name + "." : r.Visiting ? r.Name + " comes to the " + m.name + " as soon as it can." : "Steer " + r.Name + " to the " + m.name + ".", 5f);
            return true;
        }

        void Call(Machine m)
        {
            Job j = m.job;
            j.askAgain = Time.time + 4f;
            if (!j.robot.Visiting && !j.robot.Steered) j.robot.Visit(Pose2.Of(m.point), () => m.job == j);
        }

        // ---------------------------------------------------------------- the work itself

        void WorkJobs(float dt)
        {
            if (steer != null && !PanelOpen && closedFrame < 0)
            {
                HangarRobot r = steer;
                steer = null;
                ((IComputerLinkRobot)r.Control).TakeControl();
            }
            foreach (Machine m in machines)
            {
                Job j = m.job;
                if (j == null) continue;
                HangarRobot r = j.robot;
                bool stands = r.Visiting ? r.AtVisit : r.Near(m.point.position, j.here ? 1.4f : 0.7f);
                if (r.Broken || (j.where == Where.Dock && DockTaken) || (j.here && !stands)) { Stop(m, r.Broken ? r.Name + " broke down." : r.Name + " left the " + m.name + "."); continue; }
                if (!j.here)
                {
                    j.waited += dt;
                    if (j.waited > Patience) { Stop(m, r.Name + " couldn't come to the " + m.name + "."); continue; }
                    if (!stands) { if (Time.time > j.askAgain) Call(m); continue; }
                    j.here = true;
                    j.turn = r.Control.transform.rotation;
                }
                j.clock += dt;
                if (j.where == Where.Turntable && !r.Steered) r.Control.transform.rotation = j.clock >= j.seconds ? j.turn : Quaternion.Euler(0f, Mathf.SmoothStep(0f, 360f, j.clock / j.seconds), 0f) * j.turn;
                if (!j.half && j.clock >= j.seconds * 0.5f)
                {
                    j.half = true;
                    j.change();
                }
                if (j.clock < j.seconds || (j.doing == "PAINT" && r.Paint.Busy)) continue;
                m.job = null;                               // "stay" is false from now on, and the robot goes back to work
                Sparkle(r.Top, "glow_green");
                j.done();
                Leave(j.robot);
            }
        }

        // Out of the way for the next one: to its own bay first, and from there to its work.
        void Leave(HangarRobot r)
        {
            Transform spot = hangar.Find("RobotSpots/Spot_" + r.Name);
            if (spot != null && !r.Steered && !r.Broken) r.Visit(Pose2.Of(spot), () => false);
        }

        void Stop(Machine m, string why)
        {
            Job j = m.job;
            m.job = null;
            if (j.here && j.where == Where.Turntable && !j.robot.Steered && !j.robot.Broken) j.robot.Control.transform.rotation = j.turn;
            j.robot.EndVisit();
            if (why != null) Tell(why, 4f);
        }

        void StopJobs() { foreach (Machine m in machines) if (m.job != null) Stop(m, null); }

        // ---------------------------------------------------------------- repairs

        bool AtDock(HangarRobot r) { return r.Broken && machines[(int)Where.Dock].point != null && r.Near(machines[(int)Where.Dock].point.position, 0.6f); }

        static string Needs(HangarRobot r) { return r.Name == "Delta" ? "spare wheel" : r.Name == "Hotel" ? "roll of cable" : "toolbox"; }

        void Repair(HangarRobot r)
        {
            if (RobotLink.RepairProgress <= 0f) { Tell("One moment, " + r.Name + " isn't in place yet.", 4f); return; }    // still on the forks
            RobotLink.FinishRepair();
            PutBack();
            Sparkle(r.Top, "glow_amber");
            Tell(r.Name + " is repaired. Thanks to you.", 4f);
        }

        // With the toolbox, wherever the robot stands. At the dock its battery is filled too.
        void CheckHere(HangarRobot r)
        {
            r.CheckedUntil = Time.time + CheckLasts;
            r.Tune();
            Sparkle(r.Top, "glow_amber");
            Tell(r.Name + " is checked. It breaks down half as often for " + Mathf.RoundToInt(CheckLasts / 60f) + " minutes.", 4f);
        }

        // ---------------------------------------------------------------- everything that moves

        void MoveMachines()
        {
            if (!InHangar(60f)) return;
            float dt = Time.deltaTime, now = Time.time;
            Job turn = machines[0].job, paint = machines[1].job, dock = machines[2].job;

            float low = 0f;
            if (turn != null && turn.here) low = Mathf.Max(0f, hangarHeight - ArmTips - (turn.robot.Tall + (turn.robot.Hat != null ? 0.5f : 0.2f)));
            lowered = Mathf.MoveTowards(lowered, turn != null && turn.clock > turn.seconds - 1.2f ? 0f : low, dt * 2.6f);
            bool works = low > 0f && lowered > low - 0.05f;
            if (ring != null && pole != null)
            {
                ringTurn += dt * (works ? 160f : 0f);
                float s = (PipeLong + lowered) / PipeLong;
                pole.localScale = new Vector3(1f, s, 1f);
                pole.localPosition = new Vector3(0f, PipeTop - PipeTop * s, 0f);
                ring.localPosition = new Vector3(0f, -lowered, 0f);
                ring.localRotation = Quaternion.Euler(0f, ringTurn, 0f);
            }
            Beams(works ? turn : null);
            if (works && Every(0.12f)) Sparkle(turn.robot.At(new Vector3(0f, turn.robot.Tall, 0f)), turn.glow, 2);

            fanSpeed = Mathf.MoveTowards(fanSpeed, paint != null && paint.here ? 720f : 40f, dt * 500f);
            foreach (Transform f in fans) f.localRotation = f.localRotation * Quaternion.Euler(0f, 0f, fanSpeed * dt);
            foreach (Job j in new[] { paint, dock })
                if (j != null && j.here && j.doing == "PAINT" && Every(0.03f)) Mist(j);

            HangarRobot fixedNow = null;
            foreach (HangarRobot r in Robots) if (AtDock(r)) fixedNow = r;
            if (dock != null && dock.here) fixedNow = dock.robot;
            dockWork = Mathf.MoveTowards(dockWork, fixedNow != null ? 1f : 0f, dt * 1.2f);
            float z = Mathf.Sin(now * 0.7f) * 1.6f * dockWork, down = fixedNow != null || hookDown > 0f ? hookDown : 0f;
            if (fixedNow != null) hookGoal = Mathf.Max(0f, HookLow - fixedNow.Tall - 0.35f);
            hookDown = down = Mathf.MoveTowards(hookDown, fixedNow != null ? hookGoal * (0.75f + 0.25f * Mathf.Sin(now * 1.3f)) : 0f, dt * 1.2f);
            if (bridge != null) bridge.localPosition = new Vector3(0f, 0f, z);
            if (rope != null)
            {
                float s = (RopeLong + down) / RopeLong;
                rope.localScale = new Vector3(1f, s, 1f);
                rope.localPosition = new Vector3(0f, RopeTop - RopeTop * s, z);
            }
            if (hook != null) hook.localPosition = new Vector3(0f, -down, z);
            for (int i = 0; i < tools.Count; i++)
            {
                float s = 1f + dockWork * (0.13f + 0.1f * Mathf.Sin(now * 2f + i * 1.7f));
                tools[i].localScale = new Vector3(1f, s, 1f);
                tools[i].localPosition = new Vector3(0f, ReelLow - ReelLow * s, 0f);
            }
            if (fixedNow != null && (dock == null || dock.doing != "PAINT") && Every(0.1f))
                Sparkle(fixedNow.At(new Vector3(UnityEngine.Random.Range(-0.5f, 0.5f), fixedNow.Tall * UnityEngine.Random.Range(0.3f, 1f), UnityEngine.Random.Range(-0.5f, 0.6f))), "glow_amber", 2);

            Pod(turn != null ? turn.robot : dock != null && dock.doing == "UPGRADE" ? dock.robot : null);
            Pulse(now);
            Fly(dt);
        }

        float hookDown, hookGoal;
        const float hangarHeight = 8.998f;                  // where the ring hangs

        bool InHangar(float metres)
        {
            Camera eyes = View();
            return eyes == null || (eyes.transform.position - hangar.TransformPoint(new Vector3(-30f, 1.5f, 27f))).sqrMagnitude < metres * metres;
        }

        static bool Every(float seconds) { return Mathf.FloorToInt(Time.time / seconds) != Mathf.FloorToInt((Time.time - Time.deltaTime) / seconds); }

        // Three beams from the arms to the robot.
        void Beams(Job j)
        {
            while (beams.Count < 3)
            {
                GameObject b = Cube("Beam", "glow_cyan");
                b.SetActive(false);
                beams.Add(b);
            }
            for (int i = 0; i < 3; i++)
            {
                beams[i].SetActive(j != null && ring != null);
                if (j == null || ring == null) continue;
                float a = 2f * Mathf.PI * i / 3f + 0.5f;
                Vector3 from = ring.TransformPoint(new Vector3(Mathf.Cos(a) * 1.235f, -ArmTips, Mathf.Sin(a) * 1.235f)), to = j.robot.At(new Vector3(0f, j.robot.Tall * 0.75f, 0f));
                beams[i].transform.SetPositionAndRotation((from + to) * 0.5f, Quaternion.LookRotation(to - from));
                beams[i].transform.localScale = new Vector3(0.02f, 0.02f, (to - from).magnitude);
            }
        }

        GameObject Cube(string name, string material)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            g.GetComponent<Collider>().enabled = false;
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(home, false);
            MeshRenderer r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = parts.Named(material);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        // ---------------------------------------------------------------- little cubes: sparks, and paint in the air

        class Bit { public Transform cube; public MeshRenderer look; public Vector3 way; public float left, life, size, fall; }
        readonly List<Bit> bits = new List<Bit>();

        void Throw(Vector3 from, Vector3 way, float life, float size, float fall, string material)
        {
            Bit b = bits.Find(x => x.left <= 0f);
            if (b == null)
            {
                if (bits.Count >= 70) return;
                GameObject g = Cube("Spark", material);
                b = new Bit { cube = g.transform, look = g.GetComponent<MeshRenderer>() };
                bits.Add(b);
            }
            b.look.sharedMaterial = parts.Named(material);
            b.cube.gameObject.SetActive(true);
            b.cube.position = from;
            b.way = way;
            b.left = b.life = life;
            b.size = size;
            b.fall = fall;
        }

        void Sparkle(Vector3 at, string material, int many = 14)
        {
            for (int i = 0; i < many; i++)
                Throw(at, new Vector3(UnityEngine.Random.Range(-1.4f, 1.4f), UnityEngine.Random.Range(0.8f, 2.6f), UnityEngine.Random.Range(-1.4f, 1.4f)), UnityEngine.Random.Range(0.35f, 0.8f), 0.035f, 7f, material);
        }

        void Mist(Job j)
        {
            float side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            Vector3 from = j.robot.At(new Vector3(side * 1.9f, UnityEngine.Random.Range(0.4f, 2.2f), UnityEngine.Random.Range(-1f, 1f)));
            Vector3 to = j.robot.At(new Vector3(side * 0.6f, UnityEngine.Random.Range(0.1f, j.robot.Tall), UnityEngine.Random.Range(-0.8f, 0.8f)));
            Throw(from, (to - from) / 0.7f, 0.7f, UnityEngine.Random.Range(0.05f, 0.13f), 0.4f, j.glow);
        }

        void Fly(float dt)
        {
            foreach (Bit b in bits)
            {
                if (b.left <= 0f) continue;
                b.left -= dt;
                if (b.left <= 0f) { b.cube.gameObject.SetActive(false); continue; }
                b.way += Vector3.down * (b.fall * dt);
                Vector3 at = b.cube.position + b.way * dt;
                if (at.y < hangarFloor + 0.02f) { at.y = hangarFloor + 0.02f; b.way = new Vector3(b.way.x * 0.6f, Mathf.Abs(b.way.y) * 0.4f, b.way.z * 0.6f); }
                b.cube.position = at;
                b.cube.localScale = Vector3.one * (b.size * Mathf.Min(1f, 2f * b.left / b.life));
            }
        }

        // ---------------------------------------------------------------- the hologram next to the turntable

        // A small copy of the robot that is being worked on, in the hologram's own light blue.
        void Pod(HangarRobot r)
        {
            if (podHologram == null) return;
            if (r != shownInPod)
            {
                shownInPod = r;
                podScale = 0f;
                if (miniature != null) Destroy(miniature.gameObject);
                miniature = null;
                foreach (MeshRenderer own in podHologram.GetComponentsInChildren<MeshRenderer>(true)) own.enabled = r == null;
                if (r != null) miniature = Miniature(r);
            }
            if (miniature == null) return;
            podScale = Mathf.MoveTowards(podScale, 1f, Time.deltaTime * 2f);
            miniature.localScale = Vector3.one * Mathf.Max(0.001f, podScale * 0.62f / Mathf.Max(r.Tall, 1.9f));
        }

        Transform Miniature(HangarRobot r)
        {
            Transform t = new GameObject(r.Name + " Hologram").transform;
            t.SetParent(podHologram, false);
            Quaternion back = Quaternion.Inverse(r.Turn);
            Material light = parts.Named("glow_holo");
            foreach (MeshRenderer one in r.Control.GetComponentsInChildren<MeshRenderer>(false))
            {
                MeshFilter shape = one.GetComponent<MeshFilter>();
                if (!one.enabled || shape == null || shape.sharedMesh == null || one.GetComponent<TMPro.TMP_Text>() != null) continue;
                GameObject g = new GameObject(one.name);
                g.transform.SetParent(t, false);
                g.transform.localPosition = back * (one.transform.position - r.Position);
                g.transform.localRotation = back * one.transform.rotation;
                g.transform.localScale = one.transform.lossyScale;
                g.AddComponent<MeshFilter>().sharedMesh = shape.sharedMesh;
                MeshRenderer m = g.AddComponent<MeshRenderer>();
                m.sharedMaterials = Array.ConvertAll(one.sharedMaterials, x => light);
                m.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return t;
        }

        // ---------------------------------------------------------------- lamps that pulse while a machine works

        class Lamp { public Renderer on; public int surface; public Color color, glow; public Func<bool> works; public bool lit; }
        readonly List<Lamp> lamps = new List<Lamp>();

        void Glow(Transform place, Func<bool> works)
        {
            if (place == null) return;
            foreach (MeshRenderer r in place.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.enabled) continue;
                Material[] all = r.sharedMaterials;
                for (int i = 0; i < all.Length; i++)
                    if (all[i] != null && HangarParts.Plain(all[i].name).StartsWith("glow"))
                        lamps.Add(new Lamp { on = r, surface = i, works = works, color = all[i].HasProperty("_BaseColor") ? all[i].GetColor("_BaseColor") : UnityEngine.Color.white,
                            glow = all[i].HasProperty("_EmissionColor") ? all[i].GetColor("_EmissionColor") : UnityEngine.Color.black });
            }
        }

        void Pulse(float now)
        {
            float k = 0.5f + 0.5f * Mathf.Sin(now * 9f);
            foreach (Lamp l in lamps)
            {
                bool on = l.works();
                if (!on && !l.lit) continue;
                l.lit = on;
                if (!on) { l.on.SetPropertyBlock(null, l.surface); continue; }
                float a = 0.45f + 0.55f * k, b = 0.4f + 2.2f * k;
                var block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor", new Color(l.color.r * a, l.color.g * a, l.color.b * a, l.color.a));
                block.SetColor("_EmissionColor", new Color(l.glow.r * b, l.glow.g * b, l.glow.b * b, l.glow.a));
                l.on.SetPropertyBlock(block, l.surface);
            }
        }

        // ---------------------------------------------------------------- the colors on the shelf

        static Color? ColorOf(string name)
        {
            switch (name)
            {
                case "purple": return new Color32(141, 58, 219, 255);
                case "blue": return new Color32(27, 81, 223, 255);
                case "green": return new Color32(10, 214, 0, 255);
                case "cyan": return new Color32(43, 185, 222, 255);
                case "orange": return new Color32(255, 130, 30, 255);
                case "yellow": return new Color32(250, 205, 30, 255);
                case "pink": return new Color32(255, 130, 180, 255);
                case "white": return new Color32(240, 243, 255, 255);
            }
            return null;
        }
    }
}
