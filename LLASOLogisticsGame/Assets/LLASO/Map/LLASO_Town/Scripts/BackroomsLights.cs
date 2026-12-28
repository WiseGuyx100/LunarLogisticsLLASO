using UnityEngine;

namespace LLASO.Town
{
    // The ceiling lights of the yellow shop. Now and then they stutter, sometimes they go out completely,
    // and whoever is standing in there is never in the same place afterwards.
    public class BackroomsLights : MonoBehaviour
    {
        public Renderer room;
        [Tooltip("Which materials of the room go dark with the lights")]
        public int[] inside;
        public Transform figure;
        public Vector3[] spots;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock block;
        float next, ends, shown = -1f;
        bool blackout, moved;
        int spot;

        void OnEnable()
        {
            next = Time.time + Random.Range(5f, 10f);
            Show(1f);
        }

        void Update()
        {
            float now = Time.time;
            if (now >= next)
            {
                blackout = Random.value < 0.4f;
                ends = now + (blackout ? Random.Range(0.8f, 1.6f) : Random.Range(0.3f, 0.8f));
                next = ends + Random.Range(6f, 16f);
                moved = false;
            }
            if (now >= ends) { Show(1f); return; }

            if (!moved) { Move(); moved = true; }
            Show(blackout || Mathf.PerlinNoise(now * 16f, 0.5f) < 0.5f ? 0.06f : 0.8f);
        }

        // One time in three nobody is there at all.
        void Move()
        {
            if (figure == null || spots == null || spots.Length == 0) return;
            spot = (spot + Random.Range(1, spots.Length + 1)) % (spots.Length + 1);
            figure.gameObject.SetActive(spot < spots.Length);
            if (spot < spots.Length) figure.localPosition = spots[spot];
        }

        void Show(float light)
        {
            if (room == null || inside == null || Mathf.Approximately(light, shown)) return;
            shown = light;
            if (block == null) block = new MaterialPropertyBlock();
            block.SetColor(BaseColor, new Color(light, light, light, 1f));
            foreach (int i in inside) room.SetPropertyBlock(block, i);
        }
    }
}
