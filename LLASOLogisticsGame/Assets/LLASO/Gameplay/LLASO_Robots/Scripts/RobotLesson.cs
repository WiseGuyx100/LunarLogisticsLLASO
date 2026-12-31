using System;
using System.Collections.Generic;
using UnityEngine;

namespace LLASO.Robots
{
    // One job that a robot learns by watching: so many good ones in a row, and it can do it alone. The same rule as Alpha's.
    // Everything in here can be saved with JsonUtility, for when the game gets saved games.
    [Serializable]
    public class RobotLesson
    {
        public string robot, job;
        public int need = 3;
        public int inARow;
        public bool known;

        // True at the moment it has learned the job.
        // "wise": there was a part in it that Alpha scanned with "Mainframe". Then this one was enough.
        public bool Good(bool wise = false)
        {
            if (known) return false;
            wise |= PlayerBuffs.Teaches;                        // "Machine Love": the player shows it perfectly
            inARow = wise ? Mathf.Max(need, inARow + 1) : inARow + 1;
            return known = inARow >= need;
        }

        // The start of the message when a robot has learned something.
        public static string By(bool wise) { return wise ? "Alpha's wisdom! " : PlayerBuffs.Teaches ? "Machine Love! " : ""; }

        public void Mistake() { if (!known) inARow = 0; }
    }

    // How the player moves carts. Delta copies this: which cart goes first, how full it is by then, and where it is parked.
    [Serializable]
    public class CartHabits
    {
        [Serializable]
        public class Choice { public string took; public List<string> left = new List<string>(); public bool fullest; public float filled; }

        [Serializable]
        public class Spot { public string cart; public float x, z, turn; }

        public List<Choice> choices = new List<Choice>();
        public List<Spot> spots = new List<Spot>();
        const int Remember = 8;

        // "filled" goes from 0, empty, to 1. Only carts with something in them are passed.
        public void Took(string cart, float filled, Dictionary<string, float> others)
        {
            var c = new Choice { took = cart, filled = filled, fullest = true };
            foreach (KeyValuePair<string, float> o in others)
            {
                c.left.Add(o.Key);
                if (o.Value > filled + 0.05f) c.fullest = false;
            }
            choices.Add(c);
            if (choices.Count > Remember) choices.RemoveAt(0);
        }

        // One spot for every kind of cart: the newest.
        public void Parked(string cart, float x, float z, float turn)
        {
            spots.RemoveAll(s => s.cart == cart);
            spots.Add(new Spot { cart = cart, x = x, z = z, turn = turn });
        }

        public Spot SpotOf(string cart) { return spots.FindLast(s => s.cart == cart); }

        // From 0 to 1: how often the player took the fullest cart, when there was something to choose.
        public float FullestFirst
        {
            get
            {
                int all = 0, yes = 0;
                foreach (Choice c in choices) if (c.left.Count > 0) { all++; if (c.fullest) yes++; }
                return all == 0 ? 1f : (float)yes / all;
            }
        }

        // From 0 to 1: how often this kind was picked when it stood there with others.
        public float Liking(string cart)
        {
            int all = 0, yes = 0;
            foreach (Choice c in choices)
            {
                if (c.left.Count == 0) continue;
                if (c.took == cart) { all++; yes++; }
                else if (c.left.Contains(cart)) all++;
            }
            return (yes + 0.5f) / (all + 1f);
        }

        // How full a cart is before it goes. Never so full that Alpha has to wait for a long time.
        public float GoesAt
        {
            get
            {
                if (choices.Count == 0) return 0.5f;
                float sum = 0f;
                foreach (Choice c in choices) sum += c.filled;
                return Mathf.Clamp(sum / choices.Count, 0.05f, 0.85f);
            }
        }

        // The bigger, the sooner it goes.
        public float Score(string cart, float filled)
        {
            float full = FullestFirst;
            return full * filled + (1f - full) * Liking(cart) * 1.2f;
        }

        // In words, for the player.
        public string Order()
        {
            if (FullestFirst >= 0.6f) return "the fullest cart first";
            string best = null;
            float most = 0f;
            foreach (Choice c in choices) if (Liking(c.took) > most) { most = Liking(c.took); best = c.took; }
            return "the " + best + " cart first";
        }
    }
}
