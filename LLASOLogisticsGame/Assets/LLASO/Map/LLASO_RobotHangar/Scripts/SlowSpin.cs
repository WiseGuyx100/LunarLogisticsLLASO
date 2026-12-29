using LLASO.PlayMode;
using UnityEngine;

namespace LLASO.RobotHangar
{
    // Turns a hanging decoration slowly round its own upright axis.
    public class SlowSpin : MonoBehaviour, IPlayModeLook
    {
        public float degreesPerSecond = 5f;

        void Update() { transform.Rotate(0f, degreesPerSecond * Time.deltaTime, 0f, Space.Self); }

        // LLASO > Transform to Play Mode. HangarStations only exists in Play, so the hologram asks it to show the live screens.
        public void ShowInScene(PlayLook look) { if (name.StartsWith("Hologram")) HangarStations.ShowInScene(look); }
    }
}
