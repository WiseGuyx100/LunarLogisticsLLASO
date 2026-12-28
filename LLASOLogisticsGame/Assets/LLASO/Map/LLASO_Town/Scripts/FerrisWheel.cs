using UnityEngine;

namespace LLASO.Town
{
    // Turns the wheel and keeps every cabin hanging upright.
    public class FerrisWheel : MonoBehaviour
    {
        public Transform wheel;
        public Transform[] cabins;
        public float radius = 11f;
        public float degreesPerSecond = 3f;
        float angle;

        void Update()
        {
            angle = Mathf.Repeat(angle + degreesPerSecond * Time.deltaTime, 360f);
            Pose(angle);
        }

        public void Pose(float degrees)
        {
            if (wheel != null) wheel.localRotation = Quaternion.Euler(0f, 0f, degrees);
            for (int i = 0; cabins != null && i < cabins.Length; i++)
            {
                if (cabins[i] == null) continue;
                float t = (degrees + 360f * i / cabins.Length) * Mathf.Deg2Rad;
                cabins[i].localPosition = new Vector3(Mathf.Cos(t) * radius, Mathf.Sin(t) * radius, 0f);
            }
        }
    }
}
