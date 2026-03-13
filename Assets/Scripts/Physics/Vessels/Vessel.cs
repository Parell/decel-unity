using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace Decel
{
    public class Vessel : MonoBehaviour
    {
        public enum VesselStates { None, Idle, Engage, Retreat, Ram, Intercept, Standoff, RetreatToEngage, PassThroughHold, ObjectiveReturn }
        private enum WeaponKind { Unknown, Kinetic, Missile }

        public bool controlable = true;
        public bool control;
        public VesselStates state;

        [FormerlySerializedAs("weapons")]
        [SerializeField] private WeaponData[] weaponsData;
        [SerializeField] private WeaponData[] railgunWeaponsData;
        [SerializeField] private float effectiveRange = 1000f;
        [SerializeField] private float closingSpeed = 10f;
        [SerializeField] private int missileEvadeThreshold = 1;
        [SerializeField] private int missileAmmoEvadeThreshold = 3;
        [SerializeField] private int enemiesTargetingThreshold = 2;
        [SerializeField] private float evaluationInterval = 1f;

        [Header("AI Maneuver Tuning")]
        [SerializeField] private float commitRangeMultiplier = 0.9f;
        [SerializeField] private float retreatRangeMultiplier = 1.4f;
        [SerializeField] private float farEngageMultiplier = 1.8f;
        [SerializeField] private float offsetFractionOfRange = 0.15f;
        [SerializeField] private float offsetMin = 50f;
        [SerializeField] private float offsetMax = 3000f;
        [SerializeField] private float maneuverMinHoldTime = 1.5f;
        [SerializeField] private float commitScoreThreshold = 0.25f;
        [SerializeField] private float saturationWindowMin = 0.8f;
        [SerializeField] private float saturationWindowMax = 1.6f;

        [Header("Predictive Area Control")]
        [SerializeField] private float slowCraftCohesionRadius = 8000f;
        [SerializeField] private float shortHorizonSec = 4f;
        [SerializeField] private float longHorizonSec = 14f;

        [Header("Escort Cohesion")]
        [SerializeField] private float escortBandMin = 1200f;
        [SerializeField] private float escortBandMax = 9000f;
        [SerializeField] private float escortWeight = 0.8f;
        [SerializeField] private float commitSeparationFactor = 1.2f;

        [Header("Local Cooperation")]
        [SerializeField] private float engageCommitFraction = 0.45f;
        [SerializeField] private float engageStaggerPeriod = 1.2f;
        [SerializeField] private float engageStaggerWindow = 0.28f;
        [SerializeField] private float pdcAssistRange = 1800f;
        [SerializeField] private float pdcFireDelayThreshold = 0.2f;

        [Header("Pass-By Hold")]
        [SerializeField] private float lowAccelThreshold = 16f;
        [SerializeField] private float highClosureThreshold = 120f;
        [SerializeField] private float passTurnCostThreshold = 1.35f;
        [SerializeField] private float passHoldMinTime = 2.5f;
        [SerializeField] private float passHoldMaxTime = 6f;
        [SerializeField] private float passReacquireDot = -0.2f;

        [Header("Scoring")]
        [SerializeField] private float scoreTimeWeight = 0.30f;
        [SerializeField] private float scoreClosureWeight = 0.20f;
        [SerializeField] private float scoreVulnerabilityWeight = 0.20f;
        [SerializeField] private float scoreExposureWeight = 0.15f;
        [SerializeField] private float scoreThreatWeight = 0.10f;
        [SerializeField] private float scoreOverkillPenalty = 0.15f;
        [SerializeField] private float scoreDistancePenalty = 0.10f;
        [SerializeField] private float targetValueWeight = 0.35f;
        [SerializeField] private float scoreCraftPerformanceWeight = 0.18f;
        [SerializeField] private float scorePdcOverlapWeight = 0.14f;
        [SerializeField] private float scoreObjectivePenaltyWeight = 0.20f;

        [Header("Missile Doctrine")]
        [SerializeField] private float missileMinShotScore = 0.62f;
        [SerializeField] private int missileBurstSize = 1;
        [SerializeField] private float missileBurstCooldown = 0.75f;
        [SerializeField] private float missileStaggerStep = 0.15f;
        [SerializeField] private bool missileUseSatWindowOnly = true;

        [Header("Dynamic Envelope (Debug)")]
        [SerializeField] private float minUsableRange = 500f;
        [SerializeField] private float preferredRange = 1000f;
        [SerializeField] private float maxUsableRange = 2000f;

        [SerializeField] private VesselStates maneuver = VesselStates.Idle;
        [SerializeField] private Body targetBody;
        [HideInInspector] public Body body;

        private Mover mover;
        private Transform cameraTransform;
        private LocalCamera localCamera;
        private float nextEvaluationTime;
        private float maneuverHoldUntil;
        private float offsetSign = 1f;
        private float nextOffsetFlipTime;
        private float missilePhaseOffset;
        private float engagePhaseOffset;
        private float nextMissileBurstTime;
        private float passHoldUntil;
        private bool passHoldActive;
        private bool targetBodyCountedAsMissile;

        private float tapSpeed = 0.5f;
        public bool retrograde;
        private float lastTapTime;
        private bool isHolding;
        private float holdTimer;
        private float holdTime = 0.5f;
        private readonly List<Body> friendlies = new List<Body>(10);
        private readonly List<Body> enemies = new List<Body>(10);
        private readonly List<float> enabledWeaponRanges = new List<float>(16);

        private void Awake()
        {
            EnsureReferences();
            UpdateWeaponEnvelope();
            missilePhaseOffset = Mathf.Abs(GetInstanceID() % 7) * missileStaggerStep;
            engagePhaseOffset = Mathf.Abs(GetInstanceID() % 11) * 0.07f;
            nextMissileBurstTime = Time.time + missilePhaseOffset;
        }

        private void OnEnable()
        {
            EnsureReferences();
            UpdateWeaponEnvelope();
        }

        private void OnDisable() { CleanupTargetAssignments(); }
        private void OnDestroy() { CleanupTargetAssignments(); }

        // public void ConfigureObjectiveAnchor(Transform anchor, float radius, float hardRadius)
        // {
        //     objectiveAnchor = anchor;
        //     objectiveRadius = Mathf.Max(1f, radius);
        //     objectiveHardRadius = Mathf.Max(objectiveRadius, hardRadius);
        // }

        public void SetWeaponDisabled(int index, bool disabled)
        {
            if (index < 0) { return; }
            int standardCount = weaponsData != null ? weaponsData.Length : 0;
            WeaponData weapon = null;
            if (index < standardCount)
            {
                weapon = weaponsData[index];
            }
            else
            {
                int railgunIndex = index - standardCount;
                if (railgunWeaponsData == null || railgunIndex < 0 || railgunIndex >= railgunWeaponsData.Length) { return; }
                weapon = railgunWeaponsData[railgunIndex];
            }
            if (weapon == null) { return; }
            weapon.disabled = disabled;
            if (disabled) { SetWeaponTarget(weapon, null); }
            UpdateWeaponEnvelope();
        }

        public void SetWeaponDisabled(Gun gun, bool disabled)
        {
            if (gun == null) { return; }
            if (weaponsData != null)
            {
                for (int i = 0; i < weaponsData.Length; i++)
                {
                    var weapon = weaponsData[i];
                    if (weapon == null || weapon.gun != gun) { continue; }
                    weapon.disabled = disabled;
                    if (disabled) { SetWeaponTarget(weapon, null); }
                }
            }
            if (railgunWeaponsData != null)
            {
                for (int i = 0; i < railgunWeaponsData.Length; i++)
                {
                    var weapon = railgunWeaponsData[i];
                    if (weapon == null || weapon.gun != gun) { continue; }
                    weapon.disabled = disabled;
                    if (disabled) { SetWeaponTarget(weapon, null); }
                }
            }
            UpdateWeaponEnvelope();
        }

        public void SetAllWeaponsDisabled(bool disabled)
        {
            if (weaponsData != null)
            {
                for (int i = 0; i < weaponsData.Length; i++)
                {
                    var weapon = weaponsData[i];
                    if (weapon == null) { continue; }
                    weapon.disabled = disabled;
                    if (disabled) { SetWeaponTarget(weapon, null); }
                }
            }
            if (railgunWeaponsData != null)
            {
                for (int i = 0; i < railgunWeaponsData.Length; i++)
                {
                    var weapon = railgunWeaponsData[i];
                    if (weapon == null) { continue; }
                    weapon.disabled = disabled;
                    if (disabled) { SetWeaponTarget(weapon, null); }
                }
            }
            UpdateWeaponEnvelope();
        }

        private void Update()
        {
            if (!controlable) { return; }
            EnsureReferences();

            if (Time.time >= nextEvaluationTime)
            {
                nextEvaluationTime = Time.time + evaluationInterval + (Random.value * 0.1f);
                GatherContacts();
                UpdateWeaponEnvelope();
                if (body && body.type == BodyType.Missile) { MissileScoreEvaluation(); }
                else if (body && body.type == BodyType.Vessel && !control) { EvaluateLocalVesselTarget(); }
                WeaponScoreEvaluation();
            }

            UpdateWeaponAimingAndAutofire();
            if (control) { MovementInputs(); return; }
            if (!body || !mover) { return; }

            if (body.type == BodyType.Missile)
            {
                if (!IsValidEnemyTarget(targetBody))
                {
                    GatherContacts();
                    MissileScoreEvaluation();
                    if (!IsValidEnemyTarget(targetBody))
                    {
                        state = VesselStates.Idle;
                        mover.mainEngine = 0;
                        mover.translation = Vector3.zero;
                        return;
                    }
                }
                state = VesselStates.Ram;
                mover.Ram(targetBody);
                return;
            }

            if (body.type != BodyType.Vessel) { return; }
            if (!IsValidHullTarget(targetBody)) { AssignPrimaryTarget(null, false); }

            if (!targetBody)
            {
                maneuver = VesselStates.Idle;
                state = VesselStates.Idle;
                ApplyIdleAreaHold();
                TryFireMissileWeapons();
                return;
            }

            UpdateAIManeuver();
            ApplyAIManeuver();
            TryFireMissileWeapons();
        }

        private void EnsureReferences()
        {
            if (!cameraTransform && Camera.main)
            {
                cameraTransform = Camera.main.transform;
            }
            if (!localCamera && cameraTransform && cameraTransform.parent) { localCamera = cameraTransform.parent.GetComponent<LocalCamera>(); }
            if (!body) { body = GetComponent<Body>(); }
            if (!mover) { mover = GetComponent<Mover>(); }
        }

        private void GatherContacts()
        {
            friendlies.Clear(); enemies.Clear();
            if (!body || body.rb == null) { return; }
            float rangeSqr = PhysicsManager.physicsRange * PhysicsManager.physicsRange;
            foreach (var candidate in PhysicsManager.bodies)
            {
                if (!candidate || candidate == body || candidate.faction == 0) { continue; }
                if (candidate.type == BodyType.Celestial || candidate.type == BodyType.Bullet || candidate.type == BodyType.Temporary) { continue; }
                var rel = candidate.rb.position - body.rb.position;
                if (rel.sqrMagnitude > rangeSqr) { continue; }
                if (candidate.faction == body.faction) { friendlies.Add(candidate); } else { enemies.Add(candidate); }
            }
        }

        private void UpdateWeaponEnvelope()
        {
            enabledWeaponRanges.Clear();
            bool hasMissile = false;
            bool hasKinetic = false;
            if (weaponsData != null)
            {
                for (int i = 0; i < weaponsData.Length; i++)
                {
                    var weapon = weaponsData[i];
                    if (!IsWeaponUsable(weapon)) { continue; }
                    enabledWeaponRanges.Add(GetWeaponRange(weapon));
                    if (GetWeaponKind(weapon) == WeaponKind.Missile) { hasMissile = true; } else { hasKinetic = true; }
                }
            }
            if (railgunWeaponsData != null)
            {
                for (int i = 0; i < railgunWeaponsData.Length; i++)
                {
                    var weapon = railgunWeaponsData[i];
                    if (!IsWeaponUsable(weapon)) { continue; }
                    enabledWeaponRanges.Add(GetWeaponRange(weapon));
                    if (GetWeaponKind(weapon) == WeaponKind.Missile) { hasMissile = true; } else { hasKinetic = true; }
                }
            }
            if (enabledWeaponRanges.Count == 0)
            {
                minUsableRange = Mathf.Max(50f, effectiveRange * 0.5f);
                preferredRange = Mathf.Max(100f, effectiveRange);
                maxUsableRange = Mathf.Max(preferredRange, effectiveRange * 1.6f);
            }
            else
            {
                enabledWeaponRanges.Sort();
                minUsableRange = enabledWeaponRanges[0];
                maxUsableRange = enabledWeaponRanges[enabledWeaponRanges.Count - 1];
                preferredRange = enabledWeaponRanges[enabledWeaponRanges.Count / 2];
                if (hasMissile && !hasKinetic) { preferredRange *= 1.25f; }
                if (!hasMissile && maxUsableRange < Mathf.Max(100f, effectiveRange * 0.75f)) { preferredRange *= 0.85f; }
            }
            preferredRange = Mathf.Clamp(preferredRange, minUsableRange, maxUsableRange * 1.25f);
        }

        private void EvaluateLocalVesselTarget()
        {
            if (!body || body.type != BodyType.Vessel || body.faction == 0) { return; }
            Body best = null;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (!IsValidHullTarget(e)) { continue; }
                float s = ComputeTargetUtility(e, null);
                if (s > bestScore) { bestScore = s; best = e; }
            }
            if (best && bestScore > 0.05f) { AssignPrimaryTarget(best, false); }
            else { AssignPrimaryTarget(null, false); }
        }

        private void UpdateWeaponAimingAndAutofire()
        {
            if (body == null) { return; }
            if (weaponsData == null) { return; }
            for (int i = 0; i < weaponsData.Length; i++)
            {
                var weapon = weaponsData[i];
                if (!IsWeaponUsable(weapon) || !weapon.target) { continue; }
                if (!IsValidEnemyTarget(weapon.target) || !IsTargetWithinWeaponEnvelope(weapon, weapon.target, 1.1f)) { SetWeaponTarget(weapon, null); continue; }

                var gun = weapon.gun;
                Vector3 gunPos = gun.transform.position;
                Vector3 shooterVel = body.rb.GetPointVelocity(gunPos);
                Vector3 shooterAccel = body ? (Vector3)body.bodyData.acceleration : Vector3.zero;
                float maxLeadTime = GetWeaponRange(weapon) / Mathf.Max(1f, gun.muzzleVelocity);
                if (!TryComputeInterceptAimPoint(gunPos, shooterVel, shooterAccel, weapon.target, gun.muzzleVelocity, maxLeadTime, out var aim, out _, out _))
                {
                    aim = weapon.target.rb.position;
                }

                if (weapon.turret)
                {
                    weapon.turret.aimPosition = aim;
                    if (weapon.turret.isAimed && GetWeaponKind(weapon) != WeaponKind.Missile) { gun.FireSingleShot(); }
                }
                else if (GetWeaponKind(weapon) != WeaponKind.Missile)
                {
                    gun.FireSingleShot();
                }
            }
        }

        private void CleanupTargetAssignments()
        {
            AssignPrimaryTarget(null, false);
            if (weaponsData != null)
            {
                for (int i = 0; i < weaponsData.Length; i++) { SetWeaponTarget(weaponsData[i], null); }
            }
            if (railgunWeaponsData != null)
            {
                for (int i = 0; i < railgunWeaponsData.Length; i++) { SetWeaponTarget(railgunWeaponsData[i], null); }
            }
        }

        private void AssignPrimaryTarget(Body newTarget, bool countAsMissile)
        {
            bool shouldCount = countAsMissile && newTarget;
            if (targetBody == newTarget && targetBodyCountedAsMissile == shouldCount) { return; }
            if (targetBody && targetBodyCountedAsMissile) { targetBody.missilesTargetingCount = Mathf.Max(0, targetBody.missilesTargetingCount - 1); }
            targetBody = newTarget;
            targetBodyCountedAsMissile = shouldCount;
            if (targetBody && targetBodyCountedAsMissile) { targetBody.missilesTargetingCount++; }
        }

        private void SetWeaponTarget(WeaponData weapon, Body newTarget)
        {
            if (weapon == null || weapon.target == newTarget) { return; }
            if (weapon.target) { weapon.target.targetingCount = Mathf.Max(0, weapon.target.targetingCount - 1); }
            weapon.target = newTarget;
            if (weapon.target) { weapon.target.targetingCount++; }
        }

        private bool IsValidEnemyTarget(Body c)
        {
            if (!c || !body || !body.rb || !c.rb || c == body) { return false; }
            if (c.faction == 0 || c.faction == body.faction) { return false; }
            if (c.type == BodyType.Celestial || c.type == BodyType.Bullet || c.type == BodyType.Temporary) { return false; }
            var rel = c.rb.position - body.rb.position;
            return rel.sqrMagnitude <= PhysicsManager.physicsRange * PhysicsManager.physicsRange;
        }

        private bool IsValidHullTarget(Body c) { return IsValidEnemyTarget(c) && c.type == BodyType.Vessel; }

        private float ComputeTargetUtility(Body enemy, WeaponData ctx)
        {
            if (!IsValidEnemyTarget(enemy)) { return float.NegativeInfinity; }
            Vector3 relPos = enemy.rb.position - body.rb.position;
            Vector3 relVel = enemy.rb.velocity - body.rb.velocity;
            float distance = relPos.magnitude;
            float usableRange = ctx != null ? GetWeaponRange(ctx) : Mathf.Max(100f, preferredRange);
            float rangeNorm = distance / Mathf.Max(1f, usableRange);

            float timeToEngage;
            float horizon;
            if (ctx != null && ctx.gun != null)
            {
                float muzzle = Mathf.Max(1f, ctx.gun.muzzleVelocity);
                timeToEngage = distance / muzzle;
                horizon = Mathf.Max(1f, usableRange / muzzle);
            }
            else
            {
                float closeSpeed = Mathf.Max(1f, Mathf.Max(closingSpeed, mover ? mover.maxAcceleration : 0f));
                timeToEngage = distance / closeSpeed;
                horizon = 30f;
            }

            float timeScore = 1f - Mathf.Clamp01(timeToEngage / horizon);
            float closure = 0.5f;
            if (relVel.sqrMagnitude > 1e-6f && relPos.sqrMagnitude > 1e-6f)
            {
                float closeDot = -Vector3.Dot(relVel.normalized, relPos.normalized);
                closure = Mathf.Clamp01((closeDot + 1f) * 0.5f);
            }

            float vulnerability = 0.5f;
            if (enemy.TryGetComponent<Damageable>(out var enemyDamageable) && enemyDamageable.MaxHealth > 0)
            {
                vulnerability = 1f - Mathf.Clamp01(enemyDamageable.Health / (float)enemyDamageable.MaxHealth);
            }
            float exposure = Mathf.Clamp01((enemy.targetingCount * 0.25f) + (enemy.missilesTargetingCount * 0.35f));
            float threat = EstimateThreatValue(enemy);
            float overkill = Mathf.Clamp01(enemy.targetingCount / 3f);
            float distancePenalty = Mathf.Clamp01(Mathf.Max(0f, rangeNorm - 1f));

            float weighted = (scoreTimeWeight * timeScore) + (scoreClosureWeight * closure) + (scoreVulnerabilityWeight * vulnerability) + (scoreExposureWeight * exposure) + (scoreThreatWeight * threat);
            float norm = Mathf.Max(1e-3f, scoreTimeWeight + scoreClosureWeight + scoreVulnerabilityWeight + scoreExposureWeight + scoreThreatWeight);
            float kill = weighted / norm;
            kill -= scoreOverkillPenalty * overkill;
            kill -= scoreDistancePenalty * distancePenalty;
            if (ctx != null && GetWeaponKind(ctx) == WeaponKind.Missile && enemy.type == BodyType.Missile) { kill *= 0.2f; }
            if (ctx != null && !IsTargetWithinWeaponEnvelope(ctx, enemy, 1.1f)) { kill *= 0.15f; }
            kill = Mathf.Clamp01(kill);

            float targetValueHealth = 0.5f;
            if (enemy.TryGetComponent<Damageable>(out var targetDamageable) && targetDamageable.MaxHealth > 0) { targetValueHealth = Mathf.Clamp01(targetDamageable.MaxHealth / 200f); }
            float targetValueMass = Mathf.Clamp01((float)(enemy.bodyData.mass / 500f));
            float targetValue = Mathf.Clamp01((targetValueHealth * 0.5f) + (EstimateThreatValue(enemy) * 0.35f) + (targetValueMass * 0.15f));

            float accel = mover ? Mathf.Clamp01(mover.maxAcceleration / 40f) : 0.5f;
            float hp = 1f;
            if (TryGetComponent<Damageable>(out var selfDamageable) && selfDamageable.MaxHealth > 0) { hp = Mathf.Clamp01(selfDamageable.Health / (float)selfDamageable.MaxHealth); }
            float ammo;
            if (ctx != null && ctx.gun != null)
            {
                if (!ctx.gun.useAmmo) { ammo = 1f; }
                else { ammo = Mathf.Clamp01(ctx.gun.ammoCount / Mathf.Max(1f, ctx.gun.maxAmmo)); }
            }
            else if ((weaponsData == null || weaponsData.Length == 0) && (railgunWeaponsData == null || railgunWeaponsData.Length == 0))
            {
                ammo = 1f;
            }
            else
            {
                float ammoScore = 0f;
                int ammoCount = 0;
                if (weaponsData != null)
                {
                    for (int i = 0; i < weaponsData.Length; i++)
                    {
                        var weapon = weaponsData[i];
                        if (!IsWeaponUsable(weapon)) { continue; }
                        ammoScore += !weapon.gun.useAmmo ? 1f : Mathf.Clamp01(weapon.gun.ammoCount / Mathf.Max(1f, weapon.gun.maxAmmo));
                        ammoCount++;
                    }
                }
                if (railgunWeaponsData != null)
                {
                    for (int i = 0; i < railgunWeaponsData.Length; i++)
                    {
                        var weapon = railgunWeaponsData[i];
                        if (!IsWeaponUsable(weapon)) { continue; }
                        ammoScore += !weapon.gun.useAmmo ? 1f : Mathf.Clamp01(weapon.gun.ammoCount / Mathf.Max(1f, weapon.gun.maxAmmo));
                        ammoCount++;
                    }
                }
                ammo = ammoCount == 0 ? 0.4f : ammoScore / ammoCount;
            }
            float perf = Mathf.Clamp01((accel * 0.45f) + (hp * 0.35f) + (ammo * 0.20f));

            float pdc = 0f;
            if (ctx != null && IsPdcWeapon(ctx))
            {
                int pdcNearby = 0;
                for (int i = 0; i < friendlies.Count; i++)
                {
                    var ally = friendlies[i];
                    if (!ally || !ally.rb || !ally.TryGetComponent<Vessel>(out var vessel)) { continue; }
                    bool hasEnabledPdcWeapon = false;
                    if (vessel.weaponsData != null)
                    {
                        for (int j = 0; j < vessel.weaponsData.Length; j++)
                        {
                            var allyWeapon = vessel.weaponsData[j];
                            if (vessel.IsPdcWeapon(allyWeapon) && vessel.IsWeaponUsable(allyWeapon))
                            {
                                hasEnabledPdcWeapon = true;
                                break;
                            }
                        }
                    }
                    if (Vector3.Distance(ally.rb.position, body.rb.position) <= pdcAssistRange && hasEnabledPdcWeapon) { pdcNearby++; }
                }
                float overlap = Mathf.Clamp01(pdcNearby / 3f);
                float threatBonus = (enemy && enemy.type == BodyType.Missile && IsUrgentMissileThreat(enemy)) ? 0.35f : 0f;
                pdc = Mathf.Clamp01(overlap + threatBonus);
            }

            float objectivePenalty = 0f;
            float selfRisk = Mathf.Clamp01((body.targetingCount + (body.missilesTargetingCount * 1.5f)) / 6f) * 0.25f;
            return (kill * (1f + (targetValueWeight * targetValue))) + (scoreCraftPerformanceWeight * perf) + (scorePdcOverlapWeight * pdc) - (scoreObjectivePenaltyWeight * objectivePenalty) - selfRisk;
        }

        private float EstimateThreatValue(Body enemy)
        {
            if (enemy.type == BodyType.Missile) { return 0.55f; }
            if (!enemy.TryGetComponent<Vessel>(out var ev)) { return 0.2f; }
            int gunCount = 0;
            int missileCount = 0;
            if (ev.weaponsData != null)
            {
                for (int i = 0; i < ev.weaponsData.Length; i++)
                {
                    var weapon = ev.weaponsData[i];
                    if (weapon == null || weapon.gun == null || weapon.disabled) { continue; }
                    gunCount++;
                    if (ev.GetWeaponKind(weapon) == WeaponKind.Missile) { missileCount++; }
                }
            }
            if (ev.railgunWeaponsData != null)
            {
                for (int i = 0; i < ev.railgunWeaponsData.Length; i++)
                {
                    var weapon = ev.railgunWeaponsData[i];
                    if (weapon == null || weapon.gun == null || weapon.disabled) { continue; }
                    gunCount++;
                    if (ev.GetWeaponKind(weapon) == WeaponKind.Missile) { missileCount++; }
                }
            }
            return Mathf.Clamp01((gunCount * 0.15f) + (missileCount * 0.25f));
        }

        private bool IsWeaponUsable(WeaponData weapon) { return weapon != null && !weapon.disabled && weapon.gun != null; }

        private bool TryComputeInterceptAimPoint(Vector3 shooterPosition, Vector3 shooterVelocity, Vector3 shooterAcceleration, Body target, float projectileSpeed, float maxTime, out Vector3 aimPoint, out Vector3 aimDirection, out float interceptTime)
        {
            aimPoint = shooterPosition + transform.forward * 100f;
            aimDirection = transform.forward;
            interceptTime = 0f;
            if (!target || !target.rb || projectileSpeed <= 0f) { return false; }

            Vector3 targetPosition = target.rb.position;
            Vector3 relPos = targetPosition - shooterPosition;
            Vector3 relVel = target.rb.velocity - shooterVelocity;
            Vector3 relAccel = (target ? (Vector3)target.bodyData.acceleration : Vector3.zero) - shooterAcceleration;

            float timeCap = Mathf.Clamp(maxTime, 0.1f, 10f);
            if (!PhysicsManager.TrySolveProjectileInterceptTime(relPos, relVel, relAccel, projectileSpeed, timeCap, out interceptTime))
            {
                return false;
            }

            Vector3 predictedOffset = PhysicsManager.PredictPosition(relPos, relVel, relAccel, interceptTime * 1f);
            Debug.DrawLine(shooterPosition, shooterPosition + predictedOffset, Color.green);
            if (predictedOffset.sqrMagnitude < 1e-8f) { return false; }

            aimDirection = predictedOffset.normalized;
            Vector3 directDirection = relPos.sqrMagnitude > 1e-8f ? relPos.normalized : transform.forward;
            if (Vector3.Dot(aimDirection, directDirection) < 0f)
            {
                aimDirection = directDirection;
                predictedOffset = relPos;
                interceptTime = 0f;
            }

            aimPoint = shooterPosition + predictedOffset;
            return true;
        }

        private bool IsPdcWeapon(WeaponData w)
        {
            if (!IsWeaponUsable(w) || GetWeaponKind(w) == WeaponKind.Missile || w.turret == null) { return false; }
            float delay = Mathf.Max(0.01f, w.gun.fireDelay);
            float fireRateWeight = Mathf.Clamp01((pdcFireDelayThreshold - delay) / Mathf.Max(0.01f, pdcFireDelayThreshold));
            if (delay <= pdcFireDelayThreshold) { fireRateWeight = Mathf.Max(fireRateWeight, 0.4f); }
            return fireRateWeight > 0.1f;
        }

        private WeaponKind GetWeaponKind(WeaponData w)
        {
            if (w == null || w.gun == null) { return WeaponKind.Kinetic; }
            if (w.kind == WeaponKind.Unknown)
            {
                if (!w.gun || !w.gun.bulletPrefab) { w.kind = WeaponKind.Kinetic; }
                else
                {
                    Body pb = w.gun.bulletPrefab.GetComponent<Body>();
                    w.kind = (pb && pb.type == BodyType.Missile) ? WeaponKind.Missile : WeaponKind.Kinetic;
                }
            }
            return w.kind;
        }

        private float GetWeaponRange(WeaponData w)
        {
            if (!IsWeaponUsable(w)) { return Mathf.Max(100f, effectiveRange); }
            float muzzle = Mathf.Max(1f, w.gun.muzzleVelocity);
            float ttl = (w.gun.bulletPrefab != null) ? Mathf.Max(0f, w.gun.bulletPrefab.MaxFlightTime) : 0f;
            return ttl > 0f ? Mathf.Max(50f, ttl * muzzle) : Mathf.Max(100f, effectiveRange);
        }

        private bool IsTargetWithinWeaponEnvelope(WeaponData weapon, Body target, float rangeScale = 1f)
        {
            if (!body || !body.rb || !target || !target.rb) { return false; }
            float range = weapon != null ? GetWeaponRange(weapon) : Mathf.Max(100f, preferredRange);
            float scaled = Mathf.Max(10f, range * Mathf.Max(0.1f, rangeScale));
            return (target.rb.position - body.rb.position).sqrMagnitude <= scaled * scaled;
        }

        private void MissileScoreEvaluation()
        {
            if (enemies.Count == 0) { AssignPrimaryTarget(null, false); return; }
            Body best = null;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (!e || e.type != BodyType.Vessel || !IsValidEnemyTarget(e)) { continue; }
                float s = ComputeTargetUtility(e, null);
                if (s > bestScore) { bestScore = s; best = e; }
            }
            if (best) { AssignPrimaryTarget(best, true); }
            else { AssignPrimaryTarget(null, false); }
        }

        private bool IsUrgentMissileThreat(Body missile)
        {
            if (!missile || missile.type != BodyType.Missile || !missile.rb || !body || !body.rb) { return false; }
            if (Vector3.Distance(missile.rb.position, body.rb.position) <= pdcAssistRange) { return true; }
            for (int i = 0; i < friendlies.Count; i++)
            {
                var ally = friendlies[i];
                if (!ally || !ally.rb) { continue; }
                if (Vector3.Distance(missile.rb.position, ally.rb.position) <= pdcAssistRange) { return true; }
            }
            return false;
        }

        private void WeaponScoreEvaluation()
        {
            if ((weaponsData == null || weaponsData.Length == 0) || enemies.Count == 0 || !body) { return; }
            for (int w = 0; w < weaponsData.Length; w++)
            {
                var weapon = weaponsData[w];
                if (!IsWeaponUsable(weapon)) { if (weapon != null) { SetWeaponTarget(weapon, null); } continue; }

                Body bestTarget = null;
                float bestScore = float.NegativeInfinity;
                bool isPdc = IsPdcWeapon(weapon);

                if (isPdc)
                {
                    for (int i = 0; i < enemies.Count; i++)
                    {
                        var e = enemies[i];
                        if (!IsValidEnemyTarget(e) || e.type != BodyType.Missile || !IsUrgentMissileThreat(e) || !IsTargetWithinWeaponEnvelope(weapon, e, 1.2f)) { continue; }
                        float s = ComputeTargetUtility(e, weapon) + 0.25f;
                        if (s > bestScore) { bestScore = s; bestTarget = e; }
                    }
                }

                if (!bestTarget)
                {
                    for (int i = 0; i < enemies.Count; i++)
                    {
                        var e = enemies[i];
                        if (!IsValidEnemyTarget(e) || !IsTargetWithinWeaponEnvelope(weapon, e, 1.25f)) { continue; }
                        if (GetWeaponKind(weapon) == WeaponKind.Missile && e.type == BodyType.Missile) { continue; }
                        float s = ComputeTargetUtility(e, weapon);
                        if (isPdc && e.type == BodyType.Missile && IsUrgentMissileThreat(e)) { s += 0.15f; }
                        if (s > bestScore) { bestScore = s; bestTarget = e; }
                    }
                }

                float minScore = GetWeaponKind(weapon) == WeaponKind.Missile ? missileMinShotScore * 0.75f : 0.2f;
                if (bestTarget && bestScore >= minScore) { SetWeaponTarget(weapon, bestTarget); } else { SetWeaponTarget(weapon, null); }
            }
        }

        private void TryFireMissileWeapons()
        {
            if (control || !body || body.type != BodyType.Vessel || weaponsData == null || Time.time < nextMissileBurstTime) { return; }
            int burst = Mathf.Max(1, missileBurstSize);
            int fired = 0;
            for (int i = 0; i < weaponsData.Length; i++)
            {
                var w = weaponsData[i];
                if (!IsWeaponUsable(w) || !w.target || GetWeaponKind(w) != WeaponKind.Missile) { continue; }
                if (!IsValidEnemyTarget(w.target) || !IsTargetWithinWeaponEnvelope(w, w.target, 1.1f) || !w.gun.hasAmmo) { continue; }
                if (w.turret && !w.turret.isAimed) { continue; }
                if (missileUseSatWindowOnly)
                {
                    float d = Vector3.Distance(w.target.rb.position, body.rb.position);
                    float r = GetWeaponRange(w);
                    if (d < r * saturationWindowMin || d > r * saturationWindowMax) { continue; }
                }
                if (ComputeTargetUtility(w.target, w) < missileMinShotScore) { continue; }
                if (w.gun.FireSingleShot()) { fired++; if (fired >= burst) { break; } }
            }
            if (fired > 0) { nextMissileBurstTime = Time.time + missileBurstCooldown + missilePhaseOffset; }
        }

        private void TryFireManualMissileBurst()
        {
            if (!control || !body || body.type != BodyType.Vessel || Time.time < nextMissileBurstTime) { return; }

            int burst = Mathf.Max(1, missileBurstSize);
            int fired = 0;

            void TryFireFromLoadout(WeaponData[] loadout)
            {
                if (loadout == null || fired >= burst) { return; }
                for (int i = 0; i < loadout.Length; i++)
                {
                    if (fired >= burst) { return; }
                    var weapon = loadout[i];
                    if (!IsWeaponUsable(weapon) || GetWeaponKind(weapon) != WeaponKind.Missile || !weapon.gun.hasAmmo) { continue; }
                    if (weapon.gun.FireSingleShot()) { fired++; }
                }
            }

            TryFireFromLoadout(weaponsData);
            TryFireFromLoadout(railgunWeaponsData);

            if (fired > 0) { nextMissileBurstTime = Time.time + missileBurstCooldown + missilePhaseOffset; }
        }

        private void UpdateAIManeuver()
        {
            if (!targetBody || !body || !body.rb) { maneuver = VesselStates.Idle; return; }
            if (Time.time >= nextOffsetFlipTime)
            {
                nextOffsetFlipTime = Time.time + 3f + (Random.value * 3f);
                if (Random.value > 0.6f) { offsetSign *= -1f; }
            }

            float range = Vector3.Distance(targetBody.rb.position, body.rb.position);
            bool missileThreat = body.missilesTargetingCount >= missileEvadeThreshold;
            bool manyEnemiesTargeting = body.targetingCount >= enemiesTargetingThreshold;
            bool canSwitch = Time.time >= maneuverHoldUntil;

            if (passHoldActive)
            {
                bool shouldExitPassThroughHold = true;
                if (targetBody && body && body.rb && targetBody.rb)
                {
                    Vector3 relPos = targetBody.rb.position - body.rb.position;
                    Vector3 relVel = targetBody.rb.velocity - body.rb.velocity;
                    if (relVel.sqrMagnitude < 1e-6f) { shouldExitPassThroughHold = false; }
                    else if (Vector3.Dot(relPos.normalized, relVel.normalized) <= passReacquireDot) { shouldExitPassThroughHold = true; }
                    else { shouldExitPassThroughHold = relPos.magnitude > maxUsableRange * 1.8f; }
                }
                if (shouldExitPassThroughHold || Time.time >= passHoldUntil) { passHoldActive = false; }
                else { maneuver = VesselStates.PassThroughHold; return; }
            }

            bool shouldEnterPassThroughHold = false;
            if (targetBody && body && body.rb && targetBody.rb && mover)
            {
                Vector3 relPos = targetBody.rb.position - body.rb.position;
                if (relPos.sqrMagnitude >= 1f)
                {
                    Vector3 relVel = targetBody.rb.velocity - body.rb.velocity;
                    bool receding = Vector3.Dot(relPos, relVel) > 0f;
                    float closure = -Vector3.Dot(relPos.normalized, relVel);
                    if (receding && closure >= highClosureThreshold)
                    {
                        float accel = Mathf.Max(1f, mover.maxAcceleration);
                        if (accel <= lowAccelThreshold || closure >= highClosureThreshold * 1.6f)
                        {
                            Vector3 velDir = body.rb.velocity.sqrMagnitude > 1f ? body.rb.velocity.normalized : transform.forward;
                            float turnAngle = Vector3.Angle(velDir, -relPos.normalized);
                            float turnCost = (turnAngle / 120f) + (closure / (accel * 8f));
                            if (turnCost > passTurnCostThreshold)
                            {
                                passHoldUntil = Time.time + Mathf.Clamp(turnCost, passHoldMinTime, passHoldMaxTime);
                                shouldEnterPassThroughHold = true;
                            }
                        }
                    }
                }
            }
            if (shouldEnterPassThroughHold)
            {
                passHoldActive = true;
                maneuver = VesselStates.PassThroughHold;
                maneuverHoldUntil = Time.time + maneuverMinHoldTime;
                return;
            }

            float commitRange = Mathf.Max(100f, preferredRange * commitRangeMultiplier);
            float retreatRange = Mathf.Max(commitRange + 50f, preferredRange * retreatRangeMultiplier);
            float farRange = Mathf.Max(retreatRange + 50f, preferredRange * farEngageMultiplier);

            if (missileThreat || (manyEnemiesTargeting && range < preferredRange))
            {
                if (maneuver != VesselStates.RetreatToEngage && canSwitch) { maneuver = VesselStates.RetreatToEngage; maneuverHoldUntil = Time.time + maneuverMinHoldTime; }
                return;
            }

            float targetAccel = targetBody.bodyData.acceleration != Vector3d.zero ? (float)targetBody.bodyData.acceleration.magnitude : 0f;
            float selfAccel = Mathf.Max(mover.maxAcceleration, 1e-3f);
            float accelAdv = Mathf.Clamp((selfAccel - targetAccel) / selfAccel, -1f, 1f);

            bool slowCraftSeparationRiskHigh = false;
            if (body && body.rb && targetBody && targetBody.rb && TryGetSlowestFriendly(out var slowCraft) && slowCraft.rb)
            {
                float allowed = escortBandMax * Mathf.Max(1f, commitSeparationFactor);
                Vector3 toTarget = targetBody.rb.position - body.rb.position;
                if (toTarget.sqrMagnitude >= 1e-6f)
                {
                    float commitSpeed = Mathf.Max(body.rb.velocity.magnitude, Mathf.Max(20f, mover ? mover.maxAcceleration * 3f : 20f));
                    Vector3 commitVelocity = Vector3.Lerp(body.rb.velocity, toTarget.normalized * commitSpeed, 0.55f);
                    Vector3 selfFuture = body.rb.position + (commitVelocity * Mathf.Max(0f, longHorizonSec));
                    Vector3 slowFuture = slowCraft.rb.position + (slowCraft.rb.velocity * Mathf.Max(0.1f, longHorizonSec));
                    slowCraftSeparationRiskHigh = Vector3.Distance(selfFuture, slowFuture) > allowed;
                }
            }

            bool commitAllowed;
            if (slowCraftSeparationRiskHigh)
            {
                commitAllowed = false;
            }
            else
            {
                int nearby = 0;
                int committers = 0;
                float accelSum = mover ? mover.maxAcceleration : 1f;
                int accelCount = 1;

                for (int i = 0; i < friendlies.Count; i++)
                {
                    var allyBody = friendlies[i];
                    if (!allyBody || !allyBody.TryGetComponent<Vessel>(out var ally) || !ally.mover || ally.control) { continue; }
                    if (Vector3.Distance(allyBody.rb.position, body.rb.position) > pdcAssistRange * 2f) { continue; }
                    nearby++;
                    accelSum += ally.mover.maxAcceleration;
                    accelCount++;
                    if (ally.targetBody == targetBody && (ally.maneuver == VesselStates.Intercept || ally.maneuver == VesselStates.PassThroughHold)) { committers++; }
                }

                float avgAccel = accelSum / Mathf.Max(1, accelCount);
                float accelRatio = (mover ? mover.maxAcceleration : 1f) / Mathf.Max(1f, avgAccel);
                int maxCommit = Mathf.Clamp(Mathf.RoundToInt((nearby + 1) * engageCommitFraction), 1, 4);
                if (accelRatio < 0.85f) { maxCommit = Mathf.Max(1, maxCommit - 1); }
                if (range > preferredRange) { maxCommit = Mathf.Clamp(maxCommit + 1, 1, 5); }
                if (committers < maxCommit && accelAdv >= -0.25f)
                {
                    commitAllowed = true;
                }
                else
                {
                    float phase = Mathf.Repeat(Time.time + engagePhaseOffset, Mathf.Max(0.2f, engageStaggerPeriod));
                    commitAllowed = accelRatio > 1.1f && phase <= engageStaggerWindow;
                }
            }

            if (range >= farRange)
            {
                if (!canSwitch) { return; }
                maneuver = VesselStates.Intercept;
                maneuverHoldUntil = Time.time + maneuverMinHoldTime;
                return;
            }

            if (range <= commitRange)
            {
                if (!canSwitch) { return; }
                maneuver = VesselStates.Intercept;
                maneuverHoldUntil = Time.time + maneuverMinHoldTime;
                return;
            }

            if (range >= retreatRange && commitAllowed && accelAdv >= commitScoreThreshold)
            {
                if (maneuver != VesselStates.Intercept && canSwitch) { maneuver = VesselStates.Intercept; maneuverHoldUntil = Time.time + maneuverMinHoldTime; }
            }
        }

        private void ApplyAIManeuver()
        {
            if (!targetBody || !body || !body.rb) { return; }
            Vector3 r = targetBody.rb.position - body.rb.position;
            float range = r.magnitude;
            Vector3 line = range > 1e-3f ? (r / range) : transform.forward;
            float offsetMag = Mathf.Clamp(range * offsetFractionOfRange, offsetMin, offsetMax);
            Vector3 lateral = Vector3.Cross(line, transform.up).normalized * (offsetMag * offsetSign);

            switch (maneuver)
            {
                case VesselStates.Engage:
                case VesselStates.Intercept:
                case VesselStates.Standoff:
                    state = VesselStates.Intercept;
                    ApplyIntercept(line, lateral);
                    break;
                case VesselStates.Retreat:
                case VesselStates.RetreatToEngage:
                    state = VesselStates.RetreatToEngage;
                    ApplyRetreatToEngage(line);
                    break;
                case VesselStates.PassThroughHold:
                    state = VesselStates.Intercept;
                    ApplyPassThroughHold();
                    break;
                case VesselStates.ObjectiveReturn:
                    state = VesselStates.RetreatToEngage;
                    ApplyIdleAreaHold();
                    break;
                default: state = VesselStates.Idle; ApplyIdleAreaHold(); break;
            }
        }

        private void ApplyIntercept(Vector3 line, Vector3 lateral)
        {
            if (!targetBody || !targetBody.rb) { ApplyIdleAreaHold(); return; }
            float speed = Mathf.Max(body.rb.velocity.magnitude, Mathf.Max(35f, mover.maxAcceleration * 3.5f));
            float leadTime = Mathf.Clamp(Vector3.Distance(targetBody.rb.position, body.rb.position) / Mathf.Max(1f, speed), 0.1f, longHorizonSec);
            Vector3 desiredPoint = targetBody.rb.position + (targetBody.rb.velocity * leadTime) + lateral;
            Vector3 safeDir = desiredPoint - body.rb.position;
            safeDir = safeDir.sqrMagnitude > 1e-6f ? safeDir.normalized : line;
            Vector3 baseVelocity = (safeDir * speed) + (targetBody.rb.velocity * 0.25f);
            Vector3 desiredVelocity = ComposeTacticalVelocity(baseVelocity);
            mover.SteerTowardVelocity(desiredVelocity, safeDir, 0.95f);
        }

        private void ApplyRetreatToEngage(Vector3 line)
        {
            Vector3 dir = (-line + (ComputeThreatAvoidanceVector() * 0.6f));
            if (dir.sqrMagnitude < 1e-6f) { dir = -line; }
            dir.Normalize();
            float speed = Mathf.Max(body.rb.velocity.magnitude, Mathf.Max(30f, mover.maxAcceleration * 3f));
            Vector3 baseVelocity = dir * speed;
            Vector3 desiredVelocity = ComposeTacticalVelocity(baseVelocity);
            mover.SteerTowardVelocity(desiredVelocity, dir, 0.95f);
        }

        private void ApplyPassThroughHold()
        {
            Vector3 v = body.rb.velocity;
            if (v.sqrMagnitude < 1f) { v = transform.forward * Mathf.Max(20f, mover.maxAcceleration * 2f); }
            Vector3 baseVelocity = v + (ComputeThreatAvoidanceVector() * Mathf.Max(15f, mover.maxAcceleration * 1.5f));
            Vector3 desired = ComposeTacticalVelocity(baseVelocity);
            mover.SteerTowardVelocity(desired, v.normalized, 0.2f);
        }

        private void ApplyIdleAreaHold()
        {
            if (!body || !body.rb || !mover) { return; }
            Vector3 current = body.rb.velocity;
            if (current.sqrMagnitude < 25f) { current = transform.forward * Mathf.Max(10f, mover.maxAcceleration * 1.25f); }
            Vector3 desired = ComposeTacticalVelocity(current);
            Vector3 face = targetBody && targetBody.rb
                ? (targetBody.rb.position - body.rb.position).normalized
                : (desired.sqrMagnitude > 1e-6f ? desired.normalized : transform.forward);
            mover.SteerTowardVelocity(desired, face, 0.2f);
        }

        private Vector3 ComposeTacticalVelocity(Vector3 baseVelocity)
        {
            if (!body || !body.rb) { return baseVelocity; }
            Vector3 composed = baseVelocity;
            if (TryGetSlowestFriendly(out var slowCraft) && slowCraft.rb)
            {
                float maxBand = escortBandMax;
                float minBand = escortBandMin;
                Vector3 toSlow = slowCraft.rb.position - body.rb.position;
                float distance = toSlow.magnitude;
                Vector3 selfFuture = body.rb.position + (body.rb.velocity * Mathf.Max(0f, longHorizonSec));
                Vector3 slowFuture = slowCraft.rb.position + (slowCraft.rb.velocity * Mathf.Max(0.1f, longHorizonSec));
                float futureSeparation = Vector3.Distance(selfFuture, slowFuture);

                Vector3 correction = Vector3.zero;
                if (futureSeparation > maxBand && toSlow.sqrMagnitude > 1e-6f)
                {
                    float overflow = Mathf.Max(0f, futureSeparation - maxBand);
                    correction += toSlow.normalized * (overflow / Mathf.Max(1f, longHorizonSec));
                    correction += (slowCraft.rb.velocity - body.rb.velocity) * 0.35f;
                }
                else if (distance < minBand && toSlow.sqrMagnitude > 1e-6f)
                {
                    float crowd = Mathf.Max(0f, minBand - distance);
                    correction -= toSlow.normalized * (crowd / Mathf.Max(1f, shortHorizonSec));
                }

                composed += correction * escortWeight;
            }

            float maxAllowedSpeed = Mathf.Max(80f, Mathf.Max(body.rb.velocity.magnitude * 1.6f, mover ? mover.maxAcceleration * 8f : 80f));
            float mag = composed.magnitude;
            if (mag > maxAllowedSpeed && mag > 1e-3f) { composed = composed * (maxAllowedSpeed / mag); }
            return composed;
        }

        private bool TryGetSlowestFriendly(out Body slowCraft)
        {
            slowCraft = null;
            if (!body || !body.rb) { return false; }

            float bestAccel = float.PositiveInfinity;
            float bestDistance = float.PositiveInfinity;
            float maxDist = Mathf.Max(250f, slowCraftCohesionRadius);
            for (int i = 0; i < friendlies.Count; i++)
            {
                var allyBody = friendlies[i];
                if (!allyBody || !allyBody.rb || !allyBody.TryGetComponent<Vessel>(out var ally) || !ally.mover || ally.control) { continue; }
                float distance = Vector3.Distance(allyBody.rb.position, body.rb.position);
                if (distance > maxDist) { continue; }
                float accel = Mathf.Max(0.01f, ally.mover.maxAcceleration);
                bool betterAccel = accel < (bestAccel - 0.01f);
                bool tieBreakNearest = Mathf.Abs(accel - bestAccel) <= 0.01f && distance < bestDistance;
                if (!betterAccel && !tieBreakNearest) { continue; }
                bestAccel = accel;
                bestDistance = distance;
                slowCraft = allyBody;
            }

            return slowCraft != null;
        }

        private Vector3 ComputeThreatAvoidanceVector()
        {
            if (!body || !body.rb) { return Vector3.zero; }
            Vector3 danger = Vector3.zero;
            int count = 0;
            foreach (var c in PhysicsManager.bodies)
            {
                if (!c || !c.rb || c == body || c.type == BodyType.Bullet || c.type == BodyType.Temporary || c.type == BodyType.Celestial) { continue; }
                Vector3 rel = c.rb.worldCenterOfMass - body.rb.worldCenterOfMass;
                float relMag = Mathf.Max(rel.magnitude, 1f);
                float w = 0f;
                if (c.type == BodyType.Missile) { w = 1.5f; }
                else if (c.type == BodyType.Vessel) { w = 1f; }
                if (w <= 0f) { continue; }
                if (c.faction == body.faction) { w *= -0.6f; }
                danger += rel.normalized * (w / relMag);
                count++;
            }
            return count == 0 ? Vector3.zero : (-danger / count).normalized;
        }

        private void MovementInputs()
        {
            if (!mover) { return; }
            if (Input.GetKey(KeyCode.Mouse1))
            {
                Quaternion mouseLookRotation = transform.rotation;
                Transform steeringTransform = null;
                if (localCamera) { steeringTransform = localCamera.transform; }
                else if (cameraTransform) { steeringTransform = cameraTransform; }
                else
                {
                    EnsureReferences();
                    if (localCamera) { steeringTransform = localCamera.transform; }
                    else if (cameraTransform) { steeringTransform = cameraTransform; }
                }
                if (steeringTransform)
                {
                    Vector3 forward = retrograde ? -steeringTransform.forward : steeringTransform.forward;
                    if (forward.sqrMagnitude >= 1e-8f)
                    {
                        mouseLookRotation = Quaternion.LookRotation(forward, steeringTransform.up);
                        mover.targetRotation = mouseLookRotation;
                        if (PhysicsManager.timeScaleIndex != 1) { PhysicsManager.timeScaleIndex = 1; PhysicsManager.timeScale = PhysicsManager.timeScales[1]; }
                    }
                }
            }

            if (Input.GetKeyDown(KeyCode.Space)) { TryFireManualMissileBurst(); }

            if (Input.GetKeyDown(KeyCode.LeftShift) && !isHolding) { mover.mainEngine = (mover.mainEngine == 1) ? 0 : 1; }
            if (Input.GetKey(KeyCode.LeftShift)) { holdTimer += Time.deltaTime; if (holdTimer >= holdTime && !isHolding) { isHolding = true; mover.mainEngine = 2; } }
            if (Input.GetKeyUp(KeyCode.LeftShift) && isHolding) { holdTimer = 0f; isHolding = false; mover.mainEngine = 0; }

            bool w = Input.GetKey(KeyCode.W);
            bool s = Input.GetKey(KeyCode.S);
            if (w) { mover.translation.z = 1; if (Input.GetKeyDown(KeyCode.W)) { if ((Time.time - lastTapTime) < tapSpeed) { retrograde = false; } lastTapTime = Time.time; } }
            if (s) { mover.translation.z = -1; if (Input.GetKeyDown(KeyCode.S)) { if ((Time.time - lastTapTime) < tapSpeed) { retrograde = true; } lastTapTime = Time.time; } }
            if ((!w && !s) || (w && s)) { mover.translation.z = 0; }

            bool d = Input.GetKey(KeyCode.D);
            bool a = Input.GetKey(KeyCode.A);
            mover.translation.x = d == a ? 0 : (d ? 1 : -1);

            bool r = Input.GetKey(KeyCode.R);
            bool f = Input.GetKey(KeyCode.F);
            mover.translation.y = r == f ? 0 : (r ? 1 : -1);
        }

        [System.Serializable]
        private class WeaponData
        {
            public Body target = null;
            public Gun gun = null;
            public Turret turret = null;
            public bool disabled;
            [System.NonSerialized] public WeaponKind kind = WeaponKind.Unknown;
        }
    }
}
