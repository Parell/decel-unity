using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Decel
{
    [RequireComponent(typeof(Mover))]
    public class Missile : MonoBehaviour, IDamageable
    {
        public Body target;
        [SerializeField] private Mover targetMover;
        private Mover mover;
        private Projectile projectile;
        public Body body;
        [SerializeField] private Vector3 targetVector;
        [SerializeField] private Vector3 targetVectorNormal;
        [SerializeField] public float timeToHit;
        [SerializeField] private Vector3 interceptVector;
        [SerializeField] private bool drift;
        [SerializeField] public float maxAcceleration;
        public bool interceptor;
        [SerializeField] private bool selfDestruct;
        [SerializeField] private float selfDestructTimer;
        [SerializeField] private int health;
        public int Health { get; set; }
        public int MaxHealth { get; set; }

        private void Awake()
        {
            body = GetComponent<Body>();
            mover = GetComponent<Mover>();
            projectile = GetComponent<Projectile>();

            MaxHealth = health;
        }

        private void OnEnable()
        {
            ResetHealth();
        }

        public void FindTarget()
        {
            List<(Vector3 position, Body body)> data = new List<(Vector3 position, Body body)>();

            foreach (var body in PhysicsManager.bodies)
            {
                if (body.bodyData.type == BodyType.Vessel)
                {
                    //if (body == projectile.firedFrom) { continue; }

                    data.Add((body.rb.position, body));
                }
            }

            data = data.OrderBy(i => (body.rb.position - i.position).sqrMagnitude).ToList();

            if (data.Count > 0)
            {
                target = data[0].body;
                if (target != null)
                {
                    targetMover = target.GetComponent<Mover>();
                }
            }
        }

        private void FixedUpdate()
        {
            if (selfDestruct == true)
            {
                selfDestructTimer -= Time.fixedDeltaTime;

                if (selfDestructTimer < 0)
                {
                    PhysicsManager.Instance.RemoveBody(body);
                    Destroy(gameObject);
                }
            }

            if (target == null)
            {
                if (Time.frameCount % 10 == 0)
                {
                    FindTarget();
                }

                mover.mainEngine = false;
                mover.translation = Vector3.zero;
                return;
            }

            targetVector = target.rb.position - body.rb.position;
            maxAcceleration = mover.mainThruster.force / body.rb.mass;
            Vector3 acceleration = transform.forward * maxAcceleration;
            Vector3 targetRelVel = target.rb.velocity - body.rb.velocity;

            timeToHit = ClosestTimeToCPA(targetVector, targetRelVel, targetMover.acceleration - acceleration, 60f);
            interceptVector = PredictPosition(targetVector, targetRelVel, targetMover.acceleration - (acceleration * 0.5f), timeToHit);
            interceptVector = interceptVector.normalized;

            if (Vector3.Dot(interceptVector, targetVector.normalized) < 0)
            {
                interceptVector = targetVector.normalized;
            }

            targetVectorNormal = interceptVector.normalized;

            // Nothing between missile and the target
            drift = Physics.Raycast(transform.position, targetVector.normalized, MathExtentions.FastMagnitude(targetVector) * 0.9f);

            mover.mainEngine = !drift;
            mover.targetRotation = Quaternion.LookRotation(targetVectorNormal, transform.up);

            // public Vector3 GetAirToAirTargetModular(Vector3 targetPosition, Vector3 targetVelocity, Vector3 targetAcceleration, out float timeToImpact)
            // {
            //     float targetDistance = Vector3.Distance(targetPosition, body.rb.position);

            //     //Basic lead time calculation
            //     Vector3 currVel = body.rb.velocity;
            //     timeToImpact = targetDistance / MathExtentions.FastMagnitude(targetVelocity - currVel);

            //     // Calculate time to CPA to determine target position
            //     float timeToCPA = TimeToCPA(targetPosition, targetVelocity, targetAcceleration, 16f);
            //     timeToImpact = (timeToCPA < 16f) ? timeToCPA : timeToImpact;
            //     // Ease in velocity from 16s to 8s, ease in acceleration from 8s to 2s using the logistic function to give smooth adjustments to target point.
            //     float easeAccel = Mathf.Clamp01(1.1f / (1f + Mathf.Exp(timeToCPA - 5f)) - 0.05f);
            //     float easeVel = Mathf.Clamp01(2f - timeToCPA / 8f);
            //     return PredictPosition(targetPosition, targetVelocity * easeVel, targetAcceleration * easeAccel, timeToCPA + Time.fixedDeltaTime); // Compensate for the off-by-one frame issue.
            // }
        }

        public float ClosestTimeToCPA(Vector3 relPosition, Vector3 relVelocity, Vector3 relAcceleration, float maxTime)
        {
            float A = Vector3.Dot(relAcceleration, relAcceleration) / 2f;
            float B = Vector3.Dot(relVelocity, relAcceleration) * 3f / 2f;
            float C = Vector3.Dot(relVelocity, relVelocity) + Vector3.Dot(relPosition, relAcceleration);
            float D = Vector3.Dot(relPosition, relVelocity);
            if (A == 0) // Not actually a cubic. Relative acceleration is zero, so return the much simpler linear timeToCPA.
            {
                return Mathf.Clamp(-Vector3.Dot(relPosition, relVelocity) / relVelocity.sqrMagnitude, 0f, maxTime);
            }
            float D0 = (B * B) - (3f * A * C);
            float D1 = (2 * B * B * B) - (9f * A * B * C) + (27f * A * A * D);
            float E = (D1 * D1) - (4f * D0 * D0 * D0); // = -27*A^2*discriminant
                                                       // float discriminant = 18f * A * B * C * D - 4f * Mathf.Pow(B, 3f) * D + Mathf.Pow(B, 2f) * Mathf.Pow(C, 2f) - 4f * A * Mathf.Pow(C, 3f) - 27f * Mathf.Pow(A, 2f) * Mathf.Pow(D, 2f);
            if (E > 0)
            { // Single solution (E is positive)
                float F = (D1 + (Mathf.Sign(D1) * Mathf.Sqrt(E))) / 2f;
                float G = Mathf.Sign(F) * Mathf.Pow(Mathf.Abs(F), 1f / 3f);
                float time = -1f / 3f / A * (B + G + (D0 / G));
                return Mathf.Clamp(time, 0f, maxTime);
            }
            else if (E < 0)
            { // Triple solution (E is negative)
                float F_real = D1 / 2f;
                float F_imag = Mathf.Sign(D1) * Mathf.Sqrt(-E) / 2f;
                float F_abs = Mathf.Sqrt((F_real * F_real) + (F_imag * F_imag));
                float F_ang = Mathf.Atan2(F_imag, F_real);
                float G_abs = Mathf.Pow(F_abs, 1f / 3f);
                float G_ang = F_ang / 3f;
                float time = -1f;
                for (int i = 0; i < 3; ++i)
                {
                    float G = G_abs * Mathf.Cos(G_ang + (2f * i * Mathf.PI / 3f));
                    float t = -1f / 3f / A * (B + G + (D0 * G / G_abs / G_abs));
                    if (t > 0f && Mathf.Sign(Vector3.Dot(relVelocity, relVelocity) + Vector3.Dot(relPosition, relAcceleration) + (3f * t * Vector3.Dot(relVelocity, relAcceleration)) + (3f / 2f * t * t * Vector3.Dot(relAcceleration, relAcceleration))) > 0)
                    { // It's a minimum and in the future.
                        if (time < 0f || t < time) // Update the closest time.
                            time = t;
                    }
                }
                return Mathf.Clamp(time, 0f, maxTime);
            }
            else
            { // Repeated root
                if (Mathf.Abs((B * B) - (2f * A * C)) < 1e-7)
                { // A triple-root.
                    return Mathf.Clamp(-B / 3f / A, 0f, maxTime);
                }
                else
                { // Double root and simple root.
                    return Mathf.Clamp(Mathf.Max(((9f * A * D) - (B * C)) / 2 / ((B * B) - (3f * A * C)), ((4f * A * B * C) - (9f * A * A * D) - (B * B * B)) / A / ((B * B) - (3f * A * C))), 0f, maxTime);
                }
            }
        }

        public Vector3 PredictPosition(Vector3 position, Vector3 velocity, Vector3 acceleration, float time)
        {
            return position + (velocity * time) + (0.5f * acceleration * Mathf.Pow(time, 2f));
        }

        public void ResetHealth()
        {
            Health = MaxHealth;
        }

        public void Damage(int amount)
        {
            if (Health != 0)
            {
                Health -= amount;
                Health = Mathf.Clamp(Health, 0, MaxHealth);

                if (Health <= 0)
                {
                    projectile.DestroyFromCollision();
                }
            }

            health = Health;
        }
    }
}
