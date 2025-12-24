using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Decel
{
    public class Mover : MonoBehaviour
    {
        //     public ThrusterParameters controlThruster;
        //     public ThrusterParameters mainThruster;
        public Vector3 translation;
        public int mainEngine;
        [SerializeField] private Quaternion rotation;
        public Quaternion targetRotation;

        public Vector3 force;
        public Vector3 torque;
        public Vector3 acceleration;
        private Vector3 lastVelocity;

        public List<Thruster> thrusters = new List<Thruster>();
        public float forceWeight = 1;      // e.g. 1.0
        public float torqueWeight = 3;     // e.g. 3.0 (prioritize aim/attitude)
        public float dampingLambda = 1e-2f;    // e.g. 1e-3 to 1e-1 (bigger = more stable, less accurate)
        public int maxClampIters = 12;      // e.g. 12
        public float singularPivotEps = 1e-10f; // e.g. 1e-8
        private float thrusterOcclusionDistance;
        //     private Vector3 lastPositionError;
        //     private Vector3 targetVector;
        //     private Vector3 interceptVector;
        //     private float timeToHit;
        //     private float maxAcceleration;
        //     private float t;

        // Only track scaled bodies of main thrusters and if sensors the only update based on main engines

        private Body body;
        private Rigidbody rb;
        private Transform cameraTransform;
        public Vector3 pos;
        public Vector3 neg;

        private void Start()
        {
            body = GetComponent<Body>();
            rb = body.rb;
            cameraTransform = Camera.main.transform;
            targetRotation = transform.rotation;

            thrusters = GetComponentsInChildren<Thruster>().ToList();

            // If your thruster positions are stored in local space NOT relative to COM,
            // you must subtract rb.centerOfMass (local) each frame:
            Vector3 comLocal = rb.centerOfMass;
            pos = Vector3.zero; // +axis capability
            neg = Vector3.zero; // -axis capability (stored as positive magnitudes)
            for (int i = 0; i < thrusters.Count; i++)
            {
                var t = thrusters[i];
                // If already relative-to-COM, remove this line.
                t.posBody = transform.InverseTransformPoint(t.transform.position) - comLocal;
                t.dirBody = transform.InverseTransformDirection(-t.transform.forward).normalized;

                // IMPORTANT: dirBody must be THRUST direction, not plume direction.
                // If plume is +forward, thrust dirBody should already be -forward.
                Vector3 f = t.dirBody.normalized * t.maxThrust;   // N at u=1
                Vector3 tau = Vector3.Cross(t.posBody, f);        // N*m at u=1

                if (tau.x >= 0f) pos.x += tau.x; else neg.x += -tau.x;
                if (tau.y >= 0f) pos.y += tau.y; else neg.y += -tau.y;
                if (tau.z >= 0f) pos.z += tau.z; else neg.z += -tau.z;
            }
        }

        private void FixedUpdate()
        {
            if (PhysicsManager.timeScale > 1) { return; }

            if (thrusters.Count == 0) return;

            torque = transform.InverseTransformDirection(RotationController(3, 1, neg, pos, 10f, 1f));
            force = transform.InverseTransformDirection(PositionController());

            //rb.AddTorque(torque, ForceMode.Force);
            //body.AddForce(transform.TransformVector(force));

            var throttles = new float[thrusters.Count];
            Allocate(force, torque, throttles, forceWeight, torqueWeight, dampingLambda, maxClampIters, singularPivotEps);

            for (int i = 0; i < thrusters.Count; i++)
            {
                thrusters[i].throttle = throttles[i];
                var t = thrusters[i];
                Vector3 fBody = t.dirBody * (t.maxThrust * t.throttle);
                Vector3 fWorld = transform.TransformDirection(fBody);
                // thruster pos in local: COM-relative (t.posBody) -> world
                Vector3 pWorld = transform.TransformPoint(t.posBody + rb.centerOfMass);
                rb.AddForceAtPosition(fWorld, pWorld, ForceMode.Force);
            }
        }

        private Vector3 RotationController(float frequency, float damping, Vector3 negmaxTorque, Vector3 posmaxTorque, float minTorque, float maxOmegaCoast = Mathf.Infinity)
        {
            // Multiply a world-space angular acceleration by the rigidbody's WORLD inertia tensor
            // to get the required world-space torque: tau = I_world * alpha_world
            Vector3 WorldInertiaMul(Vector3 alphaWorld)
            {
                // Inertia tensor is diagonal in the "inertia frame" defined by (rb.rotation * rb.inertiaTensorRotation)
                Quaternion inertiaWorld = rb.rotation * rb.inertiaTensorRotation;
                // Move alpha into inertia frame, scale by diagonal inertia, move back
                Vector3 aInertia = Quaternion.Inverse(inertiaWorld) * alphaWorld;
                Vector3 IaInertia = new Vector3(aInertia.x * rb.inertiaTensor.x, aInertia.y * rb.inertiaTensor.y, aInertia.z * rb.inertiaTensor.z);
                return inertiaWorld * IaInertia;
            }

            float kp = frequency * frequency;
            float kd = 2f * damping * frequency;
            Quaternion quaternionError = targetRotation * Quaternion.Inverse(rb.rotation);
            if (quaternionError.w < 0f) { quaternionError = new Quaternion(-quaternionError.x, -quaternionError.y, -quaternionError.z, -quaternionError.w); }

            // quaternion error to a rotation vector (axis * angle in radians)
            quaternionError.ToAngleAxis(out float angleDeg, out Vector3 axis);
            if (axis.sqrMagnitude < 1e-12f || angleDeg < 1e-6f) { return Vector3.zero; }
            axis.Normalize();
            var rotVec = axis * angleDeg * Mathf.Deg2Rad;
            var omega = rb.angularVelocity;
            var command = kp * rotVec - kd * omega;

            // coast limiter
            if (omega.magnitude > maxOmegaCoast && Vector3.Dot(command, omega) > 0f) { return Vector3.zero; }

            // angular acceleration to torque using inertia tensor
            Vector3 torque = WorldInertiaMul(command);

            torque.x = Mathf.Clamp(torque.x, -negmaxTorque.x, posmaxTorque.x);
            torque.y = Mathf.Clamp(torque.y, -negmaxTorque.y, posmaxTorque.y);
            torque.z = Mathf.Clamp(torque.z, -negmaxTorque.z, posmaxTorque.z);

            if (minTorque > 0f && torque.magnitude < minTorque) { return Vector3.zero; }

            return torque;
        }

        private Vector3 PositionController()
        {
            return Vector3.forward * 100;

            // float maxForce = 50f;
            // float minForce = 1f;
            // float vCoast = 100f;
            // float zeta2 = 1f;
            // float wn2 = 2f;
            // float kp2 = wn2 * wn2;
            // float kd2 = 2f * zeta2 * wn2;

            // //body.rb.position - targetPosition
            // Vector2 deltaPos = translation;
            // Vector2 v = body.rb.velocity;

            // float m = body.rb.mass;
            // float maxAccel = maxForce / m;
            // float idealBrakePositionDistance = v.sqrMagnitude / (2f * maxAccel);

            // if (deltaPos.magnitude <= idealBrakePositionDistance) { wantedForce = -v.normalized * maxForce; }
            // else if (deltaPos.magnitude > idealBrakePositionDistance && v.magnitude < vCoast)
            // {
            //     Vector2 aCmd = kp2 * deltaPos - kd2 * v;
            //     wantedForce = Vector2.ClampMagnitude(m * aCmd, maxForce);
            // }
            // else { wantedForce = Vector2.zero; }

            // if (wantedForce.magnitude < minForce) { wantedForce = Vector2.zero; }
        }

        public void Allocate(
       Vector3 forceCmdBody,
       Vector3 torqueCmdBody,
       float[] throttlesOut, float forceWeight, float torqueWeight, float dampingLambda, int maxClampIters, float singularPivotEps)
        {

            int n = thrusters.Count;
            if (throttlesOut == null || throttlesOut.Length != n)
                throw new ArgumentException("throttlesOut must be allocated to thrusters.Count");

            // Build weighted b (6)
            // b = [F; T] in body frame
            float wf = Mathf.Max(0f, forceWeight);
            float wt = Mathf.Max(0f, torqueWeight);

            float[] b = new float[6];
            b[0] = forceCmdBody.x * wf;
            b[1] = forceCmdBody.y * wf;
            b[2] = forceCmdBody.z * wf;
            b[3] = torqueCmdBody.x * wt;
            b[4] = torqueCmdBody.y * wt;
            b[5] = torqueCmdBody.z * wt;

            // Precompute A columns (each is 6 floats) in weighted space.
            // Column i = [Fi; Ti] for throttle=1, then apply row weights.
            float[][] Acol = new float[n][];
            for (int i = 0; i < n; i++)
            {
                var t = thrusters[i];
                Vector3 f = t.dirBody.normalized * t.maxThrust;         // N
                Vector3 tau = Vector3.Cross(t.posBody, f);              // N*m

                float[] c = new float[6];
                c[0] = f.x * wf;
                c[1] = f.y * wf;
                c[2] = f.z * wf;
                c[3] = tau.x * wt;
                c[4] = tau.y * wt;
                c[5] = tau.z * wt;
                Acol[i] = c;
            }

            // Active-set bounded solve:
            // Keep a residual bRes; clamp offenders and subtract their contribution.
            for (int i = 0; i < n; i++) throttlesOut[i] = 0f;

            float[] bRes = (float[])b.Clone();
            bool[] isFixed = new bool[n];
            float[] fixedU = new float[n];

            // Start with all thrusters active.
            List<int> active = new List<int>(n);
            for (int i = 0; i < n; i++) active.Add(i);

            int clampIters = 0;
            while (clampIters++ < Mathf.Max(1, maxClampIters))
            {
                // Solve for active set: u_active = A^T (A A^T + λI)^-1 bRes
                if (active.Count == 0)
                    break;

                if (!SolveActiveSet(Acol, active, bRes, dampingLambda, singularPivotEps, out float[] uActive))
                {
                    // If singular, increase damping effect by falling back to zero for remaining active
                    // (best-effort; your controller will compensate).
                    foreach (int idx in active) throttlesOut[idx] = isFixed[idx] ? fixedU[idx] : 0f;
                    FinalizeOutputs(n, isFixed, fixedU, throttlesOut);
                    return;
                }

                // Write tentative solution into throttlesOut for active ones
                for (int k = 0; k < active.Count; k++)
                {
                    int idx = active[k];
                    throttlesOut[idx] = uActive[k];
                }

                // Check bounds; clamp the single worst violator per iteration (more stable).
                int worstIdx = -1;
                float worstAmount = 0f; // magnitude of violation
                float clampValue = 0f;

                foreach (int idx in active)
                {
                    float u = throttlesOut[idx];
                    if (u < 0f)
                    {
                        float amt = -u;
                        if (amt > worstAmount) { worstAmount = amt; worstIdx = idx; clampValue = 0f; }
                    }
                    else if (u > 1f)
                    {
                        float amt = u - 1f;
                        if (amt > worstAmount) { worstAmount = amt; worstIdx = idx; clampValue = 1f; }
                    }
                }

                if (worstIdx == -1)
                {
                    // All active are within bounds => done.
                    break;
                }

                // Clamp worstIdx, move from active to fixed.
                isFixed[worstIdx] = true;
                fixedU[worstIdx] = clampValue;

                // Update residual: bRes = bRes - Acol[worstIdx] * clampValue
                SubScaled6(bRes, Acol[worstIdx], clampValue);

                // Remove from active
                active.Remove(worstIdx);
            }

            // Commit final: fixed + active (clamped to bounds for safety)
            FinalizeOutputs(n, isFixed, fixedU, throttlesOut);
        }

        /// <summary>
        /// Computes achieved wrench (BODY frame) for debugging: sum(Acol * u), returning unweighted [F;T].
        /// </summary>
        public static void ComputeAchievedWrench(
            IReadOnlyList<Thruster> thrusters,
            float[] throttles,
            out Vector3 forceBody,
            out Vector3 torqueBody)
        {
            Vector3 F = Vector3.zero;
            Vector3 T = Vector3.zero;

            for (int i = 0; i < thrusters.Count; i++)
            {
                float u = Mathf.Clamp01(throttles[i]);
                var t = thrusters[i];
                Vector3 f = t.dirBody.normalized * (t.maxThrust * u);
                Vector3 tau = Vector3.Cross(t.posBody, f);
                F += f;
                T += tau;
            }

            forceBody = F;
            torqueBody = T;
        }

        private static bool SolveActiveSet(
            float[][] Acol,
            List<int> active,
            float[] bRes,
            float lambda,
            float pivotEps,
            out float[] uActive
            )
        {
            // Build G = Sum_i (a_i a_i^T) + λI  where a_i is 6x1 column for active thruster i.
            // Then x = G^-1 bRes, and u_i = a_i^T x.
            float[] G = new float[36];   // row-major 6x6
            for (int r = 0; r < 36; r++) G[r] = 0f;

            for (int k = 0; k < active.Count; k++)
            {
                float[] a = Acol[active[k]];
                // outer product a a^T into G
                for (int r = 0; r < 6; r++)
                {
                    float ar = a[r];
                    int baseIdx = r * 6;
                    G[baseIdx + 0] += ar * a[0];
                    G[baseIdx + 1] += ar * a[1];
                    G[baseIdx + 2] += ar * a[2];
                    G[baseIdx + 3] += ar * a[3];
                    G[baseIdx + 4] += ar * a[4];
                    G[baseIdx + 5] += ar * a[5];
                }
            }

            float lam = Mathf.Max(0f, lambda);
            for (int d = 0; d < 6; d++) G[d * 6 + d] += lam;

            // Invert G (6x6)
            float[] invG = new float[36];
            if (!Invert6x6(G, invG, pivotEps))
            {
                uActive = Array.Empty<float>();
                return false;
            }

            // x = invG * bRes
            float[] x = new float[6];
            Mul6x6_6(invG, bRes, x);

            // uActive[k] = a_i^T x
            uActive = new float[active.Count];
            for (int k = 0; k < active.Count; k++)
            {
                float[] a = Acol[active[k]];
                uActive[k] = Dot6(a, x);
            }

            return true;
        }

        private static void FinalizeOutputs(int n, bool[] isFixed, float[] fixedU, float[] throttlesOut)
        {
            for (int i = 0; i < n; i++)
            {
                float u = isFixed[i] ? fixedU[i] : throttlesOut[i];
                throttlesOut[i] = Mathf.Clamp01(u);
            }
        }

        private static float Dot6(float[] a, float[] b)
        {
            return a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3] + a[4] * b[4] + a[5] * b[5];
        }

        private static void SubScaled6(float[] dst, float[] vec, float scale)
        {
            dst[0] -= vec[0] * scale;
            dst[1] -= vec[1] * scale;
            dst[2] -= vec[2] * scale;
            dst[3] -= vec[3] * scale;
            dst[4] -= vec[4] * scale;
            dst[5] -= vec[5] * scale;
        }

        private static void Mul6x6_6(float[] m6x6, float[] v6, float[] out6)
        {
            for (int r = 0; r < 6; r++)
            {
                int i = r * 6;
                out6[r] =
                    m6x6[i + 0] * v6[0] +
                    m6x6[i + 1] * v6[1] +
                    m6x6[i + 2] * v6[2] +
                    m6x6[i + 3] * v6[3] +
                    m6x6[i + 4] * v6[4] +
                    m6x6[i + 5] * v6[5];
            }
        }

        /// <summary>
        /// Gauss-Jordan inversion for 6x6, row-major.
        /// Returns false if singular/near-singular.
        /// </summary>
        private static bool Invert6x6(float[] m, float[] invOut, float pivotEps)
        {
            // Augment [m | I] and reduce to [I | inv]
            float[,] a = new float[6, 12];

            for (int r = 0; r < 6; r++)
            {
                for (int c = 0; c < 6; c++)
                    a[r, c] = m[r * 6 + c];

                for (int c = 0; c < 6; c++)
                    a[r, 6 + c] = (c == r) ? 1f : 0f;
            }

            for (int col = 0; col < 6; col++)
            {
                // Pivot (partial pivoting)
                int pivotRow = col;
                float pivotAbs = Mathf.Abs(a[pivotRow, col]);
                for (int r = col + 1; r < 6; r++)
                {
                    float v = Mathf.Abs(a[r, col]);
                    if (v > pivotAbs) { pivotAbs = v; pivotRow = r; }
                }

                if (pivotAbs <= pivotEps)
                    return false;

                if (pivotRow != col)
                {
                    for (int c = 0; c < 12; c++)
                    {
                        float tmp = a[col, c];
                        a[col, c] = a[pivotRow, c];
                        a[pivotRow, c] = tmp;
                    }
                }

                // Normalize pivot row
                float piv = a[col, col];
                float invPiv = 1f / piv;
                for (int c = 0; c < 12; c++)
                    a[col, c] *= invPiv;

                // Eliminate other rows
                for (int r = 0; r < 6; r++)
                {
                    if (r == col) continue;
                    float factor = a[r, col];
                    if (Mathf.Abs(factor) < 1e-20f) continue;
                    for (int c = 0; c < 12; c++)
                        a[r, c] -= factor * a[col, c];
                }
            }

            // Extract inverse
            for (int r = 0; r < 6; r++)
                for (int c = 0; c < 6; c++)
                    invOut[r * 6 + c] = a[r, 6 + c];

            return true;
        }

        public void Ram(Body targetBody)
        {
            // var targetVector = targetBody.rb.position - body.rb.position;
            // maxAcceleration = mainThruster.force / body.rb.mass;
            // var acceleration = transform.forward * maxAcceleration;
            // var targetRelVel = targetBody.rb.velocity - body.rb.velocity;

            // targetMover.acceleration = (rb.velocity - lastVelocity) / Time.fixedDeltaTime;
            // targetMover.lastVelocity = rb.velocity;

            // timeToHit = ClosestTimeToCollision(targetVector, targetRelVel, targetMover.acceleration - acceleration, 30f);
            // interceptVector = PredictPosition(targetVector, targetRelVel, targetMover.acceleration - (acceleration * 0.5f), timeToHit).normalized;

            // if (Vector3.Dot(interceptVector, targetVector.normalized) < 0)
            // {
            //     interceptVector = targetVector.normalized;
            // }

            // mainEngine = true;
            // targetRotation = Quaternion.LookRotation(interceptVector.normalized, transform.up);
        }

        public static float ClosestTimeToCollision(Vector3 relitivePosition, Vector3 relitiveVelocity, Vector3 relitiveAcceleration, float maxTime)
        {
            float A = Vector3.Dot(relitiveAcceleration, relitiveAcceleration) / 2f;
            float B = Vector3.Dot(relitiveVelocity, relitiveAcceleration) * 3f / 2f;
            float C = Vector3.Dot(relitiveVelocity, relitiveVelocity) + Vector3.Dot(relitivePosition, relitiveAcceleration);
            float D = Vector3.Dot(relitivePosition, relitiveVelocity);
            if (A == 0) // Not actually a cubic. Relative acceleration is zero, so return the much simpler linear timeToCPA.
            {
                return Mathf.Clamp(-Vector3.Dot(relitivePosition, relitiveVelocity) / relitiveVelocity.sqrMagnitude, 0f, maxTime);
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
                    if (t > 0f && Mathf.Sign(Vector3.Dot(relitiveVelocity, relitiveVelocity) + Vector3.Dot(relitivePosition, relitiveAcceleration) + (3f * t * Vector3.Dot(relitiveVelocity, relitiveAcceleration)) + (3f / 2f * t * t * Vector3.Dot(relitiveAcceleration, relitiveAcceleration))) > 0)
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

        public static Vector3 PredictPosition(Vector3 position, Vector3 velocity, Vector3 acceleration, float time)
        {
            return position + (velocity * time) + (0.5f * acceleration * Mathf.Pow(time, 2f));
        }
    }
}

