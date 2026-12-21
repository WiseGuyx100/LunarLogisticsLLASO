using TMPro;
using UnityEngine;

namespace LLASO.Office
{
    // Scrolling headline strip along the bottom of the news screen. Edit 'message' freely (also at runtime).
    [DisallowMultipleComponent]
    public class NewsTicker : MonoBehaviour
    {
        public TMP_Text label;
        [TextArea] public string message =
            "ARTEMIS CREW COMPLETES LUNAR LANDING REHEARSAL  +++  LLASO CARGO RUN ON SCHEDULE  +++  " +
            "SOLAR ACTIVITY LOW, EVA WINDOW OPEN  +++  NEW LUNAR TERRAIN VEHICLE PASSES SOUTH POLE DRIVE TEST  +++  " +
            "PIXEL PACKERS TEAM SETS NEW PACKING EFFICIENCY RECORD  +++  ";
        public int visibleChars = 48;
        public float secondsPerChar = 0.11f;

        float t;
        int offset;

        void Update()
        {
            if (label == null || string.IsNullOrEmpty(message)) return;
            t += Time.deltaTime;
            if (t < secondsPerChar && label.text.Length > 0) return;
            t = 0f;
            offset = (offset + 1) % message.Length;
            string loop = message + message;
            while (loop.Length < offset + visibleChars) loop += message;
            label.text = "<mspace=0.6em>" + loop.Substring(offset, visibleChars) + "</mspace>";
        }
    }
}
