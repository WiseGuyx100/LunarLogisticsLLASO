using System.Collections;
using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Orders;
using TMPro;
using UnityEngine;

namespace LLASO.Robots
{
    // Echo has no job in a scene without rolling racks (else RackRobot). Then it has a battery, drives to its charging station when it is low (somebody
    // steered it around), and comes when it is called to a station in the hangar. Otherwise it stays where the player left it.
    [DefaultExecutionOrder(216)]
    public class ParkedRobot : MonoBehaviour
    {
        const float Speed = 2.2f, Margin = 0.05f;

        CartStation station;
        Transform warehouse, robot;
        CharacterController body;
        RobotDriver driver;
        RobotPower power;
        RobotSign sign;
        Bounds size;                                            // in metres, seen from the robot
        string doing = "";

        public string Doing { get { return doing; } }
        public RobotDriver Driver { get { return driver; } }

        public static void StartUp(CartStation station, TMP_FontAsset font)
        {
            if (!RackRobot.StartUp(station, font)) Add(station, FindFirstObjectByType<EchoBotRemoteControl>(), RackRobot.Name, font);
            SupportRobot.StartUp(station, font);                // Charlie
        }

        static void Add(CartStation station, MonoBehaviour control, string name, TMP_FontAsset font)
        {
            GameObject w = DeliveryManager.Instance != null ? GameObject.Find(DeliveryManager.Instance.warehouseName) : null;
            CharacterController body = control != null ? control.GetComponent<CharacterController>() : null;
            if (body == null || w == null) return;
            GameObject g = new GameObject(name + "'s Battery");
            g.transform.SetParent(station.transform, false);
            ParkedRobot r = g.AddComponent<ParkedRobot>();
            r.station = station;
            r.warehouse = w.transform;
            r.robot = control.transform;
            r.body = body;
            r.size = Measure(r.robot);
            r.power = RobotPower.Add(control, name, g, null);
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            r.sign = new RobotSign(r.robot, name, r.size.max.y + 0.4f, 0, cube.GetComponent<MeshRenderer>().sharedMaterial, font, g.transform, true);
            r.sign.Hide(true);
            cube.SetActive(false);
            Destroy(cube);
        }

        // From the model itself.
        public static Bounds Measure(Transform robot)
        {
            Bounds all = new Bounds(new Vector3(0f, 0.8f, 0f), new Vector3(1.6f, 1.6f, 2.2f));
            bool found = false;
            foreach (MeshFilter f in robot.GetComponentsInChildren<MeshFilter>())
            {
                if (f.sharedMesh == null) continue;
                Bounds b = f.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = f.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                    p = Vector3.Scale(robot.InverseTransformPoint(p), robot.lossyScale);
                    if (!found) all = new Bounds(p, Vector3.zero);
                    found = true;
                    all.Encapsulate(p);
                }
            }
            return all;
        }

        void Start() { StartCoroutine(Life()); }

        void OnDestroy() { if (sign != null) sign.Remove(); }

        void LateUpdate()
        {
            if (robot == null) return;
            bool show = !power.Steered && (doing != "" || power.Low);
            sign.Hide(!show);
            if (show) sign.Show(RobotDriver.Halted ? "HALTED" : driver != null && driver.WaitsForPerson ? "After you!" : driver != null && driver.WaitsForDoor ? "Opening the door" : doing != "" ? doing : "Battery low", 0, power);
        }

        IEnumerator Life()
        {
            bool goHome = false;
            while (true)
            {
                doing = "";
                if (!power.Steered && (power.HasErrand || goHome) && robot.gameObject.activeInHierarchy)
                {
                    bool visit = power.Visiting;
                    doing = "On my way";
                    yield return Prepare();
                    float step = body.stepOffset;
                    body.stepOffset = 0.2f;                     // over the door sills
                    driver.pace = power.Pace(false);
                    if (power.HasErrand) yield return power.Errand(driver, Speed, () => power.Steered, s => doing = s);
                    else
                    {
                        doing = "On my way back";
                        driver.speed = Speed;
                        driver.stop = () => power.Steered || power.HasErrand;
                        yield return power.Park(driver);
                    }
                    body.stepOffset = step;
                    goHome = visit && !power.Steered;
                    continue;
                }
                goHome = false;
                for (float t = 0f; t < 0.25f; t += Time.deltaTime) yield return null;
            }
        }

        // Its floor plan is only measured when it needs one.
        IEnumerator Prepare()
        {
            if (driver == null) driver = MakeDriver(station, warehouse, robot, body, size, power, Margin);
            if (!driver.Map.Ready) yield return driver.Map.Measure();
        }

        // With a floor plan that reaches from the benches to the hangar. It still has to be measured.
        public static RobotDriver MakeDriver(CartStation station, Transform warehouse, Transform robot, CharacterController body, Bounds size, RobotPower power, float margin)
        {
            Bounds around = new Bounds(robot.position, Vector3.zero);
            foreach (string n in new[] { "PackingArea", "LoadingArea" })
            {
                Transform area = warehouse.Find(n);
                if (area != null) foreach (Transform t in area) around.Encapsulate(t.position);
            }
            around.Encapsulate(new Vector3(power.Station.x, around.center.y, power.Station.z));
            around.Expand(new Vector3(20f, 0f, 20f));
            RobotPower.AddPlaces(ref around);
            Shape itself = new Shape(margin, new Block(new Pose2(size.center.x, size.center.z, 0f), size.size.x, size.size.z));
            RobotDriver d = new RobotDriver(robot, body, new RobotMap(around, warehouse.position.y, size.max.y + 0.05f), itself) { others = () => CartBlocks(station) };
            power.Driver = d;
            return d;
        }

        // All carts on the floor, with their handles. "coming": and the one that Echo is putting down.
        public static List<Block> CartBlocks(CartStation station, bool coming = true)
        {
            var all = coming ? new List<Block>(RackRobot.PutsDown) : new List<Block>();
            foreach (SupplyCart c in station.Carts) if (!station.RobotHolds(c) || c == station.RobotHas) all.Add(new Block(Pose2.Of(c.transform).Moved(0f, SupplyCart.HandleOut * 0.5f), c.Made.Outside.x, c.Made.Outside.z + SupplyCart.HandleOut));
            return all;
        }
    }
}
