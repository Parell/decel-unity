using System;
using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    [DefaultExecutionOrder(-10)]
    public class Vessel : MonoBehaviour, PoolManager.IPoolable
    {
        public enum WeaponKind { Kinetic, Missile }
        public enum AIState { Idle = 0, Intercept = 2, Retreat = 3 }
        private enum AvoidPhase { None, Active, Coast }

        public bool controlable = true;
        public bool control;
        public AIState aIState = AIState.Intercept;

        [SerializeField] private WeaponData[] weaponsData;
        [SerializeField] private WeaponData[] railgunWeaponsData;
        [SerializeField] private float effectiveRange = 1000f;
        [SerializeField] private float closingSpeed = 10f;
        [SerializeField] private float evaluationInterval = 0.2f;
        [SerializeField, Min(0f)] private float maxAltitude;
        [SerializeField, Min(0f)] private float safetyMargin = 50f;

        [Header("Scoring")]
        [SerializeField] private float timeWeight = 0.25f;
        [SerializeField] private float distanceWeight = 0.15f;
        [SerializeField] private float closureWeight = 0.15f;
        [SerializeField] private float overkillWeight = 0.15f;
        [SerializeField] private float exposureWeight = 0.10f;
        [SerializeField] private float massWeight = 0.10f;
        [SerializeField] private float accelerationWeight = 0.10f;

        [Header("Missile Doctrine")]
        [SerializeField] private float missileMinShotScore = 0.62f;
        [SerializeField, Range(0f, 1f)] private float targetSwitchMargin = 0.12f;

        [HideInInspector] public Body body;
        private Mover mover;
        private Body targetBody;
        private bool targetBodyCountedAsMissile;
        private readonly List<Body> targets = new List<Body>(10);
        public bool retrograde;

        private LocalCamera localCamera;
        private double nextEvaluationTime;
        private float tapSpeed = 0.5f;
        private float lastTapTime;
        private bool isHolding;
        private float holdTimer;
        private float holdTime = 0.5f;

        private void Awake()
        {
            if (!localCamera && Camera.main && Camera.main.transform.parent)
            {
                localCamera = Camera.main.transform.parent.GetComponent<LocalCamera>();
            }

            if (!body) { body = GetComponent<Body>(); }
            if (!mover) { mover = GetComponent<Mover>(); }
        }

        private void Update()
        {
            if (!controlable || MissionManager.IsPlaying) { return; }
            if (control) { MovementInputs(); }
        }

        private void FixedUpdate()
        {
            if (!controlable || MissionManager.IsPlaying || PhysicsManager.Instance == null) { return; }

            FindTargets();

            if (!control)
            {
                if (body.type == BodyType.Missile)
                {
                    if (!targetBody) { FindBestTarget(); }
                    MissileIntercept();
                }
                else
                {
                    FindBestTarget();
                    UpdateAIState();
                    if (aIState == AIState.Retreat) { Retreat(); }
                    else { Intercept(); }
                    Avoid();
                }
            }

            if (PhysicsManager.currentTime > nextEvaluationTime)
            {
                nextEvaluationTime = PhysicsManager.currentTime + evaluationInterval;
                FindBestWeaponsTarget();
                UpdateWeapons();
                if (!control) { TryFireMissileWeapons(true); }
            }
        }

        private void FindTargets()
        {
            targets.Clear();
            foreach (Body candidate in PhysicsManager.bodies)
            {
                if (candidate
                && candidate.isActiveAndEnabled
                && candidate != body
                && IsTargetValid(candidate)
                && candidate.faction != body.faction
                && candidate.type != BodyType.Celestial
                && candidate.type != BodyType.Bullet
                && candidate.type != BodyType.Temporary
                && (candidate.rb.position - body.rb.position).sqrMagnitude
                < (PhysicsManager.physicsRange * PhysicsManager.physicsRange)) { targets.Add(candidate); }
            }
        }

        private void FindBestTarget()
        {
            if (targets.Count == 0) { AssignTarget(this, null, false); return; }

            Body bestTarget = null;
            float bestScore = float.NegativeInfinity;

            for (int i = 0; i < targets.Count; i++)
            {
                Body target = targets[i];
                float score = ComputeTargetScore(this, target, null);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestTarget = target;
                }
            }

            Body currentTarget = targetBody;
            if (currentTarget == null)
            {
                if (bestTarget != null)
                {
                    AssignTarget(this, bestTarget, false);
                }
            }
            else if (bestTarget != currentTarget)
            {
                float currentScore = ComputeTargetScore(this, currentTarget, null);
                if (bestScore > currentScore + targetSwitchMargin)
                {
                    AssignTarget(this, bestTarget, false);
                }
            }
        }

        private void FindBestWeaponsTarget()
        {
            if (weaponsData == null || weaponsData.Length == 0 || !body) { return; }

            for (int w = 0; w < weaponsData.Length; w++)
            {
                WeaponData weapon = weaponsData[w];
                if (weapon == null || weapon.disabled || weapon.gun == null)
                {
                    SetWeaponTarget(weapon, null);
                    continue;
                }

                Body currentTarget = weapon.target;

                if (currentTarget != null)
                {
                    if (!IsTargetValid(currentTarget)
                        || !InRange(body, currentTarget, weapon))
                    {
                        currentTarget = null;
                    }
                }

                float currentScore = currentTarget != null ? ComputeTargetScore(this, currentTarget, weapon) : float.MinValue;
                Body bestTarget = currentTarget;
                float bestScore = currentScore;

                for (int i = 0; i < targets.Count; i++)
                {
                    Body target = targets[i];

                    if (!IsTargetValid(target)) { continue; }
                    if (!InRange(body, target, weapon)) { continue; }

                    float score = ComputeTargetScore(this, target, weapon);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestTarget = target;
                    }
                }

                if (bestTarget != weapon.target)
                {
                    if (currentTarget != null && bestScore < currentScore + targetSwitchMargin) { continue; }
                    SetWeaponTarget(weapon, bestTarget);
                }
            }
        }

        private void UpdateWeapons()
        {
            if (body == null || weaponsData == null) { return; }
            for (int i = 0; i < weaponsData.Length; i++)
            {
                var weapon = weaponsData[i];
                if (weapon == null || weapon.disabled || weapon.gun == null) { continue; }
                if (!IsTargetValid(weapon.target))
                {
                    SetWeaponTarget(weapon, null);
                    continue;
                }
                if (!InRange(body, weapon.target, weapon))
                {
                    SetWeaponTarget(weapon, null);
                    continue;
                }

                var gun = weapon.gun;
                Vector3 gunPosition = gun.transform.position;
                Vector3 gunVelocity = body.rb.GetPointVelocity(gunPosition);
                Vector3 gunAcceleration = (Vector3)body.bodyData.acceleration;
                float maxLeadTime = weapon.range / gun.muzzleVelocity;
                Vector3 aim = weapon.target.rb.position;
                if (gun.muzzleVelocity > 0f)
                {
                    Vector3 relativePosition = weapon.target.rb.position - gunPosition;
                    Vector3 relativeVelocity = weapon.target.rb.velocity - gunVelocity;
                    Vector3 relativeAcceleration = (Vector3)weapon.target.bodyData.acceleration - gunAcceleration;
                    float interceptTime;
                    if (PhysicsManager.NumericalTimeToCollision(relativePosition, relativeVelocity, relativeAcceleration, gun.muzzleVelocity, maxLeadTime, out interceptTime))
                    {
                        Vector3 predictedOffset = PhysicsManager.PredictPosition(relativePosition, relativeVelocity, relativeAcceleration, interceptTime);
                        if (predictedOffset.sqrMagnitude >= 1e-8f)
                        {
                            Vector3 aimDirection = predictedOffset.normalized;
                            Vector3 directDirection = relativePosition.sqrMagnitude > 1e-8f ? relativePosition.normalized : transform.forward;
                            if (Vector3.Dot(aimDirection, directDirection) < 0f)
                            {
                                predictedOffset = relativePosition;
                            }

                            aim = gunPosition + predictedOffset;
                        }
                    }
                }

                if (weapon.turret)
                {
                    weapon.turret.aimPosition = aim;
                    if (weapon.turret.isAimed && weapon.kind == WeaponKind.Kinetic) { gun.FireSingleShot(); }
                }
                else if (weapon.kind == WeaponKind.Kinetic)
                {
                    gun.FireSingleShot();
                }
            }
        }

        private void TryFireMissileWeapons(bool aIOnly = true)
        {
            if (!body || body.type != BodyType.Vessel || weaponsData == null) { return; }
            for (int i = 0; i < weaponsData.Length; i++)
            {
                var weapon = weaponsData[i];
                if (weapon == null
                || weapon.kind != WeaponKind.Missile
                || weapon.disabled
                || !weapon.gun
                || !weapon.gun.hasAmmo) { continue; }

                if (aIOnly)
                {
                    if (!weapon.target
                        || !IsTargetValid(weapon.target)
                        || !InRange(body, weapon.target, weapon)
                        || ComputeTargetScore(this, weapon.target, weapon) < missileMinShotScore
                        || (weapon.turret && !weapon.turret.isAimed)) { continue; }
                }

                weapon.gun.FireSingleShot();
            }
        }

        private bool InRange(Body self, Body target, WeaponData weapon)
        {
            return (target.rb.position - self.rb.position).sqrMagnitude < weapon.range * weapon.range;
        }

        public static float ComputeTargetScore(Vessel vessel, Body enemy, WeaponData ctx)
        {
            if (!vessel.targetBody) { return 0; }
            Vector3 relativePosition = enemy.rb.position - vessel.body.rb.position;
            Vector3 relativeVelocity = enemy.rb.velocity - vessel.body.rb.velocity;
            float distance = relativePosition.magnitude;
            float usableRange = ctx != null ? ctx.range : vessel.effectiveRange;
            float normalizedRange = distance / usableRange;

            float timeToEngage, horizon;
            if (ctx != null && ctx.gun != null)
            {
                float muzzle = ctx.gun.muzzleVelocity;
                timeToEngage = distance / muzzle;
                horizon = usableRange / muzzle;
            }
            else
            {
                float closeSpeed = vessel.closingSpeed;
                timeToEngage = distance / closeSpeed;
                horizon = 30f;
            }

            float timeScore = 1f - Mathf.Clamp01(timeToEngage / horizon);
            float distanceScore = 1f - Mathf.Clamp01(normalizedRange);

            float closure = 0.5f;
            if (relativeVelocity.sqrMagnitude > 1e-6f && relativePosition.sqrMagnitude > 1e-6f)
            {
                float closeDot = -Vector3.Dot(relativeVelocity.normalized, relativePosition.normalized);
                closure = Mathf.Clamp01((closeDot + 1f) * 0.5f);
            }

            float exposure = Mathf.Clamp01((enemy.targetingCount * 0.25f) + (enemy.missilesTargetingCount * 0.35f));
            float overkill = 1f - Mathf.Clamp01(enemy.targetingCount / 3f);

            float weighted =
                (vessel.timeWeight * timeScore) +
                (vessel.distanceWeight * distanceScore) +
                (vessel.closureWeight * closure) +
                (vessel.overkillWeight * overkill) +
                (vessel.exposureWeight * exposure);
            float norm =
                vessel.timeWeight +
                vessel.distanceWeight +
                vessel.closureWeight +
                vessel.overkillWeight +
                vessel.exposureWeight +
                vessel.massWeight;
            return Mathf.Clamp01(weighted / norm);
        }

        private void UpdateAIState()
        {
            if (body.type == BodyType.Missile)
            {
                aIState = AIState.Intercept;
                return;
            }

            if (!targetBody || !targetBody.rb)
            {
                aIState = AIState.Idle;
                return;
            }

            Vector3 selfPosition = body.rb.position;
            Vector3 selfVelocity = body.rb.velocity;
            Vector3 selfAcceleration = (Vector3)body.bodyData.acceleration;
            Vector3 targetPosition = targetBody.rb.position;
            Vector3 targetVelocity = targetBody.rb.velocity;
            Vector3 targetAcceleration = (Vector3)targetBody.bodyData.acceleration;
            Vector3 relativePosition = targetPosition - selfPosition;
            Vector3 relativeVelocity = targetVelocity - selfVelocity;
            Vector3 relativeAcceleration = targetAcceleration - selfAcceleration;
            float currentDistance = relativePosition.magnitude;
            float retreatDistance = Mathf.Max(Mathf.Max(25f, body.bodyData.size + targetBody.bodyData.size), effectiveRange * 0.05f);
            float maxTime = effectiveRange / Mathf.Max(1f, closingSpeed);
            bool hasCPA = relativeVelocity.sqrMagnitude > 1e-6f || relativeAcceleration.sqrMagnitude > 1e-6f;
            float cpaTime = hasCPA ? PhysicsManager.ClosestTimeToApproach(relativePosition, relativeVelocity, relativeAcceleration, maxTime) : 0f;

            if (currentDistance <= retreatDistance)
            {
                aIState = AIState.Retreat;
                return;
            }

            if (!hasCPA || float.IsNaN(cpaTime) || float.IsInfinity(cpaTime))
            {
                aIState = AIState.Intercept;
                return;
            }

            Vector3 selfFuture = PhysicsManager.PredictPosition(selfPosition, selfVelocity, selfAcceleration, cpaTime);
            Vector3 targetFuture = PhysicsManager.PredictPosition(targetPosition, targetVelocity, targetAcceleration, cpaTime);
            if ((targetFuture - selfFuture).magnitude <= retreatDistance)
            {
                aIState = AIState.Retreat;
                return;
            }

            aIState = AIState.Intercept;
        }

        private void Retreat()
        {
            mover.useAutoMainEngine = true;

            if (!targetBody || !targetBody.rb)
            {
                mover.targetPosition = Vector3.Lerp(mover.targetPosition, Vector3.zero, 0.2f);
                mover.targetVelocity = Vector3.Lerp(mover.targetVelocity, Vector3.zero, 0.2f);
                mover.throttleBias = Mathf.Lerp(mover.throttleBias, 0f, 0.2f);
                return;
            }

            Vector3 away = targetBody.rb.position - body.rb.position;
            if (away.sqrMagnitude > 1e-6f) { away = -away.normalized; }
            else { away = -transform.forward; }

            mover.targetRotation = Quaternion.Slerp(mover.targetRotation, Quaternion.LookRotation(away, transform.up), 0.2f);
            mover.targetPosition = Vector3.Lerp(mover.targetPosition, Vector3.zero, 0.2f);
            mover.targetVelocity = Vector3.Lerp(mover.targetVelocity, new Vector3(0f, 0f, mover.maxAcceleration), 0.2f);
            mover.throttleBias = 1f;
        }

        private void Intercept()
        {
            mover.useAutoMainEngine = true;

            if (body.type == BodyType.Missile)
            {
                MissileIntercept();
                return;
            }

            if (!targetBody || !targetBody.rb)
            {
                mover.targetPosition = Vector3.Lerp(mover.targetPosition, Vector3.zero, 0.2f);
                mover.targetVelocity = Vector3.Lerp(mover.targetVelocity, Vector3.zero, 0.2f);
                mover.throttleBias = Mathf.Lerp(mover.throttleBias, 0f, 0.2f);
                return;
            }

            Vector3 selfPosition = body.rb.position;
            Vector3 selfVelocity = body.rb.velocity;
            Vector3 selfAcceleration = (Vector3)body.bodyData.acceleration;
            Vector3 targetPosition = targetBody.rb.position;
            Vector3 targetVelocity = targetBody.rb.velocity;
            Vector3 targetAcceleration = (Vector3)targetBody.bodyData.acceleration;
            Vector3 relativePosition = targetPosition - selfPosition;
            Vector3 relativeVelocity = targetVelocity - selfVelocity;
            Vector3 relativeAcceleration = targetAcceleration - selfAcceleration;
            float maxTime = relativePosition.magnitude / Mathf.Max(1f, closingSpeed);
            bool hasCPA = relativeVelocity.sqrMagnitude > 1e-6f || relativeAcceleration.sqrMagnitude > 1e-6f;
            float cpaTime = hasCPA ? PhysicsManager.ClosestTimeToApproach(relativePosition, relativeVelocity, relativeAcceleration, maxTime) : 0f;

            if (!hasCPA || float.IsNaN(cpaTime) || float.IsInfinity(cpaTime))
            {
                Vector3 direct = relativePosition.sqrMagnitude > 1e-6f ? relativePosition.normalized : transform.forward;
                mover.targetRotation = Quaternion.Slerp(mover.targetRotation, Quaternion.LookRotation(direct, transform.up), 0.2f);
                mover.targetPosition = Vector3.Lerp(mover.targetPosition, transform.InverseTransformDirection(relativePosition), 0.2f);
                mover.targetVelocity = Vector3.Lerp(mover.targetVelocity, transform.InverseTransformDirection(direct * Mathf.Max(1f, closingSpeed) - selfVelocity), 0.2f);
                mover.throttleBias = Mathf.Lerp(mover.throttleBias, 0.5f, 0.2f);
                return;
            }

            Vector3 targetFuture = PhysicsManager.PredictPosition(targetPosition, targetVelocity, targetAcceleration, cpaTime);

            Vector3 offsetDirection = targetFuture - selfPosition;
            if (offsetDirection.sqrMagnitude <= 1e-6f)
            {
                offsetDirection = relativePosition.sqrMagnitude > 1e-6f ? relativePosition : transform.forward;
            }
            if (offsetDirection.sqrMagnitude > 1e-6f) { offsetDirection.Normalize(); }

            Vector3 intercept = targetFuture - (offsetDirection * effectiveRange);
            Vector3 direction = intercept - selfPosition;
            if (direction.sqrMagnitude <= 1e-6f)
            {
                direction = relativePosition.sqrMagnitude > 1e-6f ? relativePosition : transform.forward;
            }
            if (direction.sqrMagnitude > 1e-6f) { direction.Normalize(); }

            Vector3 desiredVelocity = direction * Mathf.Max(1f, closingSpeed) - selfVelocity;
            mover.targetRotation = Quaternion.Slerp(mover.targetRotation, Quaternion.LookRotation(direction, transform.up), 0.2f);
            mover.targetPosition = Vector3.Lerp(mover.targetPosition, transform.InverseTransformDirection(intercept - selfPosition), 0.2f);
            mover.targetVelocity = Vector3.Lerp(mover.targetVelocity, transform.InverseTransformDirection(desiredVelocity), 0.2f);
            mover.throttleBias = Mathf.Lerp(mover.throttleBias, 0.5f, 0.2f);
        }

        private Vector3 targetPreviousVelocity;
        private bool missileBrakeActive;
        private void MissileIntercept()
        {
            mover.useAutoMainEngine = false;

            if (!targetBody || !targetBody.rb)
            {
                missileBrakeActive = false;
                mover.mainEngine = 0;
                mover.targetRotation = transform.rotation;
                mover.targetPosition = Vector3.zero;
                mover.targetVelocity = Vector3.zero;
                mover.throttleBias = 0f;
                targetPreviousVelocity = Vector3.zero;
                return;
            }

            var rb = body.rb;
            var targetRb = targetBody.rb;

            var relativePosition = targetRb.position - rb.position;
            var relativeVelocity = targetRb.velocity - rb.velocity;
            float deltaTime = PhysicsManager.deltaTime;
            if (deltaTime <= 1e-6f) { deltaTime = Time.fixedDeltaTime; }
            var targetAcceleration = (targetRb.velocity - targetPreviousVelocity) / deltaTime;
            targetPreviousVelocity = targetRb.velocity;

            var relativeAcceleration = targetAcceleration - (transform.forward * mover.maxAcceleration);

            var timeToHit = PhysicsManager.ClosestTimeToApproach(relativePosition, relativeVelocity, relativeAcceleration, 60f);
            Vector3 predictedRelative = PhysicsManager.PredictPosition(relativePosition, relativeVelocity, relativeAcceleration, timeToHit);
            var interceptDirection = predictedRelative.normalized;

            var direction = relativePosition.normalized;
            if (Vector3.Dot(interceptDirection, direction) < 0)
            {
                interceptDirection = direction;
            }
            if (interceptDirection.sqrMagnitude <= 1e-6f)
            {
                interceptDirection = direction.sqrMagnitude > 1e-6f ? direction : transform.forward;
            }

            float geometryDot = Vector3.Dot(interceptDirection, relativeVelocity);
            float relativeSpeed = relativeVelocity.magnitude;
            float distance = relativePosition.magnitude;
            float brakeDistance = Mathf.Max(25f, body.bodyData.size + targetBody.bodyData.size + (relativeSpeed * 2f));
            float brakeStopSpeed = Mathf.Max(3f, closingSpeed * 0.25f);
            bool badGeometry = geometryDot > 0f;
            bool fastAndClose = distance <= brakeDistance && relativeSpeed >= Mathf.Max(1f, closingSpeed);

            if (badGeometry && fastAndClose)
            {
                missileBrakeActive = true;
            }
            else if (missileBrakeActive && relativeSpeed <= brakeStopSpeed && geometryDot <= 0f)
            {
                missileBrakeActive = false;
            }

            if (missileBrakeActive)
            {
                mover.useAutoMainEngine = true;
                mover.targetRotation = Quaternion.LookRotation(relativeVelocity, transform.up);
                mover.targetPosition = Vector3.zero;
                mover.targetVelocity = transform.InverseTransformDirection(relativeVelocity);
                mover.throttleBias = 0.5f;
                return;
            }

            bool terminalHoming = relativePosition.magnitude <= 15f || timeToHit <= 0.1f;
            Vector3 pursuitOffset = terminalHoming
                ? direction * Mathf.Max(relativePosition.magnitude, 15f)
                : predictedRelative;
            Vector3 desiredWorldVelocity = targetRb.velocity + (interceptDirection * closingSpeed);

            mover.targetPosition = transform.InverseTransformDirection(pursuitOffset);
            mover.targetVelocity = transform.InverseTransformDirection(desiredWorldVelocity - rb.velocity);
            mover.throttleBias = 0.5f;

            mover.targetRotation = Quaternion.LookRotation(interceptDirection, transform.up);

            Vector3 velocityDirection = rb.velocity.sqrMagnitude > 1e-6f ? rb.velocity.normalized : transform.forward;
            bool coastMainEngine = Vector3.Dot(velocityDirection, interceptDirection) >= 0.900f &&
                Vector3.Dot(rb.velocity, interceptDirection) >= Mathf.Max(1f, closingSpeed * 0.900f);

            mover.mainEngine = coastMainEngine ? 0 : 2;
            if (coastMainEngine)
            {
                mover.throttleBias = Mathf.Min(mover.throttleBias, 0.15f);
            }
        }

        private void Avoid()
        {
            mover.useAutoMainEngine = true;

            if (!body || !body.rb)
            {
                return;
            }

            const float horizon = 240f;
            const int steps = 80;
            float stepTime = horizon / steps;
            Vector3 predictedPosition = body.rb.position;
            Vector3 predictedVelocity = body.rb.velocity;
            float minClearance = float.PositiveInfinity;
            float maxCeilingClearance = float.NegativeInfinity;
            Vector3 escapeDirection = transform.up;
            Vector3 ceilingEscapeDirection = -transform.up;
            Body ceilingBody = null;
            Body threatBody = null;
            Vector3 threatRelativePosition = Vector3.zero;
            Vector3 threatRelativeVelocity = Vector3.zero;
            bool foundThreat = false;
            bool foundCeiling = false;

            float currentClearance = float.PositiveInfinity;
            for (int i = 0; i < PhysicsManager.bodies.Count; i++)
            {
                var candidate = PhysicsManager.bodies[i];
                if (!candidate || candidate == body || candidate.type != BodyType.Celestial || !candidate.rb) { continue; }

                float clearance = (body.rb.position - candidate.rb.position).magnitude - Mathf.Max(0f, body.bodyData.size) - Mathf.Max(0f, candidate.bodyData.size);
                if (clearance < currentClearance)
                {
                    currentClearance = clearance;
                    ceilingBody = candidate;
                }
            }

            if (ceilingBody != null && maxAltitude > 0f)
            {
                Vector3 toVessel = body.rb.position - ceilingBody.rb.position;
                maxCeilingClearance = currentClearance;
                if (toVessel.sqrMagnitude > 1e-6f) { ceilingEscapeDirection = -toVessel.normalized; }
                foundCeiling = true;
            }

            for (int step = 1; step <= steps; step++)
            {
                float futureTime = step * stepTime;
                Vector3 acceleration = Vector3.zero;
                for (int i = 0; i < PhysicsManager.bodies.Count; i++)
                {
                    var candidate = PhysicsManager.bodies[i];
                    if (!candidate || candidate == body || candidate.type != BodyType.Celestial || !candidate.rb) { continue; }

                    Vector3 celestialPosition = candidate.rb.position + (candidate.rb.velocity * futureTime);
                    Vector3 rel = celestialPosition - predictedPosition;
                    float relSqr = rel.sqrMagnitude;
                    if (relSqr <= 1e-6f) { continue; }
                    acceleration += rel.normalized * (float)(Constant.G * candidate.bodyData.mass / relSqr);
                }

                predictedVelocity += acceleration * stepTime;
                predictedPosition += predictedVelocity * stepTime;

                for (int i = 0; i < PhysicsManager.bodies.Count; i++)
                {
                    var candidate = PhysicsManager.bodies[i];
                    if (!candidate || candidate == body || candidate.type != BodyType.Celestial || !candidate.rb) { continue; }

                    Vector3 celestialPosition = candidate.rb.position + (candidate.rb.velocity * futureTime);
                    Vector3 toVessel = predictedPosition - celestialPosition;
                    float clearance = toVessel.magnitude - Mathf.Max(0f, body.bodyData.size) - Mathf.Max(0f, candidate.bodyData.size);
                    if (clearance < minClearance)
                    {
                        minClearance = clearance;
                        escapeDirection = toVessel.sqrMagnitude > 1e-6f ? toVessel.normalized : transform.up;
                        threatBody = candidate;
                        threatRelativePosition = candidate.rb.position - body.rb.position;
                        threatRelativeVelocity = candidate.rb.velocity - body.rb.velocity;
                        foundThreat = true;
                    }
                }

                if (ceilingBody != null && maxAltitude > 0f)
                {
                    Vector3 celestialPosition = ceilingBody.rb.position + (ceilingBody.rb.velocity * futureTime);
                    Vector3 toVessel = predictedPosition - celestialPosition;
                    float clearance = toVessel.magnitude - Mathf.Max(0f, body.bodyData.size) - Mathf.Max(0f, ceilingBody.bodyData.size);
                    if (clearance > maxCeilingClearance)
                    {
                        maxCeilingClearance = clearance;
                        ceilingEscapeDirection = toVessel.sqrMagnitude > 1e-6f ? -toVessel.normalized : transform.up;
                        foundCeiling = true;
                    }
                }
            }

            if (foundThreat && threatBody != null)
            {
                float triggerMargin = safetyMargin;
                float selfSize = body ? Mathf.Max(0f, body.bodyData.size) : 0f;
                float threatSize = threatBody ? Mathf.Max(0f, threatBody.bodyData.size) : 0f;
                float combinedSize = selfSize + threatSize;
                float reactionTime = PhysicsManager.deltaTime * 8f;
                float closingSpeed = 0f;

                float distance = threatRelativePosition.magnitude;
                if (distance > 1e-6f)
                {
                    Vector3 threatDirection = threatRelativePosition / distance;
                    closingSpeed = Mathf.Max(0f, -Vector3.Dot(threatRelativeVelocity, threatDirection));
                }

                float sizeMargin = combinedSize * 0.75f;
                float speedMargin = closingSpeed * reactionTime;
                triggerMargin = Mathf.Max(triggerMargin, sizeMargin + speedMargin);

                if (minClearance <= triggerMargin)
                {
                    Vector3 direction = escapeDirection.sqrMagnitude > 1e-6f ? escapeDirection.normalized : transform.up;
                    Vector3 lateral = Vector3.Cross(transform.up, direction);
                    if (lateral.sqrMagnitude <= 1e-6f)
                    {
                        lateral = Vector3.Cross(transform.right, direction);
                    }

                    if (lateral.sqrMagnitude > 1e-6f)
                    {
                        Vector3 planarVelocity = Vector3.ProjectOnPlane(body.rb.velocity, direction);
                        if (planarVelocity.sqrMagnitude > 1e-6f && Vector3.Dot(lateral, planarVelocity) < 0f)
                        {
                            lateral = -lateral;
                        }

                        direction = (direction + lateral.normalized * 0.2f).normalized;
                    }

                    Vector3 upAxis = transform.up;
                    if (Mathf.Abs(Vector3.Dot(direction, upAxis)) > 0.95f)
                    {
                        upAxis = transform.right;
                    }
                    if (Mathf.Abs(Vector3.Dot(direction, upAxis)) > 0.95f)
                    {
                        upAxis = Vector3.up;
                    }

                    float closingSpeedForEscape = Mathf.Max(0f, threatRelativeVelocity.magnitude);
                    float escapeSpeed = Mathf.Max(1f, closingSpeedForEscape + (triggerMargin * 0.2f));
                    float leadDistance = Mathf.Max(1f, triggerMargin * 0.25f);
                    Vector3 desiredVelocity = (direction * escapeSpeed) - body.rb.velocity;
                    Vector3 desiredPosition = direction * leadDistance;

                    mover.targetRotation = Quaternion.Slerp(mover.targetRotation, Quaternion.LookRotation(direction, upAxis), 0.2f);
                    mover.targetPosition = Vector3.Lerp(mover.targetPosition, transform.InverseTransformDirection(desiredPosition), 0.2f);
                    mover.targetVelocity = Vector3.Lerp(mover.targetVelocity, transform.InverseTransformDirection(desiredVelocity), 0.2f);
                    mover.throttleBias = Mathf.Min(mover.throttleBias, 0.15f);
                    return;
                }
            }

            if (foundCeiling && maxCeilingClearance >= maxAltitude - Mathf.Min(safetyMargin, maxAltitude * 0.25f))
            {
                Vector3 direction = ceilingEscapeDirection.sqrMagnitude > 1e-6f ? ceilingEscapeDirection.normalized : transform.up;
                Vector3 lateral = Vector3.Cross(transform.up, direction);
                if (lateral.sqrMagnitude <= 1e-6f)
                {
                    lateral = Vector3.Cross(transform.right, direction);
                }

                if (lateral.sqrMagnitude > 1e-6f)
                {
                    Vector3 planarVelocity = Vector3.ProjectOnPlane(body.rb.velocity, direction);
                    if (planarVelocity.sqrMagnitude > 1e-6f && Vector3.Dot(lateral, planarVelocity) < 0f)
                    {
                        lateral = -lateral;
                    }

                    direction = (direction + lateral.normalized * 0.2f).normalized;
                }

                Vector3 upAxis = transform.up;
                if (Mathf.Abs(Vector3.Dot(direction, upAxis)) > 0.95f)
                {
                    upAxis = transform.right;
                }
                if (Mathf.Abs(Vector3.Dot(direction, upAxis)) > 0.95f)
                {
                    upAxis = Vector3.up;
                }

                float escapeSpeed = Mathf.Max(1f, safetyMargin * 0.2f);
                float leadDistance = Mathf.Max(1f, safetyMargin * 0.25f);
                Vector3 desiredVelocity = (direction * escapeSpeed) - body.rb.velocity;
                Vector3 desiredPosition = direction * leadDistance;

                mover.targetRotation = Quaternion.Slerp(mover.targetRotation, Quaternion.LookRotation(direction, upAxis), 0.2f);
                mover.targetPosition = Vector3.Lerp(mover.targetPosition, transform.InverseTransformDirection(desiredPosition), 0.2f);
                mover.targetVelocity = Vector3.Lerp(mover.targetVelocity, transform.InverseTransformDirection(desiredVelocity), 0.2f);
                mover.throttleBias = Mathf.Min(mover.throttleBias, 0.15f);
                return;
            }

            return;
        }

        private void MovementInputs()
        {
            if (!mover || !body || !body.rb) { return; }

            if (Input.GetKey(KeyCode.Mouse1))
            {
                PhysicsManager.timeScaleIndex = 1;
                Transform steeringTransform = localCamera ? localCamera.transform : null;
                if (steeringTransform)
                {
                    Vector3 forward = retrograde ? -steeringTransform.forward : steeringTransform.forward;
                    if (forward.sqrMagnitude >= 1e-8f)
                    {
                        mover.targetRotation = Quaternion.Slerp(mover.targetRotation, Quaternion.LookRotation(forward, steeringTransform.up), 0.2f);
                    }
                }
            }

            mover.useAutoMainEngine = false;
            mover.throttleBias = Mathf.Lerp(mover.throttleBias, 0f, 0.2f);

            if (Input.GetKeyDown(KeyCode.Space)) { TryFireMissileWeapons(false); }

            if (Input.GetKeyDown(KeyCode.LeftShift) && !isHolding) { mover.mainEngine = (mover.mainEngine == 1) ? 0 : 1; }
            if (Input.GetKey(KeyCode.LeftShift)) { holdTimer += Time.unscaledDeltaTime; if (holdTimer >= holdTime && !isHolding) { isHolding = true; mover.mainEngine = 2; } }
            if (Input.GetKeyUp(KeyCode.LeftShift) && isHolding) { holdTimer = 0f; isHolding = false; mover.mainEngine = 0; }

            bool w = Input.GetKey(KeyCode.W);
            bool s = Input.GetKey(KeyCode.S);
            if (w) { if (Input.GetKeyDown(KeyCode.W)) { if ((Time.unscaledTime - lastTapTime) < tapSpeed) { retrograde = false; } lastTapTime = Time.unscaledTime; } }
            if (s) { if (Input.GetKeyDown(KeyCode.S)) { if ((Time.unscaledTime - lastTapTime) < tapSpeed) { retrograde = true; } lastTapTime = Time.unscaledTime; } }
            float inputZ = (!w && !s) || (w && s) ? 0f : (w ? 1f : -1f);

            bool d = Input.GetKey(KeyCode.D);
            bool a = Input.GetKey(KeyCode.A);
            float inputX = d == a ? 0f : (d ? 1f : -1f);

            bool r = Input.GetKey(KeyCode.R);
            bool f = Input.GetKey(KeyCode.F);
            float inputY = r == f ? 0f : (r ? 1f : -1f);

            mover.targetPosition = new Vector3(
                inputX * (inputX > 0f ? mover.maxPositiveForce.x : inputX < 0f ? mover.maxNegativeForce.x : 0f),
                inputY * (inputY > 0f ? mover.maxPositiveForce.y : inputY < 0f ? mover.maxNegativeForce.y : 0f),
                inputZ * (inputZ > 0f ? mover.maxPositiveForce.z : inputZ < 0f ? mover.maxNegativeForce.z : 0f));
            mover.targetVelocity = Vector3.zero;
        }

        [Serializable]
        public class WeaponData
        {
            public Body target = null;
            public Gun gun = null;
            public Turret turret = null;
            public bool disabled;
            public WeaponKind kind = WeaponKind.Kinetic;
            public float range = 1000f;
        }

        public static void AssignTarget(Vessel vessel, Body newTarget, bool countAsMissile)
        {
            bool shouldCount = countAsMissile && newTarget;
            if (vessel.targetBody == newTarget && vessel.targetBodyCountedAsMissile == shouldCount) { return; }
            if (vessel.targetBody && vessel.targetBodyCountedAsMissile) { vessel.targetBody.missilesTargetingCount = Mathf.Max(0, vessel.targetBody.missilesTargetingCount - 1); }
            vessel.targetBody = newTarget;
            vessel.targetBodyCountedAsMissile = shouldCount;
            if (vessel.targetBody && vessel.targetBodyCountedAsMissile) { vessel.targetBody.missilesTargetingCount++; }
        }

        private static void SetWeaponTarget(Vessel.WeaponData weapon, Body newTarget)
        {
            if (weapon == null || weapon.target == newTarget) { return; }
            if (weapon.target) { weapon.target.targetingCount = Mathf.Max(0, weapon.target.targetingCount - 1); }
            weapon.target = newTarget;
            if (weapon.target) { weapon.target.targetingCount++; }
        }

        private static bool IsTargetValid(Body candidate)
        {
            if (candidate == null || !candidate.isActiveAndEnabled || !candidate.enabled || candidate.rb == null)
            {
                return false;
            }

            if (candidate.type == BodyType.Missile && candidate.TryGetComponent<Projectile>(out var projectile) && projectile.isDeallocated)
            {
                return false;
            }

            return true;
        }

        public void OnAllocate()
        {
            if (body == null) { body = GetComponent<Body>(); }
            if (mover == null) { mover = GetComponent<Mover>(); }

            if (body == null || body.type != BodyType.Missile)
            {
                return;
            }

            AssignTarget(this, null, false);
            targetPreviousVelocity = Vector3.zero;
            missileBrakeActive = false;
            nextEvaluationTime = 0d;
            targets.Clear();
        }

        public void OnDeallocate()
        {
            if (body == null || body.type != BodyType.Missile)
            {
                return;
            }

            AssignTarget(this, null, false);
            targetPreviousVelocity = Vector3.zero;
            missileBrakeActive = false;
            targets.Clear();
        }
    }
}
