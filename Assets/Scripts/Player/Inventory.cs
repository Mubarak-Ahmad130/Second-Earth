using System;

namespace SecondEarth.Player
{
    public enum Supply { Ammo, Medkit, OxygenTank }

    // Holds carried supplies and transfers reserve rounds into the magazine.
    public sealed class Inventory
    {
        public int Reserve { get; private set; } = 90;
        public int Medkits { get; private set; }
        public int Tanks { get; private set; }
        public event Action Changed;

        public Inventory(int reserve = 90, int medkits = 0, int tanks = 0)
        {
            Reserve = reserve;
            Medkits = medkits;
            Tanks = tanks;
        }

        public void Add(Supply supply, int amount)
        {
            switch (supply)
            {
                case Supply.Ammo: Reserve += amount; break;
                case Supply.Medkit: Medkits += amount; break;
                case Supply.OxygenTank: Tanks += amount; break;
            }
            Changed?.Invoke();
        }

        public int TakeRounds(int capacity)
        {
            int rounds = Math.Min(capacity, Reserve);
            Reserve -= rounds;
            Changed?.Invoke();
            return rounds;
        }

        public void UseMedkit(Health health)
        {
            if (Medkits == 0 || !health.UseMedkit()) return;
            Medkits--;
            Changed?.Invoke();
        }

        public void UseTank(OxygenSystem oxygen)
        {
            if (Tanks == 0 || !oxygen.UseTank()) return;
            Tanks--;
            Changed?.Invoke();
        }
    }
}
