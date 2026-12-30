using System.Collections.Generic;
using LLASO.Orders;
using UnityEngine;

namespace LLASO.Sorting
{
    // One thing Alpha can learn: a group of the shop, or spotting damage.
    public class Lesson
    {
        public string name;
        public int inARow;
        public bool known;
    }

    public enum Answer { Right, WrongGroup, MissedDamage, NotDamaged }

    // What Alpha has learned so far, and the question about the supply in front of it. No Unity objects in here.
    public class SortingLessons
    {
        public const string Damage = "Damaged";
        public const int Choices = 4;

        // One of these is always among the wrong answers. Nothing in the shop could belong to them.
        static readonly string[] Silly =
        {
            "Miku", "Teto", "Neru", "Dinosaurs", "Haunted Dolls", "Homework", "Moon Cheese", "Pirate Treasure", "Garden Gnomes", "Space Cats",
        };

        public readonly List<Lesson> lessons = new List<Lesson>();      // the groups in the order of the shop, then damage
        public readonly string[] choices = new string[Choices];
        public readonly HashSet<string> tried = new HashSet<string>();  // wrong answers already given for this supply
        public int needInARow = 3;

        // From the research tree. What the player taught Alpha is kept next to it.
        public bool knowsAll;           // Mainframe: no more lessons
        public bool fixes;              // Who's the alpha?: a broken one is fixed, so there is nothing to spot

        string group;
        bool damaged;

        public SortingLessons(IEnumerable<Supply> catalog)
        {
            foreach (Supply s in catalog)
                if (Find(s.group) == null) lessons.Add(new Lesson { name = s.group });
            lessons.Add(new Lesson { name = Damage });
        }

        public Lesson Find(string name) { return lessons.Find(l => l.name == name); }

        public int Known { get { return lessons.FindAll(Knows).Count; } }

        public bool Knows(Lesson l) { return l != null && (l.known || knowsAll || (fixes && l.name == Damage)); }

        // Would Alpha do this one without asking?
        public bool Knows(string supplyGroup, bool isDamaged) { return Knows(Find(isDamaged ? Damage : supplyGroup)); }

        // The lesson that this supply is about.
        public Lesson Current { get { return Find(damaged ? Damage : group); } }

        public string RightAnswer { get { return damaged ? Damage : group; } }

        // A new supply: its own group, two other groups and one silly answer, in random order.
        public void Ask(string supplyGroup, bool isDamaged)
        {
            group = supplyGroup;
            damaged = isDamaged;
            tried.Clear();

            var others = new List<string>();
            foreach (Lesson l in lessons)
                if (l.name != Damage && l.name != group) others.Add(l.name);
            var picked = new List<string> { group };
            while (picked.Count < Choices - 1 && others.Count > 0)
            {
                int n = Random.Range(0, others.Count);
                picked.Add(others[n]);
                others.RemoveAt(n);
            }
            picked.Add(Silly[Random.Range(0, Silly.Length)]);
            for (int i = 0; i < Choices; i++)
            {
                int n = Random.Range(0, picked.Count);
                choices[i] = picked[n];
                picked.RemoveAt(n);
            }
        }

        // The player's answer. Only a supply that is right the first time counts towards "in a row"; a wrong answer starts
        // that lesson again. "learned" is true at the moment Alpha has learned it.
        public Answer Try(string choice, out bool learned)
        {
            learned = false;
            Lesson lesson = Current;
            if (choice == RightAnswer)
            {
                if (tried.Count == 0 && !lesson.known)
                {
                    lesson.inARow++;
                    learned = lesson.known = lesson.inARow >= needInARow;
                }
                return Answer.Right;
            }
            tried.Add(choice);
            if (!lesson.known) lesson.inARow = 0;
            return choice == Damage ? Answer.NotDamaged : damaged ? Answer.MissedDamage : Answer.WrongGroup;
        }
    }
}
