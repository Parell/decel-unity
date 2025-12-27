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
        public float forceWeight = 1;
        public float torqueWeight = 3;
        public float dampingLambda = 1e-2f; // bigger is more stable, less accurate
        public int maxClampIters = 12;
        public float singularPivotEps = 1e-10f;
        public Vector3 positiveMaxTorque;
        public Vector3 negitiveMaxTorque;
        private float thrusterOcclusionDistance;
        // Only track scaled bodies of main thrusters and if sensors the only update based on main engines

        private Body body;
        private Rigidbody rb;

        private void Start()
        {
            body = GetComponent<Body>();
            rb = body.rb;
            targetRotation = transform.rotation;

            thrusters = GetComponentsInChildren<Thruster>().ToList();

            positiveMaxTorque = Vector3.zero;
            negitiveMaxTorque = Vector3.zero;
            for (int i = 0; i < thrusters.Count; i++)
            {
                var t = thrusters[i];
                t.position = transform.InverseTransformPoint(t.transform.position) - rb.centerOfMass;
                t.direction = transform.InverseTransformDirection(-t.transform.forward).normalized;

                Vector3 force = t.direction.normalized * t.maxThrust;
                Vector3 torque = Vector3.Cross(t.position, force);

                if (torque.x >= 0f) positiveMaxTorque.x += torque.x; else negitiveMaxTorque.x += -torque.x;
                if (torque.y >= 0f) positiveMaxTorque.y += torque.y; else negitiveMaxTorque.y += -torque.y;
                if (torque.z >= 0f) positiveMaxTorque.z += torque.z; else negitiveMaxTorque.z += -torque.z;
            }
        }

        private void FixedUpdate()
        {
            if (PhysicsManager.timeScale > 1) { return; }

            if (thrusters.Count == 0) return;

            torque = RotationController(1f, 1f, positiveMaxTorque, negitiveMaxTorque, 100f, 0);
            //force = transform.InverseTransformDirection(PositionController());

            //rb.AddTorque(torque, ForceMode.Force);
            //body.AddForce(transform.TransformVector(force));

            var throttles = new float[thrusters.Count];
            Allocate(force, transform.InverseTransformDirection(torque), throttles, forceWeight, torqueWeight, dampingLambda, maxClampIters, singularPivotEps);

            for (int i = 0; i < thrusters.Count; i++)
            {
                thrusters[i].throttle = throttles[i];
                var t = thrusters[i];
                Vector3 fBody = t.direction * (t.maxThrust * t.throttle);
                Vector3 fWorld = transform.TransformDirection(fBody);
                Vector3 pWorld = transform.TransformPoint(t.position + rb.centerOfMass);
                rb.AddForceAtPosition(fWorld, pWorld, ForceMode.Force);
            }
        }

        private Vector3 RotationController(
           float frequency,
           float damping,
           Vector3 maxTorquePosLocal,   // (+) local limits, positive magnitudes (Tx+,Ty+,Tz+)
           Vector3 maxTorqueNegLocal,   // (-) local limits, positive magnitudes (Tx-,Ty-,Tz-)
           float maxOmegaCoast,         // rad/s, scalar limit on |ω|
           float minTorque              // N*m, deadband on |τ|
       )
        {
            // --- Local helpers (kept inside one function) ---
            Vector3 QuaternionToRotationVector(Quaternion q)
            {
                // Normalize if needed
                float n = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
                if (Mathf.Abs(n - 1f) > 1e-3f && n > 1e-9f)
                {
                    float inv = 1f / n;
                    q.x *= inv; q.y *= inv; q.z *= inv; q.w *= inv;
                }

                // Enforce shortest arc for continuity
                if (q.w < 0f)
                {
                    q.x = -q.x; q.y = -q.y; q.z = -q.z; q.w = -q.w;
                }

                Vector3 v = new Vector3(q.x, q.y, q.z);
                float vMag = v.magnitude;

                // angle = 2*atan2(|v|, w)
                float angle = 2f * Mathf.Atan2(vMag, Mathf.Max(q.w, 1e-12f));

                // Small-angle: rotVec ≈ 2*v
                if (vMag < 1e-9f)
                    return 2f * v;

                return (v / vMag) * angle; // axis * angle (radians)
            }

            Vector3 MultiplyWorldInertia(Vector3 vWorld)
            {
                // I_world * v using inertiaTensor (diag) and inertiaTensorRotation (principal axes)
                Quaternion q = rb.rotation * rb.inertiaTensorRotation; // world <- principal inertia frame
                Vector3 vP = Quaternion.Inverse(q) * vWorld;           // to principal
                Vector3 IvP = Vector3.Scale(vP, rb.inertiaTensor);     // diag(I)*v
                return q * IvP;                                        // back to world
            }

            float EffectiveInertiaAboutWorldAxis(Vector3 axisWorldUnit)
            {
                Vector3 Iaxis = MultiplyWorldInertia(axisWorldUnit);
                return Vector3.Dot(axisWorldUnit, Iaxis);
            }

            float MaxTorqueProjectionAlongWorldDir(Vector3 dirWorldUnit)
            {
                // Max dot(τ_world, dir_world) given τ_local in [-neg, +pos] per component.
                Vector3 dLocal = rb.transform.InverseTransformDirection(dirWorldUnit);

                float px = Mathf.Abs(dLocal.x) * (dLocal.x >= 0f ? maxTorquePosLocal.x : maxTorqueNegLocal.x);
                float py = Mathf.Abs(dLocal.y) * (dLocal.y >= 0f ? maxTorquePosLocal.y : maxTorqueNegLocal.y);
                float pz = Mathf.Abs(dLocal.z) * (dLocal.z >= 0f ? maxTorquePosLocal.z : maxTorqueNegLocal.z);

                return px + py + pz;
            }

            float MaxBrakeTorqueAlongWorldDirFromThrusters(Vector3 dirWorldUnit)
            {
                float sum = 0f;
                for (int i = 0; i < thrusters.Count; i++)
                {
                    var t = thrusters[i];

                    // Full-throttle wrench in BODY
                    Vector3 fBody = t.direction.normalized * t.maxThrust;
                    Vector3 tauBody = Vector3.Cross(t.position, fBody);

                    // Convert torque to WORLD
                    Vector3 tauWorld = rb.transform.TransformDirection(tauBody);

                    float proj = Vector3.Dot(tauWorld, dirWorldUnit);
                    if (proj > 0f) sum += proj; // only fire thrusters that help this direction
                }
                return sum;
            }


            Vector3 FullTorqueInDirectionWorld(Vector3 desiredDirWorld)
            {
                // “Full send” inside local box to maximize projection along desiredDirWorld.
                if (desiredDirWorld.sqrMagnitude < 1e-12f) return Vector3.zero;

                Vector3 dWorld = desiredDirWorld.normalized;
                Vector3 dLocal = rb.transform.InverseTransformDirection(dWorld);

                Vector3 tauLocal = new Vector3(
                    dLocal.x >= 0f ? maxTorquePosLocal.x : -maxTorqueNegLocal.x,
                    dLocal.y >= 0f ? maxTorquePosLocal.y : -maxTorqueNegLocal.y,
                    dLocal.z >= 0f ? maxTorquePosLocal.z : -maxTorqueNegLocal.z
                );

                return rb.transform.TransformDirection(tauLocal);
            }

            Vector3 ClampTorqueToLocalBox(Vector3 torqueWorld)
            {
                Vector3 tLocal = rb.transform.InverseTransformDirection(torqueWorld);

                tLocal.x = Mathf.Clamp(tLocal.x, -maxTorqueNegLocal.x, maxTorquePosLocal.x);
                tLocal.y = Mathf.Clamp(tLocal.y, -maxTorqueNegLocal.y, maxTorquePosLocal.y);
                tLocal.z = Mathf.Clamp(tLocal.z, -maxTorqueNegLocal.z, maxTorquePosLocal.z);

                return rb.transform.TransformDirection(tLocal);
            }

            // --- Controller proper ---
            float kp = frequency * frequency;
            float kd = 2f * damping * frequency;

            // Error quaternion current -> target
            Quaternion qErr = targetRotation * Quaternion.Inverse(rb.rotation);

            // Rotation error as axis*angle (radians) in world space (dominant error axis)
            Vector3 rotVecWorld = QuaternionToRotationVector(qErr);
            float angleRad = rotVecWorld.magnitude;

            if (angleRad < 1e-6f)
                return Vector3.zero;

            Vector3 omegaWorld = rb.angularVelocity;
            float omegaMag = omegaWorld.magnitude;

            Vector3 omegaDir = (omegaMag > 1e-6f) ? (omegaWorld / omegaMag) : Vector3.zero;
            Vector3 brakeDirWorld = (omegaMag > 1e-6f) ? (-omegaDir) : Vector3.zero;

            // how much of the error is along the direction we're actually rotating
            float angleClosing = (omegaMag > 1e-6f) ? Mathf.Abs(Vector3.Dot(rotVecWorld, omegaDir)) : 0f;

            // braking capability along brakeDirWorld
            float I_brake = (omegaMag > 1e-6f) ? EffectiveInertiaAboutWorldAxis(omegaDir) : 1f;
            float maxBrakeTorqueAlong = (brakeDirWorld == Vector3.zero) ? 0f
                : MaxBrakeTorqueAlongWorldDirFromThrusters(brakeDirWorld);

            float alphaMax = maxBrakeTorqueAlong / Mathf.Max(I_brake, 1e-6f);

            // continuous-time stopping angle
            float idealBrakeAngle = (omegaMag * omegaMag) / (2f * Mathf.Max(alphaMax, 1e-6f));

            // discrete-time margin: you can "skip past" the window in one FixedUpdate
            float dt = Time.fixedDeltaTime;
            float stepMargin = omegaMag * dt;

            Vector3 wantedTorqueWorld;

            bool shouldCoast = false;

            if (maxBrakeTorqueAlong > 0f && angleClosing <= idealBrakeAngle + stepMargin)
            {
                Debug.Log("full brake");
                // request torque in the true max-brake direction
                wantedTorqueWorld = brakeDirWorld * maxBrakeTorqueAlong;
            }
            else
            {
                Vector3 alphaCmdWorld = kp * rotVecWorld - kd * omegaWorld;

                if (shouldCoast && Vector3.Dot(alphaCmdWorld, omegaWorld) > 0f)
                    wantedTorqueWorld = Vector3.zero;
                else
                    wantedTorqueWorld = ClampTorqueToLocalBox(MultiplyWorldInertia(alphaCmdWorld));
            }


            if (wantedTorqueWorld.magnitude < minTorque)
                return Vector3.zero;

            return wantedTorqueWorld;
        }

        private Vector3 PositionController()
        {
            return transform.forward.normalized * 0;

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
                Vector3 f = t.direction.normalized * t.maxThrust;         // N
                Vector3 tau = Vector3.Cross(t.position, f);              // N*m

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
                Vector3 f = t.direction.normalized * (t.maxThrust * u);
                Vector3 tau = Vector3.Cross(t.position, f);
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

