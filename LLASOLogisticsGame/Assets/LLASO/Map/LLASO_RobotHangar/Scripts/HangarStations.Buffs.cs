using System;
using System.Collections;
using System.Collections.Generic;
using LLASO.Orders;
using LLASO.Packing;
using LLASO.Robots;
using LLASO.Sorting;
using LLASO.Storage;
using UnityEngine;

namespace LLASO.RobotHangar
{
    // The tablet's page for Charlie's "Machine Love" (key 2, then 5): what Charlie does for the player now, one line for each. While the
    // player is charged it also has the buttons that work from anywhere: the computer, the robots and their minigames.
    // PlayerBuffs (LLASO_Robots) decides what is on.
    public partial class HangarStations
    {
        static readonly Color BuffGold = new Color32(255, 205, 70, 255);

        bool tabletPage;                                    // the open panel came from the tablet
        bool remote;                                        // the player steers a robot from far away
        ComputerScreen far;                                 // the computer that is used from far away
        Transform farSpot;
        Action afterwards;                                  // as soon as the keys are back

        void OpenBuffs()
        {
            OpenPanel("CHARLIE'S BUFFS", BuffState, BuffRows);
            tabletPage = true;
        }

        static string BuffState()
        {
            if (CharlieUpgrades.Colonel) return "They work everywhere.";
            if (PlayerBuffs.IsNear) return "Charlie is near. You have all of these now.";
            return PlayerBuffs.Left > 0f ? "You left Charlie. These last " + Mathf.CeilToInt(PlayerBuffs.Left) + " more seconds." : "All off. Go to Charlie to get them back.";
        }

        List<HangarPanel.Row> BuffRows()
        {
            var rows = new List<HangarPanel.Row>();
            Action<string, Color, string> add = (name, color, words) => rows.Add(new HangarPanel.Row { name = name, color = color, words = () => words });
            if (CharlieUpgrades.Nullscape || CharlieUpgrades.Company)
            {
                add("Hands", Look.Green, "E takes more: up to " + PlayerBuffs.MostItems + " items, or " + PlayerBuffs.MostCtbs + " CTBs. Nothing is too heavy.");
                add("Lifting", Look.Green, "G picks up a robot and puts it down.");
                add("Scanner", Look.Green, "Q approves and fixes items, and seals CTBs.");
                add("Shopping", Look.Green, "The shop has a button for a whole day.");
            }
            if (CharlieUpgrades.Kill) add("Speed", Look.Green, "You walk and run faster.");
            if (CharlieUpgrades.Major) add("Fixing", Look.Green, CharlieUpgrades.Retirement ? "Click a robot: fixed, charged and overcharged." : "Click a robot: fixed and fully charged.");
            if (CharlieUpgrades.OneForAll) add("Teaching", Look.Green, "One good example is enough for a robot.");
            if (CharlieUpgrades.Recharges)
            {
                var row = new HangarPanel.Row { name = "Charge", color = BuffGold, words = () => PlayerBuffs.Charged ? PlayerBuffs.Percent(PlayerBuffs.Charge) + " left. These work from anywhere:" : "Empty. Charlie charges you." };
                row.Add("Computer", Look.Purple, () => FromAnywhere(OpenComputer));
                row.Add("Robots", Look.Purple, () => FromAnywhere(OpenTabletDesk));
                row.Add("Minigames", Look.Purple, () => FromAnywhere(OpenGames));
                rows.Add(row);
            }
            if (rows.Count == 0) add("Nothing", Look.Dim, "Charlie's other upgrades are switched off.");
            return rows;
        }

        void FromAnywhere(Action does)
        {
            if (PlayerBuffs.Charged) does();
        }

        void After(Action does)
        {
            ClosePanel();
            afterwards = () => { if (PlayerBuffs.Charged) does(); };
        }

        // ---------------------------------------------------------------- robots

        // The hangar's control desk, and Bob.
        void OpenTabletDesk()
        {
            OpenPanel("ROBOTS", () => "Your charge: " + PlayerBuffs.Percent(PlayerBuffs.Charge) + ". Steer a robot, or send it to the hangar.", () =>
            {
                List<HangarPanel.Row> rows = DeskRows(true);
                if (BobCrane.Instance != null)
                    rows.Add(new HangarPanel.Row { name = BobCrane.Name, color = ResearchTree.BranchOf(BobCrane.Name).color, words = () => StationPower.Empty(BobCrane.Name) ? StationPower.Words : BobCrane.Instance.Doing != "" ? BobCrane.Instance.Doing : "Ready" }
                        .Add("Steer", Look.Purple, () => After(() => { BobCrane.Instance.TakeControl(); remote = true; })));
                return rows;
            });
            tabletPage = true;
        }

        // ---------------------------------------------------------------- minigames

        void OpenGames()
        {
            OpenPanel("MINIGAMES", () => "Your charge: " + PlayerBuffs.Percent(PlayerBuffs.Charge) + ".", () =>
            {
                var rows = new List<HangarPanel.Row>();
                AlphaStation alpha = AlphaStation.Instance;
                BravoStation bravo = BravoStation.Instance;
                if (alpha != null && alpha.Ready)
                    rows.Add(new HangarPanel.Row { name = "Alpha", color = ResearchTree.BranchOf("Alpha").color, words = () => alpha.IsAsking ? "Needs you for an item." : "Doesn't need you now." }
                        .Add("Open", Look.Purple, () => After(() => alpha.Open(false))));
                if (bravo != null)
                    rows.Add(new HangarPanel.Row { name = "Bravo", color = ResearchTree.BranchOf("Bravo").color, words = () => bravo.Bag != null ? "Needs you for a CTB." : "Doesn't need you now." }
                        .Add("Open", Look.Purple, () => { if (bravo.Bag != null) After(() => bravo.Use(false)); }));
                if (RepairStation.Instance != null)
                    rows.Add(new HangarPanel.Row { name = "Repair", color = BuffGold, words = () => Breakdowns.Broken != null ? Breakdowns.Broken.name + " is broken." : "No robot is broken." }
                        .Add("Open", Look.Purple, () => { if (Breakdowns.Broken != null) After(() => RepairStation.Instance.Use(false)); }));
                return rows;
            });
            tabletPage = true;
        }

        // ---------------------------------------------------------------- the office computer

        // The team's computer moves the player's view to its "cameraSpot". For this one time that spot is where the view already is.
        void OpenComputer()
        {
            ComputerScreen found = null;
            foreach (ComputerScreen c in FindObjectsByType<ComputerScreen>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (c.isActiveAndEnabled && c.computerUI != null && !c.inputLocked && c.computerUI.GetComponentInChildren<SupplyShop>(true) != null) found = c;
            if (found == null) { Tell("The office computer doesn't answer.", 4f); return; }
            After(() => StartCoroutine(UseComputer(found)));
        }

        IEnumerator UseComputer(ComputerScreen c)
        {
            Camera eyes = View();
            if (eyes == null || far != null) yield break;
            far = c;
            if (farSpot == null) { farSpot = new GameObject("Tablet View (made in Play)").transform; farSpot.SetParent(home, false); }
            farSpot.SetPositionAndRotation(eyes.transform.position, eyes.transform.rotation);
            Transform spot = c.cameraSpot;
            float slow = c.moveTime;
            c.cameraSpot = farSpot;
            c.moveTime = 0.1f;
            AIHelper.IsChatOpen = true;                     // no walking away until it is on
            c.StartCoroutine("TurnOnRoutine");
            for (float t = 0f; t < 2f && !c.computerUI.activeInHierarchy; t += Time.unscaledDeltaTime) yield return null;
            AIHelper.IsChatOpen = false;
            c.cameraSpot = spot;
            while (c != null && c.computerUI.activeInHierarchy) yield return null;
            yield return null;
            for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime) yield return null;       // the view goes back first
            if (c != null) c.moveTime = slow;
            far = null;
        }

        // ---------------------------------------------------------------- when the charge runs out

        void CheckCharge()
        {
            if (remote && RobotControlHub.Controlled == null) remote = false;
            if (PlayerBuffs.Charged) return;
            if (remote)
            {
                remote = false;
                RobotControlHub.Controlled.Release();
            }
            if (far != null && far.computerUI.activeInHierarchy && !far.inputLocked && RobotControlHub.Controlled == null && !leaving)
            {
                leaving = true;
                far.StartCoroutine("TurnOffRoutine");
            }
            if (far == null) leaving = false;
        }
        bool leaving;
    }
}
