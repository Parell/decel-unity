using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace Decel
{
    public class Vessel : MonoBehaviour
    {
        public enum VesselStates { Idle, Intercept, RetreatToEngage }
        public enum WeaponKind { Kinetic, Missile }

        public bool controlable = true;
        public bool control;

        [FormerlySerializedAs("weapons")]
        [SerializeField] private WeaponData[] weaponsData;
        [SerializeField] private WeaponData[] railgunWeaponsData;
        [SerializeField] private float effectiveRange = 1000f;
        [SerializeField] private float closingSpeed = 10f;
        [SerializeField] private int missileEvadeThreshold = 1;
        [SerializeField] private int enemiesTargetingThreshold = 2;
        [SerializeField] private float evaluationInterval = 1f;

        [Header("AI Maneuver Tuning")]
        [SerializeField] private float commitRangeMultiplier = 0.9f;
        [SerializeField] private float retreatRangeMultiplier = 1.4f;
        [SerializeField] private float farEngageMultiplier = 1.8f;
        [SerializeField] private float maneuverMinHoldTime = 1.5f;
        [SerializeField] private float commitScoreThreshold = 0.25f;

        [Header("Scoring")]
        [SerializeField] private float scoreTimeWeight = 0.30f;
        [SerializeField] private float scoreClosureWeight = 0.20f;
        [SerializeField] private float scoreVulnerabilityWeight = 0.20f;
        [SerializeField] private float scoreExposureWeight = 0.15f;
        [SerializeField] private float scoreOverkillPenalty = 0.15f;
        [SerializeField] private float scoreDistancePenalty = 0.10f;
        [SerializeField] private float targetValueWeight = 0.35f;
        [SerializeField] private float scoreCraftPerformanceWeight = 0.18f;

        [Header("Missile Doctrine")]
        [SerializeField] private float missileMinShotScore = 0.62f;

        [SerializeField] private VesselStates maneuver = VesselStates.Idle;
        [SerializeField] private Body targetBody;
        [HideInInspector] public Body body;

        private Mover mover;
        private Transform cameraTransform;
        private LocalCamera localCamera;
        private float nextEvaluationTime;
        private float maneuverHoldUntil;
        private float nextOffsetFlipTime;
        private bool targetBodyCountedAsMissile;

        private float tapSpeed = 0.5f;
        public bool retrograde;
        private float lastTapTime;
        private bool isHolding;
        private float holdTimer;
        private float holdTime = 0.5f;
        private Vector3 interceptTangent = Vector3.up;
        private float offsetSign;
        private readonly List<Body> enemies = new List<Body>(10);

        private void Awake()
        {
            if (!cameraTransform && Camera.main)
            {
                cameraTransform = Camera.main.transform;
            }
            if (!localCamera && cameraTransform && cameraTransform.parent) { localCamera = cameraTransform.parent.GetComponent<LocalCamera>(); }
            if (!body) { body = GetComponent<Body>(); }
            if (!mover) { mover = GetComponent<Mover>(); }
        }

        private void Update()
        {
            if (!controlable) { return; }

            if (Time.time >= nextEvaluationTime)
            {
                nextEvaluationTime = Time.time + evaluationInterval + (Random.value * 0.1f);
                GatherContacts();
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
                        mover.mainEngine = 0;
                        mover.translation = Vector3.zero;
                        return;
                    }
                }
                maneuver = VesselStates.Idle;
                mover.Intercept(targetBody, Vector3.zero);
                return;
            }

            if (body.type != BodyType.Vessel) { return; }
            if (!IsValidVesselTarget(targetBody)) { AssignPrimaryTarget(null, false); }

            if (!targetBody)
            {
                maneuver = VesselStates.Idle;
                ApplyIdle();
                TryFireMissileWeapons();
                return;
            }

            UpdateAIManeuver();
            ApplyAIManeuver();
            TryFireMissileWeapons();
        }

        private void GatherContacts()
        {
            enemies.Clear();
            if (!body || body.rb == null) { return; }
            float rangeSqr = PhysicsManager.physicsRange * PhysicsManager.physicsRange;
            foreach (var candidate in PhysicsManager.bodies)
            {
                if (!candidate || candidate == body || candidate.faction == 0) { continue; }
                if (candidate.type == BodyType.Celestial || candidate.type == BodyType.Bullet || candidate.type == BodyType.Temporary) { continue; }
                var rel = candidate.rb.position - body.rb.position;
                if (rel.sqrMagnitude > rangeSqr) { continue; }
                if (candidate.faction != body.faction) { enemies.Add(candidate); }
            }
        }

        private void EvaluateLocalVesselTarget()
        {
            if (!body || body.type != BodyType.Vessel || body.faction == 0) { return; }
            Body best = null;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (!IsValidVesselTarget(e)) { continue; }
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
                float maxLeadTime = weapon.range / Mathf.Max(1f, gun.muzzleVelocity);
                Vector3 aim = weapon.target.rb.position;
                if (gun.muzzleVelocity > 0f)
                {
                    Vector3 relPos = weapon.target.rb.position - gunPos;
                    Vector3 relVel = weapon.target.rb.velocity - shooterVel;
                    Vector3 relAccel = (Vector3)weapon.target.bodyData.acceleration - shooterAccel;
                    float interceptTime;
                    float timeCap = Mathf.Clamp(maxLeadTime, 0.1f, 10f);
                    if (PhysicsManager.NumericalTimeToCollision(relPos, relVel, relAccel, gun.muzzleVelocity, timeCap, out interceptTime))
                    {
                        Vector3 predictedOffset = PhysicsManager.PredictPosition(relPos, relVel, relAccel, interceptTime);
                        if (predictedOffset.sqrMagnitude >= 1e-8f)
                        {
                            Vector3 aimDirection = predictedOffset.normalized;
                            Vector3 directDirection = relPos.sqrMagnitude > 1e-8f ? relPos.normalized : transform.forward;
                            if (Vector3.Dot(aimDirection, directDirection) < 0f)
                            {
                                predictedOffset = relPos;
                            }

                            aim = gunPos + predictedOffset;
                        }
                    }
                }

                if (weapon.turret)
                {
                    weapon.turret.aimPosition = aim;
                    if (weapon.turret.isAimed && weapon.kind != WeaponKind.Missile) { gun.FireSingleShot(); }
                }
                else if (weapon.kind != WeaponKind.Missile)
                {
                    gun.FireSingleShot();
                }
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

        private bool IsValidVesselTarget(Body c) { return IsValidEnemyTarget(c) && c.type == BodyType.Vessel; }

        private float ComputeTargetUtility(Body enemy, WeaponData ctx)
        {
            if (!IsValidEnemyTarget(enemy)) { return float.NegativeInfinity; }
            Vector3 relPos = enemy.rb.position - body.rb.position;
            Vector3 relVel = enemy.rb.velocity - body.rb.velocity;
            float distance = relPos.magnitude;
            float usableRange = ctx != null ? ctx.range : effectiveRange;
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
            //float threat = EstimateThreatValue(enemy);
            float overkill = Mathf.Clamp01(enemy.targetingCount / 3f);
            float distancePenalty = Mathf.Clamp01(Mathf.Max(0f, rangeNorm - 1f));

            float weighted = (scoreTimeWeight * timeScore) + (scoreClosureWeight * closure) + (scoreVulnerabilityWeight * vulnerability) + (scoreExposureWeight * exposure);
            float norm = Mathf.Max(1e-3f, scoreTimeWeight + scoreClosureWeight + scoreVulnerabilityWeight + scoreExposureWeight);
            float kill = weighted / norm;
            kill -= scoreOverkillPenalty * overkill;
            kill -= scoreDistancePenalty * distancePenalty;
            if (ctx != null && ctx.kind == WeaponKind.Missile && enemy.type == BodyType.Missile) { kill *= 0.2f; }
            if (ctx != null && !IsTargetWithinWeaponEnvelope(ctx, enemy, 1.1f)) { kill *= 0.15f; }
            kill = Mathf.Clamp01(kill);

            float targetValueHealth = 0.5f;
            if (enemy.TryGetComponent<Damageable>(out var targetDamageable) && targetDamageable.MaxHealth > 0) { targetValueHealth = Mathf.Clamp01(targetDamageable.MaxHealth / 200f); }
            float targetValueMass = Mathf.Clamp01((float)(enemy.bodyData.mass / 500f));
            float targetValue = Mathf.Clamp01((targetValueHealth * 0.5f) + (targetValueMass * 0.15f));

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

            float weaponRoleBonus = 0f;
            if (ctx != null && IsPdcWeapon(ctx) && enemy && enemy.type == BodyType.Missile)
            {
                weaponRoleBonus = 0.05f;
            }

            float selfRisk = Mathf.Clamp01((body.targetingCount + (body.missilesTargetingCount * 1.5f)) / 6f) * 0.25f;
            return (kill * (1f + (targetValueWeight * targetValue))) + (scoreCraftPerformanceWeight * perf) + weaponRoleBonus - selfRisk;
        }

        private bool IsWeaponUsable(WeaponData weapon) { return weapon != null && !weapon.disabled && weapon.gun != null; }

        private bool IsPdcWeapon(WeaponData w)
        {
            const float pdcDelayThreshold = 0.2f;
            if (!IsWeaponUsable(w) || w.kind == WeaponKind.Missile || w.turret == null) { return false; }
            float delay = Mathf.Max(0.01f, w.gun.fireDelay);
            float fireRateWeight = Mathf.Clamp01((pdcDelayThreshold - delay) / Mathf.Max(0.01f, pdcDelayThreshold));
            if (delay <= pdcDelayThreshold) { fireRateWeight = Mathf.Max(fireRateWeight, 0.4f); }
            return fireRateWeight > 0.1f;
        }

        private bool IsTargetWithinWeaponEnvelope(WeaponData weapon, Body target, float rangeScale = 1f)
        {
            if (!body || !body.rb || !target || !target.rb) { return false; }
            float range = weapon != null ? weapon.range : effectiveRange;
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
                        if (!IsValidEnemyTarget(e) || e.type != BodyType.Missile || !IsTargetWithinWeaponEnvelope(weapon, e, 1.2f)) { continue; }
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
                        if (weapon.kind == WeaponKind.Missile && e.type == BodyType.Missile) { continue; }
                        float s = ComputeTargetUtility(e, weapon);
                        if (isPdc && e.type == BodyType.Missile) { s += 0.15f; }
                        if (s > bestScore) { bestScore = s; bestTarget = e; }
                    }
                }

                float minScore = weapon.kind == WeaponKind.Missile ? missileMinShotScore * 0.75f : 0.2f;
                if (bestTarget && bestScore >= minScore) { SetWeaponTarget(weapon, bestTarget); } else { SetWeaponTarget(weapon, null); }
            }
        }

        private void TryFireMissileWeapons()
        {
            if (!body || body.type != BodyType.Vessel || weaponsData == null) { return; }
            int fired = 0;
            for (int i = 0; i < weaponsData.Length; i++)
            {
                var w = weaponsData[i];
                if (!IsWeaponUsable(w) || !w.target || w.kind != WeaponKind.Missile) { continue; }
                if (!IsValidEnemyTarget(w.target) || !IsTargetWithinWeaponEnvelope(w, w.target, 1.1f) || !w.gun.hasAmmo) { continue; }
                if (w.turret && !w.turret.isAimed) { continue; }
                if (ComputeTargetUtility(w.target, w) < missileMinShotScore) { continue; }
                if (w.gun.FireSingleShot()) { fired++; if (fired >= 1) { break; } }
            }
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
            float preferredRange = effectiveRange;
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

            if (range >= farRange)
            {
                if (!canSwitch) { return; }
                bool enteringIntercept = maneuver != VesselStates.Intercept;
                maneuver = VesselStates.Intercept;
                maneuverHoldUntil = Time.time + maneuverMinHoldTime;
                if (enteringIntercept) { SelectInterceptTangent(); }
                return;
            }

            if (range <= commitRange)
            {
                if (!canSwitch) { return; }
                bool enteringIntercept = maneuver != VesselStates.Intercept;
                maneuver = VesselStates.Intercept;
                maneuverHoldUntil = Time.time + maneuverMinHoldTime;
                if (enteringIntercept) { SelectInterceptTangent(); }
                return;
            }
        }

        private void ApplyAIManeuver()
        {
            if (!targetBody || !body || !body.rb) { return; }
            Vector3 r = targetBody.rb.position - body.rb.position;
            Vector3 line = r.sqrMagnitude > 1e-6f ? r.normalized : transform.forward;

            switch (maneuver)
            {
                case VesselStates.Intercept:
                    ApplyIntercept();
                    break;
                case VesselStates.RetreatToEngage:
                    ApplyRetreatToEngage(line);
                    break;
                default:
                    ApplyIdle();
                    break;
            }
        }

        private void ApplyIntercept()
        {
            if (!targetBody || !targetBody.rb || !body || !body.rb || !mover) { ApplyIdle(); return; }

            Vector3 selfPosition = body.rb.position;
            Vector3 targetPosition = targetBody.rb.position;
            Vector3 line = targetPosition - selfPosition;
            Vector3 radial = line.sqrMagnitude > 1e-6f ? line.normalized : transform.forward;

            // Pass by the target on the effective range shell instead of driving into the center.
            Vector3 tangent = Vector3.Cross(radial, interceptTangent);
            if (tangent.sqrMagnitude < 0.1f)
            {
                SelectInterceptTangent();
            }

            tangent = tangent.sqrMagnitude > 1e-6f ? tangent.normalized : transform.right;

            float passRadius = Mathf.Max(1f, effectiveRange);
            Vector3 passPoint = targetPosition + (tangent * passRadius);
            Vector3 toPassPoint = passPoint - selfPosition;
            Vector3 desiredFacing = toPassPoint.sqrMagnitude > 1e-6f ? toPassPoint.normalized : radial;
            Debug.DrawLine(transform.position, toPassPoint, Color.white);

            float speed = closingSpeed;
            Vector3 desiredVelocity = desiredFacing * speed;
            mover.SteerTowardVelocity(desiredVelocity, desiredFacing, 0.95f);
        }

        private void SelectInterceptTangent()
        {
            switch (Random.Range(0, 4))
            {
                case 0:
                    interceptTangent = Vector3.up;
                    break;
                case 1:
                    interceptTangent = Vector3.down;
                    break;
                case 2:
                    interceptTangent = Vector3.right;
                    break;
                default:
                    interceptTangent = Vector3.left;
                    break;
            }
        }

        private void ApplyRetreatToEngage(Vector3 line)
        {
            if (!body || !body.rb || !mover) { ApplyIdle(); return; }

            Vector3 away = -line;
            Vector3 velocity = body.rb.velocity;
            Vector3 dir = away;

            if (velocity.sqrMagnitude > 1e-6f)
            {
                // Peel off along the component that is tangent to the current velocity so we do not scrub speed.
                float awayDot = Vector3.Dot(velocity, away);
                Vector3 tangent = Vector3.ProjectOnPlane(away, velocity);
                if (tangent.sqrMagnitude > 1e-6f) { dir = tangent.normalized; }
                else if (awayDot > 0f) { dir = away; }
                else
                {
                    Vector3 lateral = Vector3.Cross(velocity.normalized, transform.up);
                    if (lateral.sqrMagnitude < 1e-6f) { lateral = Vector3.Cross(velocity.normalized, transform.right); }
                    if (lateral.sqrMagnitude > 1e-6f) { dir = (lateral.normalized + (away * 0.25f)).normalized; }
                }

                Vector3 avoidance = Vector3.ProjectOnPlane(ComputeThreatAvoidanceVector(), velocity);
                if (avoidance.sqrMagnitude > 1e-6f)
                {
                    dir = (dir + (avoidance.normalized * 0.35f)).normalized;
                }
            }
            else
            {
                Vector3 avoidance = ComputeThreatAvoidanceVector();
                if (avoidance.sqrMagnitude > 1e-6f)
                {
                    dir = (dir + (avoidance * 0.35f)).normalized;
                }
                else
                {
                    dir.Normalize();
                }
            }

            float speed = Mathf.Max(1f, Mathf.Max(closingSpeed, Mathf.Max(mover.maxAcceleration * 3f, velocity.magnitude)));
            Vector3 desiredVelocity = dir * speed;
            mover.SteerTowardVelocity(desiredVelocity, dir, 0.95f);
        }

        private void ApplyIdle()
        {
            if (!body || !body.rb || !mover) { return; }
            Vector3 current = body.rb.velocity;
            float speed = Mathf.Max(1f, Mathf.Max(closingSpeed, mover.maxAcceleration * 1.25f));
            if (current.sqrMagnitude < 25f) { current = transform.forward * speed; }
            Vector3 desired = Vector3.ClampMagnitude(current, speed);
            Vector3 face = targetBody && targetBody.rb
                ? (targetBody.rb.position - body.rb.position).normalized
                : (desired.sqrMagnitude > 1e-6f ? desired.normalized : transform.forward);
            mover.SteerTowardVelocity(desired, face, 0.2f);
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
                Transform steeringTransform = localCamera ? localCamera.transform : cameraTransform;
                if (steeringTransform)
                {
                    Vector3 forward = retrograde ? -steeringTransform.forward : steeringTransform.forward;
                    if (forward.sqrMagnitude >= 1e-8f)
                    {
                        mover.targetRotation = Quaternion.LookRotation(forward, steeringTransform.up);
                        if (PhysicsManager.timeScaleIndex != 1) { PhysicsManager.timeScaleIndex = 1; PhysicsManager.timeScale = PhysicsManager.timeScales[1]; }
                    }
                }
            }

            if (Input.GetKeyDown(KeyCode.Space)) { TryFireMissileWeapons(); }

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
            public WeaponKind kind = WeaponKind.Kinetic;
            public float range = 1000f;
        }
    }
}
