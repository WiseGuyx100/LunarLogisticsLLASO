using System;
using System.Collections;
using System.Collections.Generic;
using LLASO.Carts;
using UnityEngine;

namespace LLASO.Robots
{
    // The battery of one robot. Every robot that drives has its own. It runs down while the robot works, slower while it waits. When it
    // is low, the robot finishes what it is doing, drives to its own charging station in the hangar, stands there for a second or
    // two, and goes back to work. It also charges when the player steers it onto its station.
    //
    // Other scripts can read everything here, and use:
    //   RobotPower.Of("Delta")                           the battery of that robot
    //   Speed, Work, Size, Drain, Sturdy, Mend           for upgrades. 1 is normal
    //   Refill()                                         full at once, a spare battery for example
    //   Visit(place, () => stay)                         come here after this job, and wait as long as "stay" says so
    [DefaultExecutionOrder(190)]            // before the robots
    public class RobotPower : MonoBehaviour
    {
        // ---- the numbers to play with ----
        const float WorkMinutes = 7f;                           // how long a full battery lasts while the robot works
        const float Waiting = 0.25f;                            // how fast it runs down while the robot only stands there
        const float ChargeSeconds = 1.6f;                       // from empty to full
        const float LowAt = 0.15f;                              // then it goes to charge
        const float Hurry = 1.3f;                               // it drives faster to its station
        const float OnStation = 0.7f;                           // metres from it

        static readonly List<RobotPower> all = new List<RobotPower>();
        public static List<RobotPower> All { get { all.RemoveAll(p => p == null); return all; } }
        public static RobotPower Of(string name) { return All.Find(p => p.Name == name); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void NewGame() { all.Clear(); }

        public string Name { get; private set; }
        public Transform Robot { get; private set; }
        public Pose2 Station { get; private set; }              // where it stands to charge
        public float Level { get; private set; }                // 0 is empty, 1 is full
        public bool Low { get { return Level <= lowAt; } }
        public bool Charging { get; private set; }
        public float ChargeProgress { get { return Charging ? Level : 0f; } }
        public bool Steered { get { return control.IsControlled; } }

        // For upgrades: driving, the pace with a load, the size of the battery, how fast it runs down, how rarely it breaks down, how quickly it is repaired.
        public float Speed = 1f, Work = 1f, Size = 1f, Drain = 1f, Sturdy = 1f, Mend = 1f;

        // Charlie has a bigger battery than the others, and goes to charge earlier, so there is always something to share.
        public float extra = 1f, lowAt = LowAt;
        public float Holds { get { return Mathf.Max(0.1f, Size * extra); } }        // 1 is a normal battery
        // How fast it works right now, because Charlie is close. Times the pace.
        public float Boost { get { return SupportRobot.Boost(Robot.position); } }
        public bool Busy { get { return !Charging && !Broken && !Steered && (moving > 0f || (works != null && works())); } }
        public bool Working { get { return Busy && works != null && works(); } }       // with a load, not only on its way
        public bool Driving { get { return moving > 0f; } }
        public bool Fetching { get; private set; }              // it is on its way to its station because it is low
        public void Give(float amount) { Level = Mathf.Clamp01(Level + amount); }
        // Charlie is on the way, so it can go on working. Call it again and again while that is true.
        public void HelpComes() { helpUntil = Time.time + 0.5f; }
        float helpUntil;

        IComputerLinkRobot control;
        Func<bool> works;                                       // it is busy, also when it doesn't move
        Vector3 was;
        float moving, notBefore;
        int noWay;

        // "robot" has the team's remote control. Its station is Spot_<name> in the hangar, or else the place where it stands now.
        public static RobotPower Add(MonoBehaviour robot, string name, GameObject on, Func<bool> works)
        {
            RobotPower p = on.AddComponent<RobotPower>();
            p.Name = name;
            p.Robot = robot.transform;
            p.control = (IComputerLinkRobot)robot;
            p.works = works;
            p.Level = 1f;
            p.was = robot.transform.position;
            p.Station = Pose2.Of(robot.transform);
            GameObject spot = GameObject.Find("Spot_" + name);
            if (spot != null && Pose2.Of(spot.transform).Distance(p.Station) > 1.2f) p.Station = Pose2.Of(spot.transform);
            All.RemoveAll(o => o.Name == name);
            all.Add(p);
            return p;
        }

        void OnDestroy() { all.Remove(this); }

        // The places in the hangar where a robot can go. The floor plans have to reach that far.
        public static void AddPlaces(ref Bounds around)
        {
            foreach (string name in new[] { "Spot_Delta", "Spot_Charlie", "Spot_Echo", "Spot_Hotel", "Spot_Foxtrot", "Point_Repair", "Point_Upgrade", "Point_Paint" })
            {
                GameObject g = GameObject.Find(name);
                if (g != null) around.Encapsulate(new Bounds(new Vector3(g.transform.position.x, around.center.y, g.transform.position.z), new Vector3(6f, 0f, 6f)));
            }
        }

        // How fast it goes now, times its usual speed.
        public float Pace(bool loaded) { return Mathf.Clamp(loaded ? Work : Speed, 0.5f, 1.8f); }

        // ---------------------------------------------------------------- the battery

        public bool Broken { get { Breakable b = Breakdowns.Broken; return b != null && b.robot == Robot; } }

        void Update()
        {
            if (Robot == null) return;
            float dt = Time.deltaTime;
            Vector3 at = Robot.position;
            if (dt > 0f) moving = (at - was).magnitude / dt > 0.1f ? 0.5f : moving - dt;
            was = at;
            if (Broken) { Charging = false; return; }
            if (Pose2.Of(Robot).Distance(Station) < OnStation)
            {
                Charging = Level < (Charging ? 1f : 0.98f);
                if (Charging) Level = Mathf.Min(1f, Level + dt / ChargeSeconds);
                return;
            }
            Charging = false;
            if (RobotDriver.Halted) return;
            float use = moving > 0f || (works != null && works()) ? 1f : Waiting;
            Level = Mathf.Max(0f, Level - dt * use * Mathf.Max(0f, Drain) / (WorkMinutes * 60f * Holds));
        }

        public void Refill() { Level = 1f; }
        public void RunDown() { Level = Mathf.Min(Level, 0.08f); }          // for the test menu

        // ---------------------------------------------------------------- a visit, to the turntable for example

        Pose2 visit;
        Func<bool> stay;

        public bool Visiting { get { return stay != null; } }
        public Pose2 Place { get { return visit; } }            // of the visit
        public bool AtVisit { get; private set; }

        public bool Visit(Pose2 place, Func<bool> stay)
        {
            if (Robot == null || stay == null || Broken || Steered || !Robot.gameObject.activeInHierarchy) return false;
            visit = place;
            this.stay = stay;
            AtVisit = false;
            return true;
        }

        public void EndVisit() { stay = null; AtVisit = false; }

        // ---------------------------------------------------------------- for the robots: the ways that are no work

        // Ask this between two jobs. If it is true: yield return Errand(...).
        public bool HasErrand { get { return Visiting || (Low && Time.time >= notBefore && Time.time >= helpUntil); } }

        public IEnumerator Errand(RobotDriver driver, float speed, Func<bool> off, Action<string> say)
        {
            yield return Go(driver, speed, off, say);
            Fetching = false;
            driver.stop = off;
        }

        IEnumerator Go(RobotDriver driver, float speed, Func<bool> off, Action<string> say)
        {
            driver.shape = driver.Alone;
            driver.speed = speed * Hurry;
            if (Visiting)
            {
                Func<bool> mine = stay;                         // another visit can come in between
                Pose2 place = visit;
                say("On my way");
                driver.stop = () => off() || stay != mine;
                yield return driver.GoTo(place);
                if (stay != mine || driver.Result == Trip.Stopped) yield break;
                if (driver.Result == Trip.NoWay)
                {
                    EndVisit();
                    say("I can't get there");
                    yield return Pause(2f, off);
                    yield break;
                }
                AtVisit = true;
                say("Here I am!");
                while (stay == mine && !off() && mine()) yield return null;
                AtVisit = false;
                if (stay == mine && !off()) EndVisit();
                yield break;
            }
            say("Going to charge");
            Fetching = true;
            driver.stop = () => off() || !Low;                  // somebody gave it a new battery
            yield return Park(driver);
            if (driver.Result == Trip.NoWay)                    // it works on with what is left
            {
                notBefore = Time.time + 20f;
                if (++noWay == 2 && CartStation.Instance != null) CartStation.Instance.Tell(Name + " can't get to its charging station.", 7f);
                yield break;
            }
            if (driver.Result != Trip.Arrived) yield break;
            noWay = 0;
            say("Charging");
            for (float t = 0f; t < ChargeSeconds * 2f && Level < 1f && !off(); t += Time.deltaTime) yield return null;
        }

        // To its station. When that is a narrow place: first to where it is free, and then straight back into it.
        public IEnumerator Park(RobotDriver driver)
        {
            yield return driver.GoTo(Station);
            if (driver.Result != Trip.NoWay) yield break;
            const float ahead = 1.2f;
            yield return driver.GoTo(Station.Moved(0f, ahead));
            if (driver.Result == Trip.Arrived) yield return driver.Straight(-ahead, 0.6f);
        }

        static IEnumerator Pause(float seconds, Func<bool> off) { for (float t = 0f; t < seconds && !off(); t += Time.deltaTime) yield return null; }

        // ---------------------------------------------------------------- while the player steers it

        static readonly Color Green = new Color32(10, 214, 0, 255), Red = new Color32(255, 92, 92, 255), Dark = new Color32(14, 12, 24, 220), Purple = new Color32(141, 58, 219, 255), Off = new Color32(70, 62, 96, 255);
        const int Blocks = 10;

        public static int BlocksOf(float level) { return level >= 1f ? Blocks : Mathf.Clamp(Mathf.CeilToInt(level * Blocks), 0, Blocks); }

        void OnGUI()
        {
            if (Robot == null || Event.current.type != EventType.Repaint || !Steered) return;
            float u = Screen.height / 1080f, w = 26f * u, gap = 5f * u, wide = Blocks * (w + gap) - gap, x = (Screen.width - wide) * 0.5f, y = Screen.height - 62f * u;
            Box(new Rect(x - 14f * u, y - 14f * u, wide + 28f * u, 54f * u), Purple);
            Box(new Rect(x - 10f * u, y - 10f * u, wide + 20f * u, 46f * u), Dark);
            int lit = BlocksOf(Level);
            for (int i = 0; i < Blocks; i++) Box(new Rect(x + i * (w + gap), y, w, 26f * u), i >= lit ? Off : Low ? Red : Green);
            string words = Charging ? "Charging" : Low ? "Battery low. Its charging station is in the hangar." : "";
            if (words != "") CartStation.Line(words, null, y - 70f * u, 26f * u, 50f * u);
        }

        static void Box(Rect r, Color c)
        {
            Color before = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = before;
        }
    }
}
