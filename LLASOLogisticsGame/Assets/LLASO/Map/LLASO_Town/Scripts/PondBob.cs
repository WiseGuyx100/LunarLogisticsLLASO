using UnityEngine;

namespace LLASO.Town
{
    // A duck on a pond: up and down a little, round and round a little.
    public class PondBob : MonoBehaviour
    {
        public float height = 0.03f, drift = 0.8f;
        Vector3 home;
        float offset;

        void Start()
        {
            home = transform.localPosition;
            offset = home.x * 1.7f + home.z;
        }

        void Update()
        {
            float t = Time.time * 0.35f + offset;
            transform.localPosition = home + new Vector3(Mathf.Cos(t) * drift, Mathf.Sin(t * 5f) * height, Mathf.Sin(t) * drift);
            transform.localRotation = Quaternion.Euler(0f, -t * Mathf.Rad2Deg, 0f);      // looks the way it swims
        }
    }
}
