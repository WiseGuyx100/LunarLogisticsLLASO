using UnityEngine;

namespace LLASO.Office
{
    // Wall switch by the door: aim and press E to cycle the office lights.
    [DisallowMultipleComponent]
    public class OfficeLightSwitch : MonoBehaviour, IOfficeInteractable
    {
        public OfficeLights lights;

        public string Prompt
        {
            get
            {
                if (lights == null) return null;
                switch (lights.mode)
                {
                    case OfficeLights.Mode.Dim: return "Lights are DIM - switch to BRIGHT";
                    case OfficeLights.Mode.Bright: return "Lights are BRIGHT - switch to LEDs ONLY";
                    default: return "LEDs ONLY - switch to DIM";
                }
            }
        }

        public void Interact()
        {
            if (lights != null) lights.Next();
        }
    }
}
