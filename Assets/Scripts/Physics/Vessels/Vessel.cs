using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace Decel
{
    public class Vessel : MonoBehaviour, IDamageable
    {
        public enum VesselStates { None, Idle, Move, Dock, Engage, Evade, Retreat, Ram }
        public VesselStates state;
        [SerializeField] private bool player;
        public bool controlable;
        [Space]
        [SerializeField] private int health = 1;
        [SerializeField] private HealthEvent[] healthEvents;
        [SerializeField] private PerlinShake.Params hitShakeParams;
        [Space]
        [SerializeField] private float assignmentWeight = 0.4f;
        [SerializeField] private float timeWeight = 0.25f;
        [SerializeField] private float typeWeight = 0.05f;

        [HideInInspector] public bool fireLinearGun;
        [HideInInspector] public bool fireMissile;
        [HideInInspector] public bool hasInputs;
        [HideInInspector] public Body body;
        [HideInInspector] public Mover mover;
        private Body targetBody;
        private Mover targetMover;
        private Transform cameraTransform;
        private float tapSpeed = 0.3f;
        private bool retrograde;
        private float lastTapTime;
        private bool isHolding;
        private bool isToggled;
        private float holdTimer;
        private float holdTime = 0.5f;
        private readonly Dictionary<Body, int> potentialTargets = new Dictionary<Body, int>();
        private readonly List<Body> friendlyMissiles = new List<Body>();

        public int Health { get; set; }
        public int MaxHealth { get; set; }

        private void Awake()
        {
            cameraTransform = Camera.main.transform;
            body = GetComponent<Body>();
            mover = GetComponent<Mover>();
            MaxHealth = health;
        }

        private void OnEnable()
        {
            ResetHealth();
        }

        public void Damage(int amount)
        {
            if (Health == 0) { return; }

            Health -= amount;
            Health = Mathf.Clamp(Health, 0, MaxHealth);

            if (player)
            {
                CameraShaker.Shake(new PerlinShake(hitShakeParams, 0.5f));
            }

            if (Health <= 0)
            {
                Health = 0;

                if (player)
                {
                    MenuManager.Instance.DeathScreen();
                    controlable = false;
                }
                else
                {
                    if (body.type == BodyType.Missile)
                    {
                        GetComponent<Projectile>().DestroyFromCollision();
                    }
                }
            }

            for (int i = 0; i < healthEvents.Length; i++)
            {
                if (healthEvents[i].always)
                {
                    healthEvents[i].events.Invoke();
                    continue;
                }

                if ((Health / MaxHealth) < (healthEvents[i].healthPercentage / 100))
                {
                    healthEvents[i].events.Invoke();
                }
            }

            health = Health;
        }

        public void ResetHealth()
        {
            health = MaxHealth;
            Health = MaxHealth;
            if (player == true)
            {
                controlable = true;
            }
        }

        private void Update()
        {
            if (controlable == false) { return; }

            if (player)
            {
                Inputs();
            }
            else
            {
                // Do combat and the such, orders based on story system
                // Make into general switch case

                if (body.type == BodyType.Missile && state == VesselStates.Ram)
                {
                    if (targetBody == null)
                    {
                        if (Time.frameCount % (int)(1 / Time.deltaTime) == 0)
                        {
                            FindMissileTarget();
                        }

                        mover.mainEngine = false;
                        mover.translation = Vector3.zero;
                        return;
                    }

                    mover.Ram(targetBody, targetMover);
                }
            }
        }

        private float EvaluateMissileTargetScore(Body target, int assignedMissiles)
        {
            float assignmentScore = 1f - Mathf.Clamp01(assignedMissiles / 2f);

            Vector3 relitivePosition = body.rb.position - target.rb.position;
            Vector3 relitiveVelocity = body.rb.velocity - target.rb.velocity;
            Vector3 relitiveAcceleration = (Vector3)(body.bodyData.acceleration - target.bodyData.acceleration);

            float timeScore = 0f;
            float timeToCollision = Mover.ClosestTimeToCollision(relitivePosition, relitiveVelocity, relitiveAcceleration, 30f);
            if (timeToCollision > 0f) { timeScore = 1f - Mathf.Clamp01(timeToCollision / 30f); }

            float typeScore = 0f;
            if (target.type == BodyType.Missile) typeScore = 1f;
            else if (target.type == BodyType.Vessel) typeScore = 0f;

            return (assignmentScore * assignmentWeight) + (timeScore * timeWeight) + (typeScore * typeWeight);
        }

        private void FindMissileTarget()
        {
            potentialTargets.Clear();
            friendlyMissiles.Clear();

            foreach (var candidate in PhysicsManager.bodies)
            {
                if (candidate.faction != body.faction && (candidate.type == BodyType.Vessel || candidate.type == BodyType.Missile))
                {
                    potentialTargets[candidate] = 0;
                }
                if (candidate != body && candidate.faction == body.faction && candidate.type == BodyType.Missile)
                {
                    friendlyMissiles.Add(candidate);
                }
            }

            foreach (var missile in friendlyMissiles)
            {
                var missileTarget = missile.GetComponent<Vessel>()?.targetBody;
                if (missileTarget != null && potentialTargets.ContainsKey(missileTarget))
                {
                    potentialTargets[missileTarget]++;
                }
            }

            if (potentialTargets.Count == 0) { return; }

            Body bestTarget = null;
            float bestScore = float.MinValue;

            foreach (var target in potentialTargets)
            {
                float score = EvaluateMissileTargetScore(target.Key, target.Value);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestTarget = target.Key;
                }
            }

            if (bestTarget != null)
            {
                targetBody = bestTarget;
                targetMover = targetBody.GetComponent<Mover>();
            }
        }

        private void Inputs()
        {
            hasInputs = false;

            if (Input.GetKey(KeyCode.Mouse0))
            {
                hasInputs = true;
                fireLinearGun = true;
            }
            else
            {
                fireLinearGun = false;
            }

            if (Input.GetKey(KeyCode.Space))
            {
                hasInputs = true;
                fireMissile = true;
            }
            else
            {
                fireMissile = false;
            }

            if (Input.GetKey(KeyCode.Mouse1))
            {
                hasInputs = true;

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
                    mover.mainEngine = !mover.mainEngine;
                }
            }

            if (Input.GetKey(KeyCode.LeftShift))
            {
                holdTimer += Time.deltaTime;
                if (holdTimer >= holdTime && !isHolding)
                {
                    isHolding = true;
                    mover.mainThruster.acceleration = 100;
                    mover.mainThruster.Calculate(body.bodyData.mass);
                    mover.mainEngine = true;
                }
            }

            if (Input.GetKeyUp(KeyCode.LeftShift))
            {
                if (isHolding)
                {
                    holdTimer = 0f;
                    isHolding = false;
                    mover.mainThruster.acceleration = 10;
                    mover.mainThruster.Calculate(body.bodyData.mass);
                    mover.mainEngine = false;
                }
            }

            bool wKey = Input.GetKey(KeyCode.W);
            bool sKey = Input.GetKey(KeyCode.S);

            if (wKey)
            {
                hasInputs = true;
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
                hasInputs = true;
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
                hasInputs = true;
                mover.translation.x = 1;
            }
            if (aKey)
            {
                hasInputs = true;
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
                hasInputs = true;
                mover.translation.y = 1;
            }
            if (fKey)
            {
                hasInputs = true;
                mover.translation.y = -1;
            }
            if ((!rKey && !fKey) || (rKey && fKey))
            {
                mover.translation.y = 0;
            }
        }

        [System.Serializable]
        public class HealthEvent
        {
            public bool always;
            [Range(0, 100)]
            public int healthPercentage;
            public UnityEvent events;
        }
    }
}