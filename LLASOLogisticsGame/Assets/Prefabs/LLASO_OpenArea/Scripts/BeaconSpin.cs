using UnityEngine;

namespace LLASO.OpenArea
{
    // Rotating warning beacon light.
    public class BeaconSpin : MonoBehaviour
    {
        public Transform spinner;
        public float degreesPerSecond = 220f;

        void Update()
        {
            if (spinner != null) spinner.Rotate(0f, degreesPerSecond * Time.deltaTime, 0f, Space.Self);
        }
    }
}
