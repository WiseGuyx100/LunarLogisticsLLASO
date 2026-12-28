using UnityEngine;

namespace LLASO.Office
{
    // Plays a list of pixel frames on one material slot of a screen (news loop, weather pages).
    // frames are grouped into scenes of framesPerScene; each scene loops its frames for sceneTime seconds.
    [DisallowMultipleComponent]
    public class FlipbookScreen : MonoBehaviour
    {
        public Renderer target;
        public int materialIndex;
        public Texture2D[] frames = new Texture2D[0];
        public int framesPerScene = 1;
        public float frameTime = 0.4f;
        public float sceneTime = 6f;

        MaterialPropertyBlock block;
        int shown = -1;

        void Start()
        {
            if (target == null) target = GetComponentInChildren<Renderer>();
            block = new MaterialPropertyBlock();
        }

        void Update()
        {
            if (target == null || frames.Length == 0) return;
            int per = Mathf.Max(1, framesPerScene);
            int scenes = Mathf.Max(1, frames.Length / per);
            float t = Time.time;
            int scene = Mathf.FloorToInt(t / Mathf.Max(0.1f, sceneTime)) % scenes;
            int f = Mathf.FloorToInt(t / Mathf.Max(0.05f, frameTime)) % per;
            int idx = Mathf.Min(frames.Length - 1, scene * per + f);
            if (idx == shown || frames[idx] == null) return;
            shown = idx;
            target.GetPropertyBlock(block, materialIndex);
            block.SetTexture("_BaseMap", frames[idx]);
            block.SetTexture("_MainTex", frames[idx]);
            block.SetTexture("_EmissionMap", frames[idx]);
            target.SetPropertyBlock(block, materialIndex);
        }
    }
}
