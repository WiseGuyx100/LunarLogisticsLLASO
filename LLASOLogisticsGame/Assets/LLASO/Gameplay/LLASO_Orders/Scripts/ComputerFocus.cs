using System.Collections.Generic;
using UnityEngine;

namespace LLASO.Orders
{
    // While the player uses the computer, only the computer listens.
    //   - The keys typed into the login ("admin" has an M in it, "123" a 1 and a 2) don't open the manifest, scanner or tablet.
    //   - The computer's screen is on top, so the invisible panels of the game's HUD can't catch clicks meant for its buttons.
    //   - The world behind the screen isn't drawn, because it is completely covered. That is most of the work of a frame.
    // DeliveryManager adds this when the game starts. The team's own scripts are only switched off and on again.
    public class ComputerFocus : MonoBehaviour
    {
        const int OnTop = 900;                  // above the HUD (0), below the tablet's own canvas (1000)
        const float ShortView = 60f;            // metres, while the camera moves towards the screen

        // By name, so nothing breaks when one of them is missing. Doors aren't here: they would forget who stands in front of them.
        static readonly HashSet<string> Tools = new HashSet<string>
        {
            "ManifestManager", "ScannerToggle", "TabletToggle", "KeybindsUI", "AIHelper", "ItemInspector", "ItemTracker",
            "FirstPersonPickup", "OfficeInteractor", "OfficeInteraction",
        };

        readonly List<ComputerScreen> computers = new List<ComputerScreen>();
        readonly List<MonoBehaviour> tools = new List<MonoBehaviour>();
        readonly List<MonoBehaviour> switchedOff = new List<MonoBehaviour>();
        ComputerScreen current;
        bool screenSeen;
        float startedAt;

        Canvas canvas;
        int oldOrder;
        Camera view;
        int oldMask;
        CameraClearFlags oldClear;
        float oldFar;
        bool blind;

        public bool InUse { get { return current != null; } }

        void Start()
        {
            foreach (GameObject root in gameObject.scene.GetRootGameObjects())
                foreach (MonoBehaviour m in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (m == null) continue;
                    if (m is ComputerScreen) computers.Add((ComputerScreen)m);
                    else if (Tools.Contains(m.GetType().Name)) tools.Add(m);
                }
        }

        void Update()
        {
            if (current != null) return;
            foreach (ComputerScreen c in computers)
            {
                if (c == null || !c.isActiveAndEnabled || c.computerUI == null) continue;
                if (!c.computerUI.activeInHierarchy && !(Input.GetKeyDown(KeyCode.E) && !c.inputLocked && LookingAt(c))) continue;
                Begin(c);
                return;
            }
        }

        void LateUpdate()
        {
            if (current == null) return;
            bool open = current.computerUI != null && current.computerUI.activeInHierarchy;
            if (open) screenSeen = true;
            else if (screenSeen || Time.time > startedAt + current.moveTime + 1f)
            {
                End();
                return;
            }
            // When the player drives a robot from the computer, the screen is see-through and the world is needed again.
            SetBlind(open && current.computerCanvasGroup.alpha >= 1f);
        }

        void OnDisable() { End(); }

        // The same test as in ComputerScreen, so this starts in the same moment.
        static bool LookingAt(ComputerScreen c)
        {
            Camera cam = Camera.main;
            RaycastHit hit;
            return cam != null && Physics.Raycast(cam.transform.position, cam.transform.forward, out hit, c.interactDistance) &&
                   hit.transform.IsChildOf(c.transform);
        }

        void Begin(ComputerScreen c)
        {
            current = c;
            screenSeen = false;
            startedAt = Time.time;

            ToolsOff();

            canvas = c.computerUI.GetComponentInParent<Canvas>(true);
            if (canvas != null)
            {
                canvas = canvas.rootCanvas;
                oldOrder = canvas.sortingOrder;
                canvas.sortingOrder = OnTop;
            }

            view = Camera.main;
            if (view == null) return;
            oldMask = view.cullingMask;
            oldClear = view.clearFlags;
            oldFar = view.farClipPlane;
            view.farClipPlane = Mathf.Min(oldFar, ShortView);
        }

        // Also used by other full screens, such as Alpha's. Always call ToolsOn afterwards.
        public void ToolsOff()
        {
            foreach (MonoBehaviour tool in tools)
            {
                if (tool == null || !tool.enabled) continue;
                TabletToggle tablet = tool as TabletToggle;
                if (tablet != null)
                {
                    tablet.SetOut(false);
                    if (tablet.tablet != null) tablet.tablet.SetActive(false);
                }
                tool.enabled = false;
                switchedOff.Add(tool);
            }
        }

        public void ToolsOn()
        {
            foreach (MonoBehaviour tool in switchedOff)
                if (tool != null) tool.enabled = true;
            switchedOff.Clear();
        }

        void End()
        {
            if (current == null) return;
            SetBlind(false);
            if (view != null) view.farClipPlane = oldFar;
            if (canvas != null) canvas.sortingOrder = oldOrder;
            ToolsOn();
            current = null;
        }

        void SetBlind(bool on)
        {
            if (view == null || blind == on) return;
            blind = on;
            view.cullingMask = on ? 0 : oldMask;
            view.clearFlags = on ? CameraClearFlags.SolidColor : oldClear;
            if (screenSeen) view.farClipPlane = oldFar;
        }
    }
}
