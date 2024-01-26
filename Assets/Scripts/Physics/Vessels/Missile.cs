using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Decel
{
    [RequireComponent(typeof(Mover))]
    public class Missile : MonoBehaviour
    {
        public Body launcherBody;
        public Body target;
        [SerializeField] private Mover targetMover;
        private Mover mover;
        private Body body;
        [SerializeField] private Vector3 targetVector;
        [SerializeField] private Vector3 targetVectorNormal;
        [SerializeField] private Vector3 relVel;
        [SerializeField] private Vector3 relVelNrm;
        [SerializeField] private float relVelMag;
        [SerializeField] public float timeToHit;
        [SerializeField] private Vector3 lead;
        [SerializeField] private Vector3 interceptVector;
        [SerializeField] private float accuracy;
        [SerializeField] private bool drift;
        [SerializeField] public float maxAcceleration;
        [SerializeField] private Vector3 rcs;
        [SerializeField] private bool interceptor;
        [SerializeField] private bool selfDestruct;
        [SerializeField] private float selfDestructTimer;

        private void Awake()
        {
            body = GetComponent<Body>();
            mover = GetComponent<Mover>();
        }

        public void FindClosestTarget()
        {
            if (interceptor == true)
            {
                List<Tuple<Vector3, Missile>> tuples = new List<Tuple<Vector3, Missile>>();

                for (int i = 0; i < PhysicsManager.bodies.Count; i++)
                {
                    if (PhysicsManager.bodies[i].TryGetComponent<Missile>(out Missile missile))
                    {
                        if (missile == this) { continue; }
                        if (missile.launcherBody == launcherBody) { continue; }
                        // is launched by friendly

                        tuples.Add(new Tuple<Vector3, Missile>(PhysicsManager.bodies[i].transform.position, missile));
                    }
                }

                tuples = tuples.OrderBy(j => (body.transform.position - j.Item1).sqrMagnitude).ToList();

                if (tuples.Count > 0)
                {
                    target = tuples[0].Item2.body;
                    if (target != null)
                    {
                        targetMover = target.GetComponent<Mover>();
                    }
                }
            }
            else
            {
                List<Tuple<Vector3, Vessel>> tuples = new List<Tuple<Vector3, Vessel>>();

                for (int i = 0; i < PhysicsManager.bodies.Count; i++)
                {
                    if (PhysicsManager.bodies[i].TryGetComponent<Vessel>(out Vessel vessel))
                    {
                        if (vessel.body == launcherBody) { continue; }
                        // is launched by friendly

                        tuples.Add(new Tuple<Vector3, Vessel>(PhysicsManager.bodies[i].transform.position, vessel));
                    }
                }

                tuples = tuples.OrderBy(j => (body.transform.position - j.Item1).sqrMagnitude).ToList();

                if (tuples.Count > 0)
                {
                    target = tuples[0].Item2.body;
                    if (target != null)
                    {
                        targetMover = target.GetComponent<Mover>();
                    }
                }
            }
        }

        public void FindTarget()
        {
            if (interceptor == true)
            {
                List<Tuple<Vector3, int, Missile>> tuples = new List<Tuple<Vector3, int, Missile>>();

                for (int i = 0; i < PhysicsManager.bodies.Count; i++)
                {
                    if (PhysicsManager.bodies[i].TryGetComponent<Missile>(out Missile missile))
                    {
                        if (missile == this) { continue; }
                        if (missile.launcherBody == launcherBody) { continue; }
                        // is launched by friendly

                        int amountIncoming = 0;
                        for (int l = 0; l < PhysicsManager.bodies.Count; l++)
                        {
                            if (PhysicsManager.bodies[l].TryGetComponent<Missile>(out Missile incomingMissile))
                            {
                                // optimize
                                if (incomingMissile.target == missile.body)
                                {
                                    amountIncoming++;
                                }
                            }
                        }

                        if ((body.transform.position - PhysicsManager.bodies[i].rigidbody.position).magnitude < 1000)
                        {
                            amountIncoming = 0;
                        }

                        tuples.Add(new Tuple<Vector3, int, Missile>(PhysicsManager.bodies[i].transform.position, amountIncoming, missile));
                    }
                }

                tuples = tuples.OrderBy(j => j.Item2).ThenBy(j => (body.transform.position - j.Item1).sqrMagnitude).ToList();

                if (tuples.Count > 0)
                {
                    target = tuples[0].Item3.body;
                    if (target != null)
                    {
                        targetMover = target.GetComponent<Mover>();
                    }
                }
            }
            else
            {
                FindClosestTarget();
            }
        }

        private void Update()
        {
            if (target == null)
            {
                FindClosestTarget();
            }

            if (selfDestruct == true)
            {
                selfDestructTimer -= Time.deltaTime;

                if (selfDestructTimer < 0)
                {
                    PhysicsManager.Instance.RemoveBody(body);
                    Destroy(gameObject);
                }
            }
        }

        private void FixedUpdate()
        {
            if (target == null || targetMover == null)
            {
                mover.mainEngine = false;
                mover.translation = Vector3.zero;
                return;
            }

            targetVector = target.rigidbody.position - body.rigidbody.position;
            relVel = body.rigidbody.velocity - target.rigidbody.velocity;
            relVelNrm = relVel.normalized;
            relVelMag = relVel.magnitude;
            maxAcceleration = mover.mainThruster.force / body.rigidbody.mass;

            // if (interceptor == false)
            // {
            timeToHit = SolveTime(targetVector.magnitude, maxAcceleration, Vector3.Dot(relVel, targetVector.normalized));
            lead = (-1f * relVelMag * timeToHit * relVelNrm) + (0.5f * Mathf.Pow(timeToHit, 2f) * (mover.acceleration - targetMover.acceleration));
            interceptVector = target.rigidbody.position + lead - body.rigidbody.position;
            // }
            // else
            // {
            //     Vector3 acceleration = transform.forward * maxAcceleration;
            //     Vector3 targetRelVel = target._rigidbody.velocity - body._rigidbody.velocity;

            //     timeToHit = ClosestTimeToCPA(targetVector, targetRelVel, targetMover.acceleration - acceleration, 60);
            //     interceptVector = PredictPosition(targetVector, targetRelVel, targetMover.acceleration - (acceleration * 0.5f), timeToHit);
            //     interceptVector = interceptVector.normalized;

            //     if (Vector3.Dot(interceptVector, targetVector.normalized) < 0)
            //     {
            //         interceptVector = targetVector.normalized;
            //     }
            // }
            targetVectorNormal = interceptVector.normalized;

            accuracy = Vector3.Dot(targetVectorNormal, relVelNrm);
            drift = accuracy > 0.99f && (Vector3.Dot(relVel, targetVectorNormal) > 1000);

            //rcs = Vector3.ProjectOnPlane(relVel, transform.forward) * 1f;

            mover.mainEngine = drift ? false : true;
            mover.targetRotation = Quaternion.LookRotation(targetVectorNormal, transform.up);
            mover.translation = rcs.normalized;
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

        private void OnCollisionEnter(Collision collision)
        {
            if (collision.relativeVelocity.magnitude > 50f)
            {
                PhysicsManager.Instance.RemoveBody(body);
                Destroy(gameObject);
            }
        }

        public float SolveTime(float distance, float acceleration, float vel)
        {
            float a = 0.5f * acceleration;
            float b = vel;
            float c = Mathf.Abs(distance) * -1f;
            float x = (-b + Mathf.Sqrt((b * b) - (4f * a * c))) / (2f * a);

            return x;
        }
    }
}
