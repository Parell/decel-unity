using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    public class Vessel : MonoBehaviour
    {
        public enum VesselStates { None, Idle, Engage, Retreat, Ram }

        // High-level AI maneuver modes (tactical layer)
        private enum AiManeuver { Idle, OffsetIntercept, Shadow, RetreatToEngage, CloseUnderSaturation }

        public bool controlable = true;
        public bool control;
        public VesselStates state;
        [SerializeField] private WeaponData[] weapons;
        [SerializeField] private float effectiveRange = 1000;
        [SerializeField] private float closingSpeed = 10;
        [SerializeField] private float closingOffset = 100;
        [SerializeField] private int missileEvadeThreshold = 1;
        [SerializeField] private int missileAmmoEvadeThreshold = 3;
        [SerializeField] private int enemiesTargetingThreshold = 2;
        [SerializeField] private float evaluationInterval = 1;
        private float nextEvaluationTime;

        [Header("AI Maneuver Tuning")]
        [SerializeField] private float desiredRangeMultiplier = 1.2f;          // Shadow band center
        [SerializeField] private float commitRangeMultiplier = 0.9f;           // Start retreat / close logic inside this
        [SerializeField] private float retreatRangeMultiplier = 1.4f;          // Open to this before re-committing
        [SerializeField] private float farEngageMultiplier = 1.8f;             // Start intercept outside this
        [SerializeField] private float offsetFractionOfRange = 0.15f;          // Lateral offset for intercept
        [SerializeField] private float offsetMin = 50f;
        [SerializeField] private float offsetMax = 3000f;
        [SerializeField] private float maneuverMinHoldTime = 1.5f;             // Avoid rapid switching
        [SerializeField] private float commitScoreThreshold = 0.25f;           // Retreat->Intercept switch threshold
        [SerializeField] private float saturationWindowMin = 0.8f;             // * effectiveRange
        [SerializeField] private float saturationWindowMax = 1.6f;             // * effectiveRange

        private AiManeuver maneuver = AiManeuver.Idle;
        private float maneuverHoldUntil;
        private float offsetSign = 1f;
        private float nextOffsetFlipTime;

        private float tapSpeed = 0.5f;
        private bool retrograde;
        private float lastTapTime;
        private bool isHolding;
        private float holdTimer;
        private float holdTime = 0.5f;

        [SerializeField] private Body targetBody;
        [HideInInspector] public Body body;
        private Mover mover;
        private Transform cameraTransform;
        private List<Body> friendlies = new List<Body>(10);
        private List<Body> enemies = new List<Body>(10);

        private void Awake()
        {
            cameraTransform = Camera.main.transform;
            body = GetComponent<Body>();
            mover = GetComponent<Mover>();
        }

        private void Update()
        {
            if (!controlable) { return; }

            if (Time.time >= nextEvaluationTime)
            {
                nextEvaluationTime = Time.time + evaluationInterval + Random.value * 0.1f;

                friendlies.Clear();
                enemies.Clear();

                foreach (var candidate in PhysicsManager.bodies)
                {
                    bool filter = candidate.type == BodyType.Celestial || candidate.type == BodyType.Bullet
                    || candidate.type == BodyType.Temporary || candidate.faction == 0 || candidate == body
                    || ((candidate.rb.position - body.rb.position).sqrMagnitude > PhysicsManager.physicsRange * PhysicsManager.physicsRange);
                    if (filter) { continue; }

                    if (candidate.faction == body.faction) { friendlies.Add(candidate); }
                    else { enemies.Add(candidate); }
                }

                WeaponScoreEvaluation();
            }

            foreach (var weapon in weapons)
            {
                var target = weapon.target;
                if (!target) { continue; }
                var gun = weapon.gun;
                var relativePosition = target.rb.position - body.rb.position;
                var relativeVelocity = target.rb.velocity - body.rb.GetPointVelocity(weapon.gun.transform.position);
                relativePosition += relativeVelocity * Time.fixedDeltaTime;

                float timeToCollision = relativePosition.sqrMagnitude / (relativeVelocity.sqrMagnitude + (gun.muzzleVelocity * gun.muzzleVelocity));
                weapon.turret.aimPosition = relativePosition + (relativeVelocity * timeToCollision);
                //weapon.turret.aimPosition = relativePosition + timeToCollision * (relativeVelocity + timeToCollision * (Vector3)target.bodyData.acceleration);

                if (weapon.turret.isAimed)
                {
                    weapon.gun.FireSingleShot();
                }
            }

            if (control)
            {
                //     if (vessel.fireMissile)
                //     {
                //         for (int i = 0; i < missileGuns.Length; i++)
                //         {
                //             missileGuns[i].FireSingleShot();
                //             // needs a physical ammo type for when missiles are on out side of vessel, deactivates missile visual and instanciates new missile with FireSingleShot.
                //         }
                //     }

                //     if (vessel.fireLinearGun)
                //     {
                //         for (int i = 0; i < linearGuns.Length; i++)
                //         {
                //             linearGuns[i].FireSingleShot();
                //             // needs a physical ammo type for when missiles are on out side of vessel, deactivates missile visual and instanciates new missile with FireSingleShot.
                //         }
                //     }
                MovementInputs();
            }
            else
            {
                if (body.type == BodyType.Missile)
                {
                    if (!targetBody)
                    {
                        state = VesselStates.Idle;
                        mover.mainEngine = 0;
                        mover.translation = Vector3.zero;
                        MissileScoreEvaluation();
                        return;
                    }

                    state = VesselStates.Ram;
                    mover.Ram(targetBody);
                }
                else if (body.type == BodyType.Vessel)
                {
                    // if (state == VesselStates.None) { return; }

                    if (!targetBody)
                    {
                        maneuver = AiManeuver.Idle;
                        state = VesselStates.Idle;
                        mover.translation = Vector3.zero;
                        mover.mainEngine = 0;
                        return;
                    }

                    UpdateAIManeuver();
                    ApplyAIManeuver();
                }
            }
        }


        // ----------------------------
        // Tactical AI (simplified Expanse-like maneuvers)
        // ----------------------------

        private void UpdateAIManeuver()
        {
            // Flip offset occasionally so ships don't all pick the same side.
            if (Time.time >= nextOffsetFlipTime)
            {
                nextOffsetFlipTime = Time.time + 3f + Random.value * 3f;
                if (Random.value > 0.6f) { offsetSign *= -1f; }
            }

            Vector3 r = targetBody.rb.position - body.rb.position;
            float range = r.magnitude;

            float desiredRange = effectiveRange * desiredRangeMultiplier;
            float commitRange = effectiveRange * commitRangeMultiplier;
            float retreatRange = effectiveRange * retreatRangeMultiplier;
            float farEngageRange = effectiveRange * farEngageMultiplier;

            // Threat proxies (you can replace with real missile TTI / PDC pressure later)
            bool missileThreat = body.missilesTargetingCount >= missileEvadeThreshold;
            bool manyEnemiesTargeting = body.targetingCount >= enemiesTargetingThreshold;

            // Very cheap "accel advantage" proxy:
            // - if we are allowed to go to combat engine mode (2) we treat that as a temporary advantage.
            // - optionally bias by target's current acceleration magnitude.
            float targetAccelMag = 0f;
            if (targetBody.bodyData.acceleration != Vector3d.zero) { targetAccelMag = (float)targetBody.bodyData.acceleration.magnitude; }
            float selfAccelProxy = Mathf.Max(mover.maxAcceleration, 1e-3f);
            float accelAdvantage = (selfAccelProxy - targetAccelMag) / selfAccelProxy; // ~[-inf..1]

            // Commit score: positive means "we can safely switch from retreat to intercept"
            float commitScore =
                0.9f * accelAdvantage +
                0.6f * Mathf.Clamp01((range - desiredRange) / Mathf.Max(desiredRange, 1f)) -
                0.9f * (missileThreat ? 1f : 0f) -
                0.4f * (manyEnemiesTargeting ? 1f : 0f);

            // Hold current maneuver to avoid oscillation.
            bool canSwitch = Time.time >= maneuverHoldUntil;

            // Hard safety override: if missiles are tracking us, prioritize retreat-to-engage (buy time).
            if (missileThreat)
            {
                if (maneuver != AiManeuver.RetreatToEngage && canSwitch)
                {
                    maneuver = AiManeuver.RetreatToEngage;
                    maneuverHoldUntil = Time.time + maneuverMinHoldTime;
                }
                return;
            }

            // Inside commit range, don't sit still: either close-under-saturation or retreat-to-engage.
            if (range <= commitRange)
            {
                if (!canSwitch) { return; }

                // If we're being heavily targeted, open distance to reset geometry.
                if (manyEnemiesTargeting)
                {
                    maneuver = AiManeuver.RetreatToEngage;
                }
                else
                {
                    maneuver = AiManeuver.CloseUnderSaturation;
                }
                maneuverHoldUntil = Time.time + maneuverMinHoldTime;
                return;
            }

            // If we're retreating and have opened enough distance and conditions look good, re-commit.
            if (maneuver == AiManeuver.RetreatToEngage)
            {
                if (range >= retreatRange && commitScore >= commitScoreThreshold && canSwitch)
                {
                    maneuver = AiManeuver.OffsetIntercept;
                    maneuverHoldUntil = Time.time + maneuverMinHoldTime;
                }
                return;
            }

            // Far away: set up an offset intercept (when safe).
            if (range >= farEngageRange)
            {
                if (maneuver != AiManeuver.OffsetIntercept && canSwitch)
                {
                    maneuver = AiManeuver.OffsetIntercept;
                    maneuverHoldUntil = Time.time + maneuverMinHoldTime;
                }
                return;
            }

            // Mid-range: shadow (coast) unless we are in the saturation window.
            float satMin = effectiveRange * saturationWindowMin;
            float satMax = effectiveRange * saturationWindowMax;
            if (range >= satMin && range <= satMax && manyEnemiesTargeting)
            {
                if (maneuver != AiManeuver.CloseUnderSaturation && canSwitch)
                {
                    maneuver = AiManeuver.CloseUnderSaturation;
                    maneuverHoldUntil = Time.time + maneuverMinHoldTime;
                }
            }
            else
            {
                if (maneuver != AiManeuver.Shadow && canSwitch)
                {
                    maneuver = AiManeuver.Shadow;
                    maneuverHoldUntil = Time.time + maneuverMinHoldTime;
                }
            }
        }

        private void ApplyAIManeuver()
        {
            Vector3 r = targetBody.rb.position - body.rb.position;
            float range = r.magnitude;
            Vector3 line = (range > 1e-3f) ? (r / range) : transform.forward;

            float offsetMag = Mathf.Clamp(range * offsetFractionOfRange, offsetMin, offsetMax);
            Vector3 lateral = Vector3.Cross(line, transform.up).normalized * (offsetMag * offsetSign);

            switch (maneuver)
            {
                case AiManeuver.OffsetIntercept:
                    state = VesselStates.Engage;
                    // Offset intercept: engage using a lateral bias so we don't drive straight up the target's nose.
                    mover.Engage(targetBody, lateral);
                    break;

                case AiManeuver.CloseUnderSaturation:
                    state = VesselStates.Engage;

                    // "Close under saturation":
                    // - Keep an offset, but reduce it so we still converge.
                    // - While flipping/closing, you'd typically drip missiles to keep PDCs busy.
                    //   Leave missile firing commented out as requested.

                    Vector3 closeOffset = lateral * 0.35f;
                    mover.Engage(targetBody, closeOffset);

                    // if (/* has missiles */ && /* missiles are a good score */)
                    // {
                    //     // Fire 1-2 missiles every ~0.5-1.0s while in the saturation window.
                    //     // Keep ammo logic here (commented) to maintain PDC/crew task saturation during commit.
                    // }

                    break;

                case AiManeuver.RetreatToEngage:
                    state = VesselStates.Retreat;
                    ApplyRetreatToEngage(line);
                    break;

                case AiManeuver.Shadow:
                    state = VesselStates.Idle;

                    // Shadow/coast:
                    // - Maintain pointing for weapons, but avoid big burns.
                    mover.targetRotation = Quaternion.LookRotation(line, transform.up);
                    mover.translation = Vector3.zero;
                    mover.mainEngine = 0;
                    break;

                default:
                    state = VesselStates.Idle;
                    mover.translation = Vector3.zero;
                    mover.mainEngine = 0;
                    break;
            }
        }

        private void ApplyRetreatToEngage(Vector3 lineToTarget)
        {
            // Retreat-to-engage:
            // - Burn away to open distance and reset geometry.
            // - Prefer sustained mode (1) unless heavily targeted, then use combat (2) to survive.

            Vector3 dangerDirection = Vector3.zero;
            int count = 0;

            foreach (var candidate in PhysicsManager.bodies)
            {
                Vector3 rel = candidate.rb.worldCenterOfMass - body.rb.worldCenterOfMass;

                bool filter = candidate.type == BodyType.Bullet
                              || candidate.type == BodyType.Temporary
                              || candidate == body;
                if (filter) { continue; }

                float weight = 1f;
                if (candidate.type == BodyType.Vessel) { weight = 1f; }
                if (candidate.type == BodyType.Missile) { weight = 0.5f; }
                if (candidate.type == BodyType.Celestial) { weight = 1f; }
                if (candidate.faction == body.faction) { weight *= -1f; }

                weight /= Mathf.Max(rel.magnitude, 1f);

                dangerDirection += rel * weight;
                count++;
            }

            if (count > 0)
            {
                dangerDirection /= count;
                dangerDirection.Normalize();
            }
            else
            {
                // Fall back to "away from target" if we can't build a danger field.
                dangerDirection = -lineToTarget;
            }

            // Favor retreating roughly opposite the target line, but still respect the danger field.
            Vector3 retreatDir = (-lineToTarget + (-dangerDirection)).normalized;

            mover.targetRotation = Quaternion.LookRotation(retreatDir, transform.up);

            float angle = Quaternion.Angle(mover.targetRotation, body.rb.rotation);
            if (angle < 12f)
            {
                mover.translation = Vector3.forward * 1f;

                // Rubber band: sustained burn by default; use combat mode when heavily targeted.
                mover.mainEngine = (body.targetingCount >= enemiesTargetingThreshold) ? 2 : 1;
            }
            else
            {
                mover.translation = Vector3.zero;
                mover.mainEngine = 0;
            }
        }

        private void MissileScoreEvaluation()
        {
            int enemiesCount = enemies.Count;
            if (enemiesCount == 0) { return; }

            int bestIndex = 0;
            float bestScore = -1f;
            for (int i = 0; i < enemiesCount; i++)
            {
                var enemy = enemies[i];

                var relativePosition = body.rb.position - enemy.rb.position;
                var relativeVelocity = body.rb.velocity - enemy.rb.velocity;
                var relativeAcceleration = (Vector3)(body.bodyData.acceleration - enemy.bodyData.acceleration);
                float positionSqrMag = relativePosition.sqrMagnitude;
                float velocitySqrMag = relativeVelocity.sqrMagnitude;

                float timeToCollision = PhysicsManager.ClosestTimeToCollision(relativePosition, relativeVelocity, relativeAcceleration, 30f);
                float timeScore = 1f - Mathf.Clamp01(timeToCollision / 30f);

                float dot = Vector3.Dot(relativeVelocity, relativePosition);
                float alignmentScore = 0.5f * (1f - dot * Mathf.Abs(dot) / (positionSqrMag * velocitySqrMag + 1e-6f));

                float assignmentScore = 1f - Mathf.Clamp01(enemy.missilesTargetingCount / 2f);

                float score = (timeScore * 2f) + (alignmentScore * 1f) + (assignmentScore * 1f);

                if (positionSqrMag > (PhysicsManager.physicsRange * PhysicsManager.physicsRange * 0.8f)) { score = 0; }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestIndex = i;
                }
            }

            float minScore = 0.8f;
            if (bestScore > minScore)
            {
                var bestTarget = enemies[bestIndex];
                if (targetBody != bestTarget)
                {
                    if (targetBody) { targetBody.missilesTargetingCount--; }
                    targetBody = bestTarget; targetBody.missilesTargetingCount++;
                }
            }
            else
            {
                if (targetBody)
                {
                    targetBody.missilesTargetingCount--;
                    targetBody = null;
                }
            }
        }

        private void WeaponScoreEvaluation()
        {
            int enemiesCount = enemies.Count;
            if (weapons.Length == 0 || enemiesCount == 0) { return; }

            foreach (var weapon in weapons)
            {
                if (!weapon.turret && !weapon.gun) { continue; }

                int bestIndex = 0;
                float bestScore = -1f;
                for (int i = 0; i < enemiesCount; i++)
                {
                    var enemy = enemies[i];

                    var relativePosition = enemy.rb.position - weapon.gun.transform.position;
                    var relativeVelocity = enemy.rb.velocity - body.rb.velocity;
                    float positionSqrMag = relativePosition.sqrMagnitude;
                    float velocitySqrMag = relativeVelocity.sqrMagnitude;

                    float timeToCollision = positionSqrMag / (velocitySqrMag + (weapon.gun.muzzleVelocity * weapon.gun.muzzleVelocity));
                    float timeScore = 1f - Mathf.Clamp01(timeToCollision / (PhysicsManager.physicsRange / weapon.gun.muzzleVelocity * 0.8f));

                    float dot = Vector3.Dot(relativeVelocity, relativePosition);
                    float alignmentScore = 0.5f * (1f - dot * Mathf.Abs(dot) / (positionSqrMag * velocitySqrMag + 1e-6f));

                    float assignmentScore = 1f - Mathf.Clamp01(enemy.targetingCount / 2f);

                    float score = (timeScore * 2f) + (alignmentScore * 0.5f) + (assignmentScore * 0.25f);

                    if (positionSqrMag > (weapon.gun.muzzleVelocity * weapon.gun.muzzleVelocity * 2f)) { score = 0; }

                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestIndex = i;
                    }
                }

                float minScore = 0.8f;
                if (bestScore > minScore)
                {
                    var bestTarget = enemies[bestIndex];
                    if (weapon.target != bestTarget)
                    {
                        if (weapon.target) { weapon.target.targetingCount--; }
                        weapon.target = bestTarget; weapon.target.targetingCount++;
                    }
                }
                else
                {
                    if (weapon.target)
                    {
                        weapon.target.targetingCount--;
                        weapon.target = null;
                    }
                }
            }
        }

        private void MovementInputs()
        {
            if (Input.GetKey(KeyCode.Mouse1))
            {
                if (retrograde)
                {
                    mover.targetRotation = Quaternion.LookRotation(cameraTransform.TransformDirection(Vector3.back), cameraTransform.up);
                }
                else
                {
                    mover.targetRotation = cameraTransform.rotation;
                }

                if (PhysicsManager.timeScaleIndex != 1)
                {
                    PhysicsManager.timeScaleIndex = 1;
                    PhysicsManager.timeScale = PhysicsManager.timeScales[1];
                }
            }

            if (Input.GetKeyDown(KeyCode.LeftShift))
            {
                if (!isHolding)
                {
                    if (mover.mainEngine == 1) { mover.mainEngine = 0; }
                    else { mover.mainEngine = 1; }
                }
            }

            if (Input.GetKey(KeyCode.LeftShift))
            {
                holdTimer += Time.deltaTime;
                if (holdTimer >= holdTime && !isHolding)
                {
                    isHolding = true;
                    mover.mainEngine = 2;
                }
            }

            if (Input.GetKeyUp(KeyCode.LeftShift))
            {
                if (isHolding)
                {
                    holdTimer = 0f;
                    isHolding = false;
                    mover.mainEngine = 0;
                }
            }

            bool wKey = Input.GetKey(KeyCode.W);
            bool sKey = Input.GetKey(KeyCode.S);

            if (wKey)
            {
                mover.translation.z = 1;
                if (Input.GetKeyDown(KeyCode.W))
                {
                    if ((Time.time - lastTapTime) < tapSpeed)
                    {
                        retrograde = false;
                    }
                    lastTapTime = Time.time;
                }
            }
            if (sKey)
            {
                mover.translation.z = -1;
                if (Input.GetKeyDown(KeyCode.S))
                {
                    if ((Time.time - lastTapTime) < tapSpeed)
                    {
                        retrograde = true;
                    }
                    lastTapTime = Time.time;
                }
            }
            if ((!wKey && !sKey) || (wKey && sKey))
            {
                mover.translation.z = 0;
            }

            bool dKey = Input.GetKey(KeyCode.D);
            bool aKey = Input.GetKey(KeyCode.A);

            if (dKey)
            {
                mover.translation.x = 1;
            }
            if (aKey)
            {
                mover.translation.x = -1;
            }
            if ((!dKey && !aKey) || (dKey && aKey))
            {
                mover.translation.x = 0;
            }

            bool rKey = Input.GetKey(KeyCode.R);
            bool fKey = Input.GetKey(KeyCode.F);

            if (rKey)
            {
                mover.translation.y = 1;
            }
            if (fKey)
            {
                mover.translation.y = -1;
            }
            if ((!rKey && !fKey) || (rKey && fKey))
            {
                mover.translation.y = 0;
            }
        }

        [System.Serializable]
        private class WeaponData
        {
            public Body target;
            public Gun gun;
            public Turret turret;
        }
    }
}