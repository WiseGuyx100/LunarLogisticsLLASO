using UnityEngine;

namespace LLASO.RobotHangar
{
    // Turns a hanging decoration slowly round its own upright axis.
    public class SlowSpin : MonoBehaviour
    {
        public float degreesPerSecond = 5f;

        void Update() { transform.Rotate(0f, degreesPerSecond * Time.deltaTime, 0f, Space.Self); }
    }
}
