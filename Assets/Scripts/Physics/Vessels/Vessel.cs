using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    [DefaultExecutionOrder(-10)]
    public class Vessel : MonoBehaviour
    {
        public enum WeaponKind { Kinetic, Missile }
        public enum AIState { Idle = 0, Intercept = 2, Retreat = 3 }
        private enum AvoidPhase { None, Active, Coast }

        public bool controlable = true;
        public bool control;
        public AIState aiState = AIState.Intercept;

        [SerializeField] internal WeaponData[] weaponsData;
        [SerializeField] private WeaponData[] railgunWeaponsData;
        [SerializeField] internal float effectiveRange = 1000f;
        [SerializeField] internal float closingSpeed = 10f;
        [SerializeField] private float evaluationInterval = 0.2f;
        [SerializeField, Min(0f)] private float maxAltitude;
        [SerializeField, Min(0f)] private float safetyMargin = 50f;

        [Header("Scoring")]
        [SerializeField] internal float scoreTimeWeight = 0.25f;
        [SerializeField] internal float scoreDistanceWeight = 0.15f;
        [SerializeField] internal float scoreClosureWeight = 0.15f;
        [SerializeField] internal float scoreOverkillWeight = 0.15f;
        [SerializeField] internal float scoreExposureWeight = 0.10f;
        [SerializeField] internal float scoreTargetMassWeight = 0.10f;
        [SerializeField] internal float scoreTargetAccelerationWeight = 0.10f;

        [Header("Missile Doctrine")]
        [SerializeField] internal float missileMinShotScore = 0.62f;
        [SerializeField, Range(0f, 1f)] internal float targetSwitchMargin = 0.12f;

        [HideInInspector] public Body body;
        internal Mover mover;
        internal Body targetBody;
        internal bool targetBodyCountedAsMissile;
        internal readonly List<Body> enemies = new List<Body>(10);
        public bool retrograde;

        private LocalCamera localCamera;
        private double nextEvaluationTime;
        private float tapSpeed = 0.5f;
        private float lastTapTime;
        private bool isHolding;
        private float holdTimer;
        private float holdTime = 0.5f;
        private AvoidPhase avoidPhase = AvoidPhase.None;
        private float avoidCoastTimer;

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
            if (!controlable || MissionManager.IsPlaying) { return; }
            if (!body) { body = GetComponent<Body>(); }
            if (!mover) { mover = GetComponent<Mover>(); }
            if (!body || !mover || body.rb == null) { return; }

            VesselCombat.GatherContacts(this);

            if (body.type == BodyType.Vessel)
            {
                VesselCombat.EvaluateLocalVesselTarget(this);
            }
            else if (body.type == BodyType.Missile && (!targetBody || !targetBody.rb))
            {
                VesselCombat.MissileScoreEvaluation(this);
            }

            if (!control)
            {
                if (body.type == BodyType.Missile)
                {
                    MissileGuidance();
                }
                else
                {
                    UpdateAIState();
                    if (aiState == AIState.Retreat) { Retreat(); }
                    else { Intercept(); }
                    Avoid();
                }
            }

            if (PhysicsManager.currentTime >= nextEvaluationTime)
            {
                nextEvaluationTime = PhysicsManager.currentTime + evaluationInterval;
                VesselCombat.EvaluateWeaponTargets(this);
            }

            VesselCombat.UpdateWeaponSystems(this);
            if (!control) { VesselCombat.TryFireMissileWeapons(this); }
        }

        private void UpdateAIState()
        {
            if (body.type == BodyType.Missile)
            {
                aiState = AIState.Intercept;
                return;
            }

            if (!targetBody || !targetBody.rb)
            {
                aiState = AIState.Idle;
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
            bool hasCPA = (relativeVelocity.sqrMagnitude > 1e-6f || relativeAcceleration.sqrMagnitude > 1e-6f);
            float cpaTime = hasCPA ? PhysicsManager.ClosestTimeToApproach(relativePosition, relativeVelocity, relativeAcceleration, maxTime) : 0f;

            if (currentDistance <= retreatDistance)
            {
                aiState = AIState.Retreat;
                return;
            }

            if (!hasCPA || float.IsNaN(cpaTime) || float.IsInfinity(cpaTime))
            {
                aiState = AIState.Intercept;
                return;
            }

            Vector3 selfFuture = PhysicsManager.PredictPosition(selfPosition, selfVelocity, selfAcceleration, cpaTime);
            Vector3 targetFuture = PhysicsManager.PredictPosition(targetPosition, targetVelocity, targetAcceleration, cpaTime);
            if ((targetFuture - selfFuture).magnitude <= retreatDistance)
            {
                aiState = AIState.Retreat;
                return;
            }

            aiState = AIState.Intercept;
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
                MissileGuidance();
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
            bool hasCPA = (relativeVelocity.sqrMagnitude > 1e-6f || relativeAcceleration.sqrMagnitude > 1e-6f);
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
        private void MissileGuidance()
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
                avoidPhase = AvoidPhase.None;
                //avoidCoastTimer = 0f;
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
                    avoidPhase = AvoidPhase.Active;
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
                avoidPhase = AvoidPhase.Active;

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

            avoidPhase = AvoidPhase.None;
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

            if (Input.GetKeyDown(KeyCode.Space)) { VesselCombat.TryFireMissileWeapons(this); }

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

        [System.Serializable]
        internal class WeaponData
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
