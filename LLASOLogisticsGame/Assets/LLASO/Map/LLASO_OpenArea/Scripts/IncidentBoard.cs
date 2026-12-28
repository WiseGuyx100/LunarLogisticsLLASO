using UnityEngine;

namespace LLASO.OpenArea
{
    // "Days without an incident" board. Set Days in the Inspector (or right-click > Reset to 0).
    // Optionally counts up while playing, one day every Seconds Per Day.
    [ExecuteAlways]
    public class IncidentBoard : EditableSign
    {
        public int days = 0;
        public bool countUpInPlayMode = false;
        public float secondsPerDay = 600f;
        float timer;

        protected override string DisplayText { get { return days.ToString(); } }

        [ContextMenu("Reset to 0")]
        public void ResetCounter() { days = 0; Apply(); }

        public void AddDay() { days++; Apply(); }

        void Update()
        {
            if (!Application.isPlaying || !countUpInPlayMode) return;
            timer += Time.deltaTime;
            if (timer >= secondsPerDay) { timer = 0f; AddDay(); }
        }
    }
}
