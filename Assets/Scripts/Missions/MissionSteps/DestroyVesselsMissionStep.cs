using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    public class DestroyVesselsMissionStep : MissionStep
    {
        private enum ReinforcementTriggerKind
        {
            Timer,
            RemainingHostileHealthPercent
        }

        [System.Serializable]
        private class ShipSpawn
        {
            public GameObject vesselPrefab;
            public Vector3 localPosition;
            public Vector3 localEulerAngles;
        }

        [System.Serializable]
        private class FleetSpawn
        {
            public int faction = 1;
            public ShipSpawn[] ships = new ShipSpawn[0];
        }

        [System.Serializable]
        private class ReinforcementWave
        {
            public ReinforcementTriggerKind triggerKind;
            [Min(0f)] public float delaySeconds;
            [Range(0f, 100f)] public float remainingHostileHealthPercent = 50f;
            public FleetSpawn[] fleets = new FleetSpawn[0];
        }

        private class SpawnedVessel
        {
            public Vessel vessel;
            public Body body;
            public Damageable damageable;
            public VesselInformation info;
            public bool hostile;
        }

        private const float UnloadDelaySeconds = 180f;

        [SerializeField] private FleetSpawn[] initialFleets = new FleetSpawn[0];
        [SerializeField] private ReinforcementWave[] reinforcementWaves = new ReinforcementWave[0];

        private readonly List<SpawnedVessel> spawnedVessels = new List<SpawnedVessel>(16);
        private bool encounterSpawned;
        private bool introStarted;
        private float encounterSpawnTime;
        private float lastWaveSpawnTime;
        private float outsideUnloadTimer;
        private int nextWaveIndex;
        private bool warnedMissingDamageable;

        private void Update()
        {
            if (mission == null) { return; }
            if (PhysicsManager.Instance == null || PhysicsManager.mainBody == null || PhysicsManager.mainBody.rb == null) { return; }

            for (int i = spawnedVessels.Count - 1; i >= 0; i--)
            {
                var spawned = spawnedVessels[i];
                bool bodyTracked = spawned.body != null && PhysicsManager.bodies.Contains(spawned.body);
                bool active = spawned.vessel != null && spawned.vessel.gameObject.activeInHierarchy;
                bool alive = spawned.damageable == null || spawned.damageable.Health > 0;
                if (!bodyTracked || !active || !alive)
                {
                    spawnedVessels.RemoveAt(i);
                }
            }

            if (!encounterSpawned)
            {
                outsideUnloadTimer = 0f;
                if ((PhysicsManager.mainBody.rb.position - transform.position).sqrMagnitude <= mission.missionStartDistance * mission.missionStartDistance)
                {
                    encounterSpawned = true;
                    encounterSpawnTime = Time.time;
                    lastWaveSpawnTime = encounterSpawnTime;
                    nextWaveIndex = 0;
                    warnedMissingDamageable = false;
                    SpawnFleets(initialFleets);
                    if (!introStarted)
                    {
                        VesselInformation[] introVessels = new VesselInformation[spawnedVessels.Count];
                        int introCount = 0;
                        for (int i = 0; i < spawnedVessels.Count; i++)
                        {
                            if (spawnedVessels[i].hostile && spawnedVessels[i].info != null)
                            {
                                introVessels[introCount++] = spawnedVessels[i].info;
                            }
                        }

                        if (introCount > 0)
                        {
                            if (introCount != introVessels.Length)
                            {
                                System.Array.Resize(ref introVessels, introCount);
                            }

                            if (MissionManager.Instance != null)
                            {
                                introStarted = MissionManager.Instance.BeginDialogue(introVessels);
                            }
                        }
                    }
                }
                return;
            }

            float unloadDistance = Mathf.Max(mission.missionStartDistance, mission.missionUnloadDistance);
            if ((PhysicsManager.mainBody.rb.position - transform.position).sqrMagnitude > unloadDistance * unloadDistance)
            {
                outsideUnloadTimer += Time.deltaTime;
                if (outsideUnloadTimer >= UnloadDelaySeconds)
                {
                    DespawnEncounter();
                    return;
                }
            }
            else
            {
                outsideUnloadTimer = 0f;
            }

            bool hasActiveHostiles;
            while (nextWaveIndex < reinforcementWaves.Length)
            {
                ReinforcementWave wave = reinforcementWaves[nextWaveIndex];
                if (wave == null)
                {
                    nextWaveIndex++;
                    lastWaveSpawnTime = Time.time;
                    continue;
                }

                if (wave.triggerKind == ReinforcementTriggerKind.Timer)
                {
                    float startTime = nextWaveIndex == 0 ? encounterSpawnTime : lastWaveSpawnTime;
                    if (Time.time - startTime < Mathf.Max(0f, wave.delaySeconds))
                    {
                        break;
                    }
                }
                else
                {
                    float maxHealth = 0f;
                    float currentHealth = 0f;
                    hasActiveHostiles = false;
                    bool missingDamageable = false;

                    for (int i = 0; i < spawnedVessels.Count; i++)
                    {
                        var spawned = spawnedVessels[i];
                        if (!spawned.hostile) { continue; }

                        hasActiveHostiles = true;
                        if (spawned.damageable == null)
                        {
                            missingDamageable = true;
                            continue;
                        }

                        maxHealth += Mathf.Max(0, spawned.damageable.MaxHealth);
                        currentHealth += Mathf.Max(0, spawned.damageable.Health);
                    }

                    if (missingDamageable)
                    {
                        if (!warnedMissingDamageable)
                        {
                            Debug.LogWarning($"{name} has a health-based reinforcement but one or more hostile vessels are missing Damageable.");
                            warnedMissingDamageable = true;
                        }
                        break;
                    }

                    float remainingPercent = hasActiveHostiles && maxHealth > 0f ? (currentHealth / maxHealth) * 100f : 0f;
                    if (remainingPercent > Mathf.Clamp(wave.remainingHostileHealthPercent, 0f, 100f))
                    {
                        break;
                    }
                }

                SpawnFleets(wave.fleets);
                lastWaveSpawnTime = Time.time;
                nextWaveIndex++;
            }

            bool hasPendingHostileWaves = false;
            int playerFaction = PhysicsManager.mainBody.faction;
            for (int i = nextWaveIndex; i < reinforcementWaves.Length; i++)
            {
                ReinforcementWave wave = reinforcementWaves[i];
                if (wave == null || wave.fleets == null) { continue; }
                for (int j = 0; j < wave.fleets.Length; j++)
                {
                    FleetSpawn fleet = wave.fleets[j];
                    if (fleet != null && fleet.faction != 0 && fleet.faction != playerFaction)
                    {
                        hasPendingHostileWaves = true;
                        break;
                    }
                }
                if (hasPendingHostileWaves) { break; }
            }

            hasActiveHostiles = false;
            for (int i = 0; i < spawnedVessels.Count; i++)
            {
                if (spawnedVessels[i].hostile)
                {
                    hasActiveHostiles = true;
                    break;
                }
            }

            if (!hasPendingHostileWaves && !hasActiveHostiles)
            {
                DespawnEncounter();
                Finish();
            }
        }

        private void OnDestroy()
        {
            if (Application.isPlaying)
            {
                DespawnEncounter();
            }
        }

        private void SpawnFleets(FleetSpawn[] fleets)
        {
            if (fleets == null || PhysicsManager.mainBody == null || PhysicsManager.mainBody.rb == null) { return; }

            int playerFaction = PhysicsManager.mainBody.faction;
            Vector3 inheritedVelocity = PhysicsManager.mainBody.rb.velocity;
            float maxRangeSqr = PhysicsManager.physicsRange * PhysicsManager.physicsRange;

            for (int i = 0; i < fleets.Length; i++)
            {
                FleetSpawn fleet = fleets[i];
                if (fleet == null || fleet.ships == null) { continue; }

                for (int j = 0; j < fleet.ships.Length; j++)
                {
                    ShipSpawn ship = fleet.ships[j];
                    if (ship == null || ship.vesselPrefab == null) { continue; }

                    Vector3 position = transform.TransformPoint(ship.localPosition);
                    Quaternion rotation = transform.rotation * Quaternion.Euler(ship.localEulerAngles);
                    GameObject vesselObject = PoolManager.Allocate(null, ship.vesselPrefab, position, rotation, false);
                    if (vesselObject == null) { continue; }

                    Vessel vessel = vesselObject.GetComponent<Vessel>();
                    Body body = vesselObject.GetComponent<Body>();
                    if (vessel == null || body == null)
                    {
                        Debug.LogWarning($"{ship.vesselPrefab.name} is missing Vessel or Body and cannot be used by {name}.");
                        PoolManager.Deallocate(vesselObject);
                        continue;
                    }

                    vessel.control = false;
                    vessel.controlable = true;

                    body.faction = fleet.faction;
                    body.targetingCount = 0;
                    body.missilesTargetingCount = 0;
                    body.bodyData.position = (Vector3d)position;
                    body.bodyData.velocity = (Vector3d)inheritedVelocity;
                    body.bodyData.angularVelocity = Vector3.zero;
                    body.transform.SetPositionAndRotation(position, rotation);

                    if (body.rb == null)
                    {
                        body.rb = body.GetComponent<Rigidbody>();
                    }

                    if (PhysicsManager.Instance != null && !PhysicsManager.bodies.Contains(body))
                    {
                        PhysicsManager.Instance.AddBody(body);
                    }

                    if (body.rb != null)
                    {
                        body.rb.position = position;
                        body.rb.rotation = rotation;
                        body.rb.velocity = inheritedVelocity;
                        body.rb.angularVelocity = Vector3.zero;
                    }

                    Damageable damageable = vesselObject.GetComponent<Damageable>();
                    VesselInformation info = vesselObject.GetComponent<VesselInformation>();
                    if (damageable == null && fleet.faction != 0 && fleet.faction != playerFaction && !warnedMissingDamageable)
                    {
                        Debug.LogWarning($"{ship.vesselPrefab.name} spawned without Damageable. Health-based reinforcements expect hostile vessels to use normal damage.");
                        warnedMissingDamageable = true;
                    }
                    else if (damageable != null)
                    {
                        damageable.ResetHealth();
                    }

                    if ((position - PhysicsManager.mainBody.rb.position).sqrMagnitude > maxRangeSqr)
                    {
                        Debug.LogWarning($"{ship.vesselPrefab.name} spawned outside PhysicsManager.physicsRange and may not acquire targets immediately.");
                    }

                    spawnedVessels.Add(new SpawnedVessel
                    {
                        vessel = vessel,
                        body = body,
                        damageable = damageable,
                        info = info,
                        hostile = fleet.faction != 0 && fleet.faction != playerFaction
                    });
                }
            }
        }

        private void DespawnEncounter()
        {
            for (int i = spawnedVessels.Count - 1; i >= 0; i--)
            {
                SpawnedVessel spawned = spawnedVessels[i];
                if (spawned.body != null && PhysicsManager.Instance != null && PhysicsManager.bodies.Contains(spawned.body))
                {
                    PhysicsManager.Instance.RemoveBody(spawned.body);
                }

                if (spawned.vessel != null)
                {
                    PoolManager.Deallocate(spawned.vessel.gameObject);
                }
            }

            spawnedVessels.Clear();
            encounterSpawned = false;
            encounterSpawnTime = 0f;
            lastWaveSpawnTime = 0f;
            outsideUnloadTimer = 0f;
            nextWaveIndex = 0;
            warnedMissingDamageable = false;
            introStarted = false;
        }
    }
}
