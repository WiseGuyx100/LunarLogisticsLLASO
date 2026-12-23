using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LLASO.Orders
{
    // Makes a button react the moment it is pressed, and keep going while it is held down.
    public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        const float FirstWait = 0.4f, NextWait = 0.1f;

        public Action pressed;
        Button button;
        bool held;
        float next;

        public static void On(Button button, Action pressed)
        {
            HoldButton h = button.gameObject.AddComponent<HoldButton>();
            h.button = button;
            h.pressed = pressed;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || !button.IsInteractable()) return;
            held = true;
            next = Time.unscaledTime + FirstWait;
            pressed();
        }

        public void OnPointerUp(PointerEventData e) { held = false; }
        public void OnPointerExit(PointerEventData e) { held = false; }
        void OnDisable() { held = false; }

        void Update()
        {
            if (!held || Time.unscaledTime < next) return;
            next = Time.unscaledTime + NextWait;
            if (button.IsInteractable()) pressed();
            else held = false;
        }
    }
}
