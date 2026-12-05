using System;
using System.Collections.Generic;
using SecondEarth.AI;
using SecondEarth.Combat;
using SecondEarth.Core;
using SecondEarth.Missions;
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
        // Keeps the original pickup order stable for checkpoint restoration.
        private struct SupplyPlacement
        {
            [Header("Supply placement")]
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

        private readonly List<(SupplyPickup pickup, bool landingGear, int index)> pickups = new();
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
        private ZoneOneTerritory territory;
        private MissionManager missions;
        private RadioManager radio;
        private RefillStation outpostStation;
        private Camera missionView;
        private ParticleSystem pickupBurst, captureBurst;
        private readonly HashSet<int> capturedZones = new();
        private readonly HashSet<int> collectedSupplies = new();
        private int restoredDefeated;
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
            SaveManager.Checkpoint checkpoint = null;
            if (game.CheckpointId != null && SaveManager.TryRead(out var saved) && saved.id == game.CheckpointId)
                checkpoint = saved;
            if (checkpoint != null)
            {
                capturedZones.UnionWith(checkpoint.capturedZones ?? Array.Empty<int>());
                collectedSupplies.UnionWith(checkpoint.collectedSupplies ?? Array.Empty<int>());
                elapsed = checkpoint.missionSeconds;
                restoredDefeated = checkpoint.enemiesDefeated;
            }

            var alloy = MakeMaterial(lit, new Color(0.12f, 0.17f, 0.21f));
            var cyan = MakeMaterial(lit, new Color32(53, 224, 255, 255), 2.2f);
            zone = GetComponent<ZoneManager>();
            bool restored = capturedZones.Contains(SaveManager.ZoneOne);
            territory = new ZoneOneTerritory(transform, terrain, zone, lit, unlit, MakeMaterial, position =>
            {
                outpostStation = BuildStation(position, alloy, cyan);
                return outpostStation.transform;
            }, restored);
            var spawn = checkpoint?.id == SaveManager.OutpostA ? territory.OutpostPosition : OnTerrain(terrain, arrival);
            missionView = view;
            world.DressLanding(terrain, territory.OutpostPosition);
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

            var health = new Health(checkpoint?.health ?? Health.Maximum);
            oxygen = new OxygenSystem(checkpoint?.oxygen ?? OxygenSystem.Maximum);
            inventory = new Inventory(checkpoint?.reserve ?? 90, checkpoint?.medkits ?? 0, checkpoint?.tanks ?? 0);
            player = root.AddComponent<PlayerMotor>();
            player.Initialize(avatar.transform, health);
            gameObject.AddComponent<MarsAtmosphere>().Initialize(world, view, terrain, player.transform);

            var pickupBurst = world.ParticleCloud("Pickup Burst", spawn, Vector3.one * 0.32f, 0,
                new Color32(53, 224, 255, 220));
            var pickupMain = pickupBurst.main;
            pickupMain.startLifetime = 0.45f;
            pickupMain.startSpeed = 2.9f;
            this.pickupBurst = pickupBurst;
            captureBurst = world.ParticleCloud("Capture Burst", territory.TowerPosition + Vector3.up * 4.8f,
                new Vector3(2f, 0.5f, 2f), 0, new Color32(61, 255, 138, 215));
            var captureMain = captureBurst.main;
            captureMain.startLifetime = 1.25f;
            captureMain.startSpeed = 4.4f;
            captureMain.useUnscaledTime = true;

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
            for (int i = 0; i < placement.Length; i++)
            {
                var item = placement[i];
                if (collectedSupplies.Contains(i)) continue;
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
                pickups.Add((new SupplyPickup(pickup, item.supply), landingGear, i));
            }

            Physics.SyncTransforms();
            view.name = "Player Follow Camera";
            cameraRig = new ShoulderCamera(view, player);
            weapon = new WeaponController(inventory, muzzle, trace, spark, checkpoint?.magazine ?? WeaponController.Capacity);
            weapon.Fired += cameraRig.Kick;
            combatHud = new CombatHud(ui, view);
            hud = new SurvivalHud(ui, health, oxygen, inventory, weapon, Resume,
                () => ExitTo("MainMenu"), () => ExitTo("Mars_Level1"), Resume);
            missions = new MissionManager(restored);
            radio = new RadioManager(hud);
            missions.Changed += OnObjectiveChanged;
            if (zone != null)
                zone.Counter.Cleared += OnEnemiesCleared;
            // Build the existing encounter roster only when M0 opens the Zone 1 gate.
            missions.Changed += _ =>
            {
                if (missions.Current != MissionManager.Step.Fight) return;
                territory.UnlockArrival();
                territory.Capture.Unlock();
                Physics.SyncTransforms();
                if (zone != null) zone.Build(terrain, player, combatHud, particles);
            };
            oxygen.DepletedFor += seconds => health.ApplyDamage(seconds * 5f);
            health.Died += () =>
            {
                territory.Capture.Interrupt();
                game.SetState(GameState.GameOver);
            };
            game.StateChanged += OnStateChanged;
            if (checkpoint == null) WriteCheckpoint(SaveManager.Arrival);
            OnObjectiveChanged("");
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

            var position = player.transform.position;
            bool landingRefill = station.Contains(position);
            bool refilling = landingRefill || outpostStation.Contains(position);
            float beforeRefill = oxygen.Current;
            bool inCombat = weapon.InCombat || (zone != null && zone.InCombat);
            float towerDistance = Vector3.Distance(position, territory.TowerPosition);
            AudioManager.Instance.SetEnvironment(inCombat, refilling, 1f - Mathf.InverseLerp(4f, 26f, towerDistance));
            oxygen.Tick(dt, player.Speed > 0.12f, player.Sprinting, inCombat, refilling);
            if (game.State != GameState.Playing) return;
            bool interact = keys?.eKey.wasPressedThisFrame == true;
            var capture = territory.Capture;
            bool inCaptureRadius = capture.Contains(position);
            bool towerInteraction = inCaptureRadius && (capture.State is CaptureState.Ready or CaptureState.Capturing);
            UpdateSupplies(interact && !towerInteraction, refilling);
            missions.ObserveArrival(gearRemaining, player.Speed > 0.12f, aiming,
                landingRefill && (oxygen.Current > beforeRefill || oxygen.Current >= OxygenSystem.Maximum));
            if (inCaptureRadius)
            {
                missions.ReachTower();
                if (capture.State != CaptureState.Captured)
                    hud.SetHint(capture.State switch
                    {
                        CaptureState.Locked => "Complete Arrival to unlock Zone 1",
                        CaptureState.Hostile => $"Tower locked  /  Enemies remaining: {zone?.Counter.Alive ?? 0}",
                        CaptureState.Ready => "[E] Activate tower",
                        _ => "Stay inside the capture radius"
                    });
            }
            if (missions.Current == MissionManager.Step.Capture && capture.Tick(position, interact, dt))
            {
                SecureZone();
                return;
            }
            if (capture.State == CaptureState.Captured && territory.Checkpoint.Entered(position))
            {
                WriteCheckpoint(SaveManager.OutpostA);
                hud.Notify("Outpost A checkpoint saved");
            }
            hud.SetCapture(capture.State, capture.Progress);
            radio.Tick(dt);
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
            hud.Tick(elapsed, dt, oxygen.IsLow, player.Speed, aiming);
        }

        private void LateUpdate()
        {
            if (combatHud == null || exiting || game.State != GameState.Playing) return;
            var position = player.transform.position;
            combatHud.Tick(position, Time.deltaTime);
            hud.SetMarker(missionView, position, CurrentTarget(position));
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
                pickupBurst.transform.position = item.pickup.Position;
                pickupBurst.Emit(22);
                item.pickup.Collect(inventory);
                collectedSupplies.Add(item.index);
                if (item.landingGear) gearRemaining--;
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
            var checkpoint = scene == "Mars_Level1" && SaveManager.TryRead(out var save) ? save.id : null;
            exiting = game.TryLoad(scene, checkpoint);
        }

        private void OnStateChanged(GameState state)
        {
            hud.SetState(state);
            combatHud.SetVisible(state == GameState.Playing);
            if (zone != null) zone.SetMovementAllowed(state == GameState.Playing);
            Cursor.lockState = state == GameState.Playing ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = state != GameState.Playing;
            if (state is GameState.GameOver or GameState.MissionComplete) weapon.ClearEffects();
        }

        private void OnDestroy()
        {
            if (game != null) game.StateChanged -= OnStateChanged;
            if (AudioManager.Instance != null) AudioManager.Instance.SetEnvironment(false, false, 0f);
            if (zone != null) zone.Counter.Cleared -= OnEnemiesCleared;
            if (hud != null)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            foreach (var material in materials) Destroy(material);
        }

        private void OnObjectiveChanged(string completed)
        {
            hud.SetObjective(missions.Objective, completed);
            radio.Speak(missions.Briefing);
        }

        private void OnEnemiesCleared()
        {
            territory.Capture.ClearHostiles();
            missions.EnemiesCleared();
        }

        private Vector3? CurrentTarget(Vector3 position)
        {
            switch (missions.Current)
            {
                case MissionManager.Step.Gear:
                    Vector3? nearest = null;
                    float distance = float.PositiveInfinity;
                    foreach (var item in pickups)
                    {
                        if (!item.landingGear) continue;
                        float sqrDistance = (item.pickup.Position - position).sqrMagnitude;
                        if (sqrDistance >= distance) continue;
                        distance = sqrDistance;
                        nearest = item.pickup.Position;
                    }
                    return nearest;
                case MissionManager.Step.Move:
                case MissionManager.Step.Aim:
                    return null;
                case MissionManager.Step.Refill:
                    return station.transform.position;
                case MissionManager.Step.Fight:
                    return zone != null ? zone.EncounterTarget(position) : territory.TowerPosition;
                case MissionManager.Step.Outpost:
                    return territory.OutpostPosition;
                default:
                    return territory.TowerPosition;
            }
        }

        private int Defeated => restoredDefeated + (zone?.Counter.Defeated ?? 0);

        private void SecureZone()
        {
            if (!capturedZones.Add(SaveManager.ZoneOne)) return;
            if (zone != null) zone.RemoveTestEnemies();
            territory.SetSecured(true);
            captureBurst.Emit(115);
            missions.CaptureZone();
            AudioManager.Instance.Play("tower");
            WriteCheckpoint(SaveManager.OutpostA);
            hud.SetVictory(elapsed, Defeated);
            game.SetState(GameState.MissionComplete);
        }

        private void WriteCheckpoint(string id)
        {
            var zones = new int[capturedZones.Count];
            capturedZones.CopyTo(zones);
            var supplies = new int[collectedSupplies.Count];
            collectedSupplies.CopyTo(supplies);
            SaveManager.Write(new SaveManager.Checkpoint
            {
                id = id,
                health = player.Health.Current,
                oxygen = oxygen.Current,
                magazine = weapon.Magazine,
                reserve = inventory.Reserve,
                medkits = inventory.Medkits,
                tanks = inventory.Tanks,
                capturedZones = zones,
                collectedSupplies = supplies,
                missionSeconds = elapsed,
                enemiesDefeated = Defeated
            });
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
