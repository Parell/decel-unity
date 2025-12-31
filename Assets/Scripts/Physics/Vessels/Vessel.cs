using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    public class Vessel : MonoBehaviour
    {
        public bool controlable = true;
        public bool control;

        private float tapSpeed = 0.5f;
        private bool retrograde;
        private float lastTapTime;
        private bool isHolding;
        private float holdTimer;
        private float holdTime = 0.5f;
        //[HideInInspector] public bool fireLinearGun;
        //[HideInInspector] public bool fireMissile;

        public enum VesselStates { None, Idle, Move, Dock, Engage, Evade, Retreat, Ram }
        public VesselStates state;

        [SerializeField] private WeaponData[] weapons;

        [HideInInspector] public Body body;
        private Mover mover;
        private Transform cameraTransform;

        private float nextEvaluationTime;
        private float evaluationInterval = 1;
        private List<Body> friendlies = new List<Body>(10);
        private List<Body> enemies = new List<Body>(10);
        private Body targetBody;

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
                //weapon.turret.aimPosition = relativePosition + (relativeVelocity * timeToCollision);
                weapon.turret.aimPosition = relativePosition + timeToCollision * (relativeVelocity + timeToCollision * (Vector3)target.bodyData.acceleration);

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
                        //mover.mainEngine = 0;
                        //mover.translation = Vector3.zero;
                        MissileScoreEvaluation();
                        return;
                    }

                    state = VesselStates.Ram;
                    //mover.Ram(targetBody);
                }
                else if (body.type == BodyType.Vessel)
                {
                    // if health is low and has high acceleration compared to target with a high suicide weight then try RAM 
                }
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