using UnityEngine;

namespace Decel
{
    public class Mover : MonoBehaviour
    {
        public Quaternion targetRotation;
        public Vector3 targetPosition;
        public Vector3 targetVelocity;
        public int mainEngine;
        public float maxAcceleration;
        public float throttleBias;
        public bool useAutoMainEngine = true;
        private Vector3 force;
        private Vector3 torque;
        private Vector3 maxPositiveTorque;
        private Vector3 maxNegativeTorque;
        [HideInInspector] public Vector3 maxPositiveForce;
        [HideInInspector] public Vector3 maxNegativeForce;
        [SerializeField] private float rotationFrequency = 1;
        [SerializeField] private float rotationDamping = 1;
        [SerializeField] private float positionFrequency = 1;
        [SerializeField] private float positionDamping = 1;
        [SerializeField, Range(0f, 1f)] private float autoMainEngineOnThreshold = 0.15f;
        [SerializeField, Range(0f, 1f)] private float autoMainEngineOffThreshold = 0.05f;

        [SerializeField, Range(10f, 300f)] private int maxIterations = 100;
        private float tolerance = 1e-2f;
        private ThrusterEffect[] thrusters = new ThrusterEffect[0];
        private Body body;

        private void Start()
        {
            body = GetComponent<Body>();
            targetRotation = transform.rotation;
            targetPosition = Vector3.zero;
            targetVelocity = Vector3.zero;

            thrusters = GetComponentsInChildren<ThrusterEffect>();
            InitializeThrusters();
        }

        private void InitializeThrusters()
        {
            void AccumulateAxisLimits(ref Vector3 positive, ref Vector3 negative, Vector3 value)
            {
                if (value.x >= 0f) { positive.x += value.x; } else { negative.x += -value.x; }
                if (value.y >= 0f) { positive.y += value.y; } else { negative.y += -value.y; }
                if (value.z >= 0f) { positive.z += value.z; } else { negative.z += -value.z; }
            }

            maxPositiveTorque = Vector3.zero;
            maxNegativeTorque = Vector3.zero;
            maxPositiveForce = Vector3.zero;
            maxNegativeForce = Vector3.zero;
            float mainThrust = 0f;
            for (int i = 0; i < thrusters.Length; i++)
            {
                var thruster = thrusters[i];
                if (thruster.mainEngine)
                {
                    mainThrust += Mathf.Max(0f, thruster.maxThrust);
                    continue;
                }

                thruster.position = transform.InverseTransformPoint(thruster.transform.position) - body.rb.centerOfMass;
                thruster.direction = transform.InverseTransformDirection(-thruster.transform.forward).normalized;

                Vector3 force = thruster.direction.normalized * thruster.maxThrust;
                Vector3 torque = Vector3.Cross(thruster.position, force);

                AccumulateAxisLimits(ref maxPositiveForce, ref maxNegativeForce, force);
                AccumulateAxisLimits(ref maxPositiveTorque, ref maxNegativeTorque, torque);
            }

            float mass = body.rb ? Mathf.Max(0.01f, body.rb.mass) : 0.01f;
            maxAcceleration = mainThrust / mass;
        }

        private void FixedUpdate()
        {
            if (thrusters.Length == 0) { return; }

            torque = RotationController(rotationFrequency, rotationDamping, maxPositiveTorque, maxNegativeTorque);
            force = PositionController();

            AllocateGreedy(transform.InverseTransformDirection(force), transform.InverseTransformDirection(torque), body.bodyData.size, maxIterations, tolerance);

            foreach (var thruster in thrusters)
            {
                if (!thruster.mainEngine) { continue; }
                thruster.throttle = mainEngine / 2f;
                force += transform.forward * thruster.throttle * thruster.maxThrust;
            }

            body.AddTorque(torque);
            body.AddForce(force);
        }

        private Vector3 RotationController(float frequency, float damping, Vector3 maxPositiveTorque, Vector3 maxNegativeTorque, float angleEpsRad = 0.01f, float omegaEps = 0.01f)
        {
            Vector3 TorqueFromAngularAccelWithSaturation(Vector3 angularAccelWorld)
            {
                Quaternion rotInertiaWorld = body.rb.rotation * body.rb.inertiaTensorRotation;
                Vector3 torque = Quaternion.Inverse(rotInertiaWorld) * angularAccelWorld;
                torque.Scale(body.rb.inertiaTensor);
                torque = rotInertiaWorld * torque;
                Vector3 torqueBody = Quaternion.Inverse(body.rb.rotation) * torque;

                float s = 1f;
                void Axis(float u, float pos, float neg)
                {
                    if (u > 0f) s = Mathf.Min(s, pos / u);
                    else if (u < 0f) s = Mathf.Min(s, neg / -u);
                }

                Axis(torqueBody.x, maxPositiveTorque.x, maxNegativeTorque.x);
                Axis(torqueBody.y, maxPositiveTorque.y, maxNegativeTorque.y);
                Axis(torqueBody.z, maxPositiveTorque.z, maxNegativeTorque.z);

                torqueBody *= Mathf.Clamp01(s);
                return body.rb.rotation * torqueBody;
            }

            Quaternion error = targetRotation * Quaternion.Inverse(body.rb.rotation);
            if (error.w < 0f) { error.x = -error.x; error.y = -error.y; error.z = -error.z; error.w = -error.w; }

            float invN = 1f / Mathf.Sqrt(error.x * error.x + error.y * error.y + error.z * error.z + error.w * error.w);
            error.x *= invN; error.y *= invN; error.z *= invN; error.w *= invN;

            Vector3 v = new Vector3(error.x, error.y, error.z);
            float sinHalf = v.magnitude;

            Vector3 angleErrorWorld;
            if (sinHalf > 1e-6f)
            {
                float angle = 2f * Mathf.Atan2(sinHalf, error.w);
                angleErrorWorld = v * (angle / sinHalf);
            }
            else
            {
                angleErrorWorld = 2f * v;
            }

            Vector3 omega = body.bodyData.angularVelocity;

            if (angleErrorWorld.sqrMagnitude < angleEpsRad * angleEpsRad && omega.sqrMagnitude < omegaEps * omegaEps)
            {
                return Vector3.zero;
            }

            float kp = frequency * frequency;
            float kd = 2f * frequency * damping;
            float dt = PhysicsManager.deltaTime;
            float g = 1f / (1f + kd * dt + kp * dt * dt);
            float ksg = kp * g;
            float kdg = (kd + kp * dt) * g;

            Vector3 accelPD = ksg * angleErrorWorld - kdg * omega;

            return TorqueFromAngularAccelWithSaturation(accelPD);
        }

        private Vector3 PositionController()
        {
            if (body == null) { body = GetComponent<Body>(); }
            if (body == null || body.rb == null) { return Vector3.zero; }

            float kp = positionFrequency * positionFrequency;
            float kd = 2f * positionFrequency * positionDamping;
            float dt = PhysicsManager.deltaTime;
            float g = 1f / (1f + kd * dt + kp * dt * dt);
            float ksg = kp * g;
            float kdg = (kd + kp * dt) * g;
            float mainMass = Mathf.Max(body.rb.mass, 1e-6f);
            Vector3 Pt0 = body.rb.position;
            Vector3 Vt0 = body.rb.velocity;
            Vector3 desiredPosition = Pt0 + transform.TransformDirection(targetPosition);
            Vector3 desiredVelocity = Vt0 + transform.TransformDirection(targetVelocity);
            Vector3 desiredForce = ((desiredPosition - Pt0) * ksg + (desiredVelocity - Vt0) * kdg) * mainMass;
            Vector3 desiredForceLocal = transform.InverseTransformDirection(desiredForce);

            Vector3 clampedForceLocal = new Vector3(
                desiredForceLocal.x > 0f ? Mathf.Min(desiredForceLocal.x, Mathf.Max(0f, maxPositiveForce.x)) : Mathf.Max(desiredForceLocal.x, -Mathf.Max(0f, maxNegativeForce.x)),
                desiredForceLocal.y > 0f ? Mathf.Min(desiredForceLocal.y, Mathf.Max(0f, maxPositiveForce.y)) : Mathf.Max(desiredForceLocal.y, -Mathf.Max(0f, maxNegativeForce.y)),
                desiredForceLocal.z > 0f ? Mathf.Min(desiredForceLocal.z, Mathf.Max(0f, maxPositiveForce.z)) : Mathf.Max(desiredForceLocal.z, -Mathf.Max(0f, maxNegativeForce.z)));

            if (useAutoMainEngine)
            {
                float forwardCommand = desiredForceLocal.z / mainMass / Mathf.Max(1f, maxAcceleration);
                if (forwardCommand > autoMainEngineOnThreshold)
                {
                    mainEngine = (forwardCommand > 0.6f || throttleBias > 0.75f) ? 2 : 1;
                }
                else if (forwardCommand < autoMainEngineOffThreshold)
                {
                    mainEngine = 0;
                }
            }

            return transform.TransformDirection(clampedForceLocal);
        }

        private struct Wrench6
        {
            public Vector3 F;
            public Vector3 Tau;
            public static Wrench6 operator +(Wrench6 a, Wrench6 b) => new Wrench6() { F = a.F + b.F, Tau = a.Tau + b.Tau };
            public static Wrench6 operator -(Wrench6 a, Wrench6 b) => new Wrench6() { F = a.F - b.F, Tau = a.Tau - b.Tau };
            public static Wrench6 operator *(Wrench6 a, float s) => new Wrench6() { F = a.F * s, Tau = a.Tau * s };
        }

        private void AllocateGreedy(Vector3 Fd, Vector3 taud, float leverArmScale, int maxIters = 32, float tol = 1e-3f)
        {
            float DotWeighted(Wrench6 a, Wrench6 b, float sF, float sTau)
            {
                // (sF*F)^2 + (sTau*Tau)^2 cross terms via dot
                return sF * sF * Vector3.Dot(a.F, b.F) + sTau * sTau * Vector3.Dot(a.Tau, b.Tau);
            }

            int N = thrusters.Length;
            float[] u = new float[N];
            bool[] locked = new bool[N];

            // Scale torque by 1/L to compare with force
            float sF = 1f;
            float sTau = (leverArmScale > 1e-6f) ? (1f / leverArmScale) : 1f;

            Wrench6 wd = new Wrench6 { F = Fd, Tau = taud };
            Wrench6 r = wd;

            // Precompute columns a_i
            Wrench6[] a = new Wrench6[N];
            for (int i = 0; i < N; i++)
            {
                Vector3 Fi = thrusters[i].direction * thrusters[i].maxThrust;
                Vector3 taui = Vector3.Cross(thrusters[i].position, Fi);
                a[i] = new Wrench6 { F = Fi, Tau = taui };
            }

            for (int it = 0; it < maxIters; it++)
            {
                if (Mathf.Sqrt(DotWeighted(r, r, sF, sTau)) < tol) { break; }

                int best = -1;
                float bestScore = 0f;

                for (int i = 0; i < N; i++)
                {
                    if (locked[i]) { continue; }

                    float score = DotWeighted(a[i], r, sF, sTau);

                    // If one-directional throttles only, require positive alignment
                    if (score <= 0f) { continue; }

                    if (best == -1 || score > bestScore)
                    {
                        best = i;
                        bestScore = score;
                    }
                }

                if (best == -1) { break; } // no thruster can reduce residual further (with constraints)

                // 1D least squares step: du = (a·r)/(a·a)
                float denom = DotWeighted(a[best], a[best], sF, sTau);
                if (denom < 1e-9f) { locked[best] = true; continue; }

                float duStar = DotWeighted(a[best], r, sF, sTau) / denom;

                float duMin = thrusters[best].uMin - u[best];
                float duMax = thrusters[best].uMax - u[best];
                float du = Mathf.Clamp(duStar, duMin, duMax);

                if (Mathf.Abs(du) < 1e-6f) { locked[best] = true; continue; }

                u[best] += du;
                r = r - (a[best] * du);

                // lock if saturated
                if (Mathf.Abs(u[best] - thrusters[best].uMin) < 1e-6f ||
                    Mathf.Abs(u[best] - thrusters[best].uMax) < 1e-6f)
                {
                    locked[best] = true;
                }
            }

            for (int i = 0; i < thrusters.Length; i++)
            {
                thrusters[i].throttle = u[i];
            }
        }
    }
}
