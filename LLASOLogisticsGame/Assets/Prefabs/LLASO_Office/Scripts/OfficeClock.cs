using System;
using TMPro;
using UnityEngine;

namespace LLASO.Office
{
    // Wall clock text for the office.
    //   Earth: the computer's local time (or a named time zone) with UTC underneath.
    //   Lunar: local solar time at the habitat. One lunar day (sunrise to sunrise) is a synodic month,
    //          29.53 Earth days, split into 24 lunar "hours". 12:00 is local noon (Sun highest).
    //          Lunations are counted from the new moon of 6 Jan 2000, 18:14 UTC.
    [DisallowMultipleComponent]
    public class OfficeClock : MonoBehaviour
    {
        public enum Kind { Earth, Lunar }
        public Kind kind = Kind.Earth;
        public TMP_Text label;

        [Tooltip("Earth clock: a time zone id such as \"America/Chicago\" or \"Central Standard Time\". Empty = this computer's time.")]
        public string timeZoneId = "";

        [Tooltip("Lunar clock: habitat longitude in degrees east (0 = centre of the near side).")]
        public float siteLongitude = 0f;

        const double Synodic = 29.530588853;
        static readonly DateTime NewMoonEpoch = new DateTime(2000, 1, 6, 18, 14, 0, DateTimeKind.Utc);

        TimeZoneInfo zone;
        float next;

        void Start()
        {
            if (!string.IsNullOrEmpty(timeZoneId))
            {
                try { zone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId); }
                catch (Exception) { zone = null; }
            }
        }

        void Update()
        {
            if (label == null || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.25f;
            DateTime utc = DateTime.UtcNow;
            label.text = kind == Kind.Earth ? EarthText(utc) : LunarText(utc);
        }

        string EarthText(DateTime utc)
        {
            DateTime local = zone != null ? TimeZoneInfo.ConvertTimeFromUtc(utc, zone) : utc.ToLocalTime();
            return local.ToString("HH:mm:ss") + "\n<size=45%>UTC " + utc.ToString("HH:mm") + "  " + local.ToString("ddd dd MMM").ToUpperInvariant() + "</size>";
        }

        string LunarText(DateTime utc)
        {
            double lunations = (utc - NewMoonEpoch).TotalDays / Synodic;
            double frac = lunations - Math.Floor(lunations);
            double hours = frac * 24.0 + siteLongitude / 15.0;
            hours = ((hours % 24.0) + 24.0) % 24.0;
            int h = (int)Math.Floor(hours);
            int m = (int)Math.Floor((hours - h) * 60.0);
            bool day = hours >= 6.0 && hours < 18.0;
            return string.Format("{0:00}:{1:00} LST\n<size=45%>LUNATION {2}  {3}</size>", h, m, (int)Math.Floor(lunations) + 1,
                                 day ? "DAYLIGHT" : "NIGHT");
        }
    }
}
