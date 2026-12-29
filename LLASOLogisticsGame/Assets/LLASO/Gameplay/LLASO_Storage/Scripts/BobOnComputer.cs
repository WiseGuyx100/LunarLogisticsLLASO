using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LLASO.Storage
{
    // Puts Bob on the robot screen of the office computer, below the other robots. The scene and RobotCameraApp stay as they are.
    public class BobOnComputer : MonoBehaviour
    {
        RobotCameraApp app;
        float next;

        void Start() { app = FindFirstObjectByType<RobotCameraApp>(FindObjectsInactive.Include); }

        void Update()
        {
            if (app == null) { enabled = false; return; }
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.3f;
            if (!app.isActiveAndEnabled) return;                // it connects its own buttons the first time the desktop is shown
            Connect();
            enabled = false;
        }

        void Connect()
        {
            string name = BobCrane.Name.ToUpper();
            int n = Mathf.Min(app.robotNames.Length, app.robotButtons.Length);
            if (n == 0 || Array.IndexOf(app.robotNames, name) >= 0) return;
            Button last = app.robotButtons[n - 1], bob = Instantiate(last.gameObject, last.transform.parent).GetComponent<Button>();
            bob.name = BobCrane.Name;
            bob.transform.SetSiblingIndex(last.transform.GetSiblingIndex() + 1);
            bob.onClick.RemoveAllListeners();
            TMP_Text text = bob.GetComponentInChildren<TMP_Text>(true);
            if (text != null) text.text = "[ " + name + " ]";
            Array.Resize(ref app.robotNames, n + 1);
            Array.Resize(ref app.robotButtons, n + 1);
            Array.Resize(ref app.robotObjects, n + 1);
            app.robotNames[n] = name;
            app.robotButtons[n] = bob;
            app.robotObjects[n] = gameObject;
            bob.onClick.AddListener(() => app.SendMessage("ShowCamera", n));
        }
    }
}
