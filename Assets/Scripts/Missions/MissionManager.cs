using System;

namespace SecondEarth.Missions
{
    // Sequences the tutorial, encounter and capture objectives for a single run.
    internal sealed class MissionManager
    {
        internal enum Step { Gear, Move, Aim, Refill, Fight, ReachTower, Capture, Outpost }

        public Step Current { get; private set; }
        public event Action<string> Changed;

        public MissionManager(bool captured) => Current = captured ? Step.Outpost : Step.Gear;

        public string Objective => Current switch
        {
            Step.Gear => "Collect your gear",
            Step.Move => "Move with WASD",
            Step.Aim => "Aim with the right mouse button",
            Step.Refill => "Refill at the landing station",
            Step.Fight => "Defeat the Scouts and Warrior",
            Step.ReachTower => "Reach the capture tower",
            Step.Capture => "Activate the Zone 1 tower",
            _ => "Resupply at Outpost A"
        };

        public string Briefing => Current switch
        {
            Step.Gear => "Soldier, collect the three supply crates near the lander.",
            Step.Move => "Gear secured. Move out and check your suit controls.",
            Step.Aim => "Now aim your rifle. Keep it ready for first contact.",
            Step.Refill => "Top up your oxygen at the landing station before you leave.",
            Step.Fight => "Zone 1 is open. Clear the Scout patrols and the Warrior.",
            Step.ReachTower => "The area is clear. Move to the control tower.",
            Step.Capture => "Activate the tower and hold your position until we have control.",
            _ => "Zone 1 is secure. Outpost A is online. Refill and check your supplies."
        };

        public void ObserveArrival(int gearRemaining, bool moved, bool aimed, bool refilled)
        {
            if (Current == Step.Gear && gearRemaining == 0) Advance("Gear collected");
            else if (Current == Step.Move && moved) Advance("Movement checked");
            else if (Current == Step.Aim && aimed) Advance("Aim checked");
            else if (Current == Step.Refill && refilled) Advance("M0 Arrival complete");
        }

        public void EnemiesCleared()
        {
            if (Current == Step.Fight) Advance("Encounter cleared");
        }

        public void ReachTower()
        {
            if (Current == Step.ReachTower) Advance("M1 First Contact complete");
        }

        public void CaptureZone()
        {
            if (Current == Step.Capture) Advance("M2 Secure Zone 1 complete");
        }

        private void Advance(string completed)
        {
            Current = (Step)((int)Current + 1);
            Changed?.Invoke(completed);
        }
    }
}
