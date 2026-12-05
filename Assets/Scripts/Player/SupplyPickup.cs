using SecondEarth.Core;
using UnityEngine;

namespace SecondEarth.Player
{
    // Animates a supply crate until the inventory claims it.
    internal sealed class SupplyPickup
    {
        private readonly Transform visual;
        private readonly Vector3 center;
        private readonly Supply supply;
        public Vector3 Position => center;
        public string Label => supply switch { Supply.Ammo => "Ammo", Supply.Medkit => "Medkit", _ => "Oxygen tank" };

        public SupplyPickup(Transform visual, Supply supply)
        {
            this.visual = visual;
            this.supply = supply;
            center = visual.position;
        }

        public void Animate(float time)
        {
            visual.position = center + Vector3.up * (Mathf.Sin(time * 2.6f) * 0.16f);
            visual.rotation = Quaternion.Euler(0f, time * 72f, 0f);
        }

        public void Collect(Inventory inventory)
        {
            inventory.Add(supply, supply == Supply.Ammo ? 30 : 1);
            AudioManager.Instance.Play("pickup");
            Object.Destroy(visual.gameObject);
        }
    }
}
