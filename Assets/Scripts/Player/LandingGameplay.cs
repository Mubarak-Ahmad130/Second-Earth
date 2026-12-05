using System;
using System.Collections.Generic;
using SecondEarth.AI;
using SecondEarth.Combat;
using SecondEarth.Core;
using SecondEarth.Save;
using SecondEarth.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SecondEarth.Player
{
    // Assembles the playable landing scene after its procedural terrain has been built.
    [DisallowMultipleComponent]
    public sealed class LandingGameplay : MonoBehaviour
    {
        [Serializable]
        private struct SupplyPlacement
        {
            [Tooltip("Supply awarded by this pickup.")]
            public Supply supply;
            [Tooltip("World X and Z coordinates. Height is sampled from Mars terrain.")]
            public Vector2 position;
        }

        [Header("Mars placements")]
        [Tooltip("Player spawn on the landing trail, expressed as world X and Z.")]
        [SerializeField] private Vector2 arrival = new(0f, -41f);
        [Tooltip("Safe station position expressed as world X and Z.")]
        [SerializeField] private Vector2 refill = new(-5.5f, -36f);
        [Tooltip("Supply positions beside the lander and on the trail into Zone 1.")]
        [SerializeField] private SupplyPlacement[] placement =
        {
            new() { supply = Supply.Ammo, position = new Vector2(-1.5f, -43f) },
            new() { supply = Supply.Medkit, position = new Vector2(0.5f, -44f) },
            new() { supply = Supply.OxygenTank, position = new Vector2(2.5f, -42.5f) },
            new() { supply = Supply.Ammo, position = new Vector2(-15f, -15f) },
            new() { supply = Supply.Medkit, position = new Vector2(-24f, -3.5f) },
            new() { supply = Supply.OxygenTank, position = new Vector2(-22f, 4.5f) }
        };

        private readonly List<(SupplyPickup pickup, bool landingGear)> pickups = new();
        private readonly List<Material> materials = new();
        private GameManager game;
        private PlayerMotor player;
        private ShoulderCamera cameraRig;
        private OxygenSystem oxygen;
        private Inventory inventory;
        private WeaponController weapon;
        private RefillStation station;
        private Transform rifle;
        private SurvivalHud hud;
        private CombatHud combatHud;
        private ZoneManager zone;
        private float elapsed, beepIn;
        private int gearRemaining;
        private bool exiting, waitForFireRelease;

        public bool HasCompleteLayout()
        {
            foreach (Supply supply in Enum.GetValues(typeof(Supply)))
            {
                if (!Array.Exists(placement ?? Array.Empty<SupplyPlacement>(),
                    item => item.supply == supply && IsLandingGear(item.position))) return false;
                if (!Array.Exists(placement, item => item.supply == supply && !IsLandingGear(item.position))) return false;
            }
            return arrival != refill && Vector2.Distance(arrival, refill) < 14f;
        }

        public void Build(MarsWorld world, Camera view, UiKit ui, Shader lit, Shader unlit, Shader particles)
        {
            game = GameManager.Instance;
            var terrain = transform.Find("Mars Terrain").GetComponent<Terrain>();
            var spawn = OnTerrain(terrain, arrival);
            var root = new GameObject("Player") { layer = 2 }; // Ignore Raycast keeps local gameplay queries off the player.
            root.transform.SetParent(transform);
            root.transform.SetPositionAndRotation(spawn + Vector3.up * 0.1f, Quaternion.Euler(0f, 180f, 0f));
            var avatar = world.Soldier(spawn);
            avatar.name = "Player Suit";
            foreach (var collider in avatar.GetComponentsInChildren<Collider>())
            {
                collider.enabled = false;
                Destroy(collider);
            }
            foreach (var renderer in avatar.GetComponentsInChildren<Renderer>())
                if (!materials.Contains(renderer.sharedMaterial)) materials.Add(renderer.sharedMaterial);
            avatar.transform.SetParent(root.transform, false);
            avatar.transform.localPosition = Vector3.zero;
            avatar.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            SaveManager.Checkpoint checkpoint = null;
            if (game.CheckpointId != null && SaveManager.TryRead(out var saved) && saved.id == game.CheckpointId)
                checkpoint = saved;
            var health = new Health(checkpoint != null && checkpoint.health > 0f ? checkpoint.health : Health.Maximum);
            oxygen = new OxygenSystem(checkpoint?.oxygen ?? OxygenSystem.Maximum);
            inventory = new Inventory();
            player = root.AddComponent<PlayerMotor>();
            player.Initialize(avatar.transform, health);

            var alloy = MakeMaterial(lit, new Color(0.12f, 0.17f, 0.21f));
            var cyan = MakeMaterial(lit, new Color32(53, 224, 255, 255), 2.2f);
            var orange = MakeMaterial(lit, new Color32(232, 86, 42, 255), 2f);
            var white = MakeMaterial(lit, new Color(0.78f, 0.84f, 0.92f), 1.8f);
            var trace = MakeMaterial(unlit, new Color(2f, 1.35f, 0.52f));
            var spark = MakeMaterial(particles, Color.white);

            rifle = new GameObject("Rifle").transform;
            rifle.SetParent(root.transform, false);
            rifle.localPosition = new Vector3(0.28f, 1.28f, 0.22f);
            Part(rifle, "Receiver", PrimitiveType.Cube, new Vector3(0, 0, 0.15f), new Vector3(0.13f, 0.19f, 0.53f), alloy);
            Part(rifle, "Energy Cell", PrimitiveType.Cube, new Vector3(0, -0.08f, 0.14f), new Vector3(0.108f, 0.17f, 0.19f), cyan);
            Part(rifle, "Barrel", PrimitiveType.Cube, new Vector3(0, 0, 0.48f), new Vector3(0.075f, 0.085f, 0.32f), alloy);
            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(rifle, false);
            muzzle.localPosition = new Vector3(0, 0, 0.66f);

            station = BuildStation(OnTerrain(terrain, refill), alloy, cyan);
            foreach (var item in placement)
            {
                var pickup = new GameObject(item.supply.ToString()).transform;
                pickup.SetParent(transform);
                pickup.position = OnTerrain(terrain, item.position) + Vector3.up * 0.75f;
                Material light = item.supply == Supply.Ammo ? orange : item.supply == Supply.Medkit ? white : cyan;
                Part(pickup, "Case", item.supply == Supply.OxygenTank ? PrimitiveType.Capsule : PrimitiveType.Cube,
                    Vector3.zero, new Vector3(0.44f, 0.31f, 0.42f), alloy);
                Part(pickup, "Supply Beacon", PrimitiveType.Cube, new Vector3(0f, 0.09f, 0f),
                    new Vector3(0.47f, 0.065f, 0.45f), light);
                bool landingGear = IsLandingGear(item.position);
                if (landingGear) gearRemaining++;
                pickups.Add((new SupplyPickup(pickup, item.supply), landingGear));
            }

            Physics.SyncTransforms();
            view.name = "Player Follow Camera";
            cameraRig = new ShoulderCamera(view, player);
            weapon = new WeaponController(inventory, muzzle, trace, spark);
            weapon.Fired += cameraRig.Kick;
            combatHud = new CombatHud(ui, view);
            hud = new SurvivalHud(ui, health, oxygen, inventory, weapon, Resume,
                () => ExitTo("MainMenu"), () => ExitTo("Mars_Level1"));
            zone = GetComponent<ZoneManager>();
            if (zone != null)
            {
                zone.Build(terrain, player, combatHud, particles);
                zone.Counter.Cleared += () => hud.SetObjective("Zone 1 clear");
            }
            oxygen.DepletedFor += seconds => health.ApplyDamage(seconds * 5f);
            health.Died += () => game.SetState(GameState.GameOver);
            game.StateChanged += OnStateChanged;
            if (checkpoint == null)
                SaveManager.Write(new SaveManager.Checkpoint { id = "arrival" });
            game.SetState(GameState.Playing);
            OnStateChanged(game.State);
        }

        private void Update()
        {
            if (hud == null || exiting) return;
            var keys = Keyboard.current;
            if (keys?.escapeKey.wasPressedThisFrame == true)
            {
                if (game.State == GameState.Playing) game.SetState(GameState.Paused);
                else if (game.State == GameState.Paused && hud.SettingsOpen) hud.CloseSettings();
                else if (game.State == GameState.Paused) Resume();
                return;
            }
            if (game.State != GameState.Playing) return;

            float dt = Time.deltaTime;
            elapsed += dt;
            if (keys?.tabKey.wasPressedThisFrame == true) hud.ToggleInventory();
            if (keys?.qKey.wasPressedThisFrame == true) inventory.UseMedkit(player.Health);
            if (keys?.fKey.wasPressedThisFrame == true) inventory.UseTank(oxygen);

            var mouse = Mouse.current;
            bool aiming = mouse?.rightButton.isPressed == true;
            bool fire = mouse?.leftButton.isPressed == true;
            if (!fire) waitForFireRelease = false;
            cameraRig.Look(mouse?.delta.ReadValue() ?? Vector2.zero, dt);
            cameraRig.Place(aiming, dt);
            bool firing = fire && !waitForFireRelease;
            player.Tick(keys, cameraRig.Yaw, weapon.AimPoint(cameraRig.AimRay), aiming, firing, dt);
            cameraRig.Place(aiming, dt, correctAfterMovement: true);
            rifle.localPosition = new Vector3(0.28f, player.ViewHeight - 0.24f, 0.22f);
            rifle.localRotation = Quaternion.identity;
            if (aiming || firing)
            {
                var barrelDirection = weapon.AimPoint(cameraRig.AimRay) - rifle.position;
                if (Vector3.Dot(barrelDirection, player.transform.forward) > 0.1f)
                    rifle.rotation = Quaternion.LookRotation(barrelDirection);
            }
            if (zone != null) Physics.SyncTransforms();
            weapon.Tick(firing, keys?.rKey.wasPressedThisFrame == true, cameraRig.AimRay, dt);

            if (zone != null) zone.Tick(dt);
            if (game.State != GameState.Playing) return;

            bool refilling = station.Contains(player.transform.position);
            oxygen.Tick(dt, player.Speed > 0.12f, player.Sprinting, weapon.InCombat || (zone != null && zone.InCombat), refilling);
            if (game.State != GameState.Playing) return;
            UpdateSupplies(keys?.eKey.wasPressedThisFrame == true, refilling);
            if (oxygen.IsLow)
            {
                beepIn -= dt;
                if (beepIn <= 0f)
                {
                    AudioManager.Instance.Play("oxygen");
                    beepIn = 1.05f;
                }
            }
            else beepIn = 0f;
            hud.Tick(elapsed, dt, oxygen.IsLow);
        }

        private void LateUpdate()
        {
            if (combatHud != null && !exiting && game.State == GameState.Playing)
                combatHud.Tick(player.transform.position, Time.deltaTime);
        }

        private void UpdateSupplies(bool interact, bool refilling)
        {
            int nearest = -1;
            float distance = 2.5f * 2.5f;
            var eye = player.transform.position + Vector3.up * 1.15f;
            for (int i = 0; i < pickups.Count; i++)
            {
                var pickup = pickups[i].pickup;
                pickup.Animate(elapsed);
                float sqr = (pickup.Position - eye).sqrMagnitude;
                if (sqr >= distance || Physics.Linecast(eye, pickup.Position, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore)) continue;
                distance = sqr;
                nearest = i;
            }

            if (nearest >= 0 && interact)
            {
                var item = pickups[nearest];
                pickups.RemoveAt(nearest);
                item.pickup.Collect(inventory);
                if (item.landingGear && --gearRemaining == 0 && (zone == null || !zone.Counter.IsCleared))
                    hud.SetObjective("Explore Zone 1");
                nearest = -1;
            }
            hud.SetHint(nearest >= 0 ? $"[E] Collect {pickups[nearest].pickup.Label}" :
                refilling ? oxygen.Current < OxygenSystem.Maximum ? "Safe station  /  Refilling oxygen" : "Safe station  /  Oxygen full" : "");
        }

        private void Resume()
        {
            if (exiting) return;
            waitForFireRelease = true;
            game.SetState(GameState.Playing);
        }

        private void ExitTo(string scene)
        {
            if (exiting) return;
            exiting = true;
            if (scene == "Mars_Level1" && SaveManager.TryRead(out var save)) game.Load(scene, save.id);
            else game.Load(scene);
        }

        private void OnStateChanged(GameState state)
        {
            hud.SetState(state);
            combatHud.SetVisible(state == GameState.Playing);
            if (zone != null) zone.SetMovementAllowed(state == GameState.Playing);
            Cursor.lockState = state == GameState.Playing ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = state != GameState.Playing;
            if (state == GameState.GameOver) weapon.ClearEffects();
        }

        private void OnDestroy()
        {
            if (game != null) game.StateChanged -= OnStateChanged;
            if (hud != null)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            foreach (var material in materials) Destroy(material);
        }

        private bool IsLandingGear(Vector2 point) => (point - arrival).sqrMagnitude < 100f;

        private RefillStation BuildStation(Vector3 position, Material frame, Material glow)
        {
            var stationRoot = new GameObject("Safe Oxygen Station");
            stationRoot.transform.SetParent(transform);
            stationRoot.transform.position = position;
            Part(stationRoot.transform, "Pad", PrimitiveType.Cylinder, new Vector3(0, 0.05f, 0),
                new Vector3(3.6f, 0.07f, 3.6f), frame);
            Part(stationRoot.transform, "Refill Indicator", PrimitiveType.Cylinder, Vector3.up * 0.10f,
                new Vector3(2.9f, 0.012f, 2.9f), glow);
            foreach (float side in new[] { -1f, 1f })
            {
                Part(stationRoot.transform, "Pylon", PrimitiveType.Cube, new Vector3(side * 1.65f, 0.78f, 0f),
                    new Vector3(0.28f, 1.55f, 0.28f), frame);
                Part(stationRoot.transform, "Beacon", PrimitiveType.Cube, new Vector3(side * 1.65f, 1.44f, 0f),
                    new Vector3(0.31f, 0.23f, 0.31f), glow);
            }
            return stationRoot.AddComponent<RefillStation>();
        }

        private static Vector3 OnTerrain(Terrain terrain, Vector2 position)
        {
            var point = new Vector3(position.x, 0f, position.y);
            point.y = terrain.SampleHeight(point) + terrain.transform.position.y;
            return point;
        }

        private Material MakeMaterial(Shader shader, Color color, float emission = 0f)
        {
            var material = new Material(shader);
            material.SetColor("_BaseColor", color);
            if (emission > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emission);
            }
            materials.Add(material);
            return material;
        }

        private static Transform Part(Transform parent, string name, PrimitiveType shape, Vector3 offset, Vector3 size, Material material)
        {
            var item = GameObject.CreatePrimitive(shape);
            item.name = name;
            item.transform.SetParent(parent, false);
            item.transform.localPosition = offset;
            item.transform.localScale = size;
            item.GetComponent<Renderer>().sharedMaterial = material;
            var collider = item.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            return item.transform;
        }
    }
}
