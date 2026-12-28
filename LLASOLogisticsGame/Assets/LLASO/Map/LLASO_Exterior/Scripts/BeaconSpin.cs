using UnityEngine;

namespace LLASO.Exterior
{
    // Rotating warning beacon light. Turned on by the sign-off kiosk when the shipment is submitted.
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
