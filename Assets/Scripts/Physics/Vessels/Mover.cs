using UnityEngine;

namespace Decel
{
    public class Mover : MonoBehaviour
    {
        public Vector3 translation;
        public int mainEngine;
        public Quaternion targetRotation;

        public float maxAcceleration;
        public Vector3 force;
        public Vector3 torque;

        [SerializeField] private ThrusterEffect[] thrusters = new ThrusterEffect[0];
        [SerializeField] private float tolerance = 1e-2f;
        [SerializeField] private int maxIterations = 12;
        [SerializeField] private Vector3 maxPositiveTorque;
        [SerializeField] private Vector3 maxNegativeTorque;
        [SerializeField] private float frequency = 1;
        [SerializeField] private float damping = 1;
        //[SerializeField] private float thrusterOcclusionDistance = 1000;

        private Body body;
        private Rigidbody rb;
        private Transform cameraTransform;

        private void Start()
        {
            cameraTransform = Camera.main.transform;
            body = GetComponent<Body>();
            rb = body.rb;
            targetRotation = transform.rotation;

            thrusters = GetComponentsInChildren<ThrusterEffect>();

            maxPositiveTorque = Vector3.zero;
            maxNegativeTorque = Vector3.zero;
            for (int i = 0; i < thrusters.Length; i++)
            {
                var t = thrusters[i];
                t.position = transform.InverseTransformPoint(t.transform.position) - rb.centerOfMass;
                t.direction = transform.InverseTransformDirection(-t.transform.forward).normalized;

                Vector3 force = t.direction.normalized * t.maxThrust;
                Vector3 torque = Vector3.Cross(t.position, force);

                if (torque.x >= 0f) maxPositiveTorque.x += torque.x; else maxNegativeTorque.x += -torque.x;
                if (torque.y >= 0f) maxPositiveTorque.y += torque.y; else maxNegativeTorque.y += -torque.y;
                if (torque.z >= 0f) maxPositiveTorque.z += torque.z; else maxNegativeTorque.z += -torque.z;
            }
        }

        private void FixedUpdate()
        {
            if (PhysicsManager.timeScale > 1) { return; }

            if (thrusters.Length == 0) return;

            torque = RotationController(frequency, damping, maxPositiveTorque, maxNegativeTorque);
            force = PositionController();


            // if ((cameraTransform.position - rb.position).sqrMagnitude < (thrusterOcclusionDistance * thrusterOcclusionDistance))
            // {
            AllocateGreedy(transform.InverseTransformDirection(force), transform.InverseTransformDirection(torque), body.bodyData.size, maxIterations, tolerance);
            // }

            if (mainEngine == 1)
            {
                force = transform.forward * 2500;
            }
            else if (mainEngine == 2)
            {
                force = transform.forward * 5000;
            }

            rb.AddTorque(torque);
            body.AddForce(force);
        }

        private Vector3 RotationController(float frequency, float damping, Vector3 maxPositiveTorque, Vector3 maxNegativeTorque, float angleEpsRad = 0.01f, float omegaEps = 0.01f)
        {
            Vector3 TorqueFromAngularAccelWithSaturation(Vector3 angularAccelWorld)
            {
                Quaternion rotInertiaWorld = rb.rotation * rb.inertiaTensorRotation;
                Vector3 torque = Quaternion.Inverse(rotInertiaWorld) * angularAccelWorld;
                torque.Scale(rb.inertiaTensor);
                torque = rotInertiaWorld * torque;
                Vector3 torqueBody = Quaternion.Inverse(rb.rotation) * torque;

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
                return rb.rotation * torqueBody;
            }

            Quaternion error = targetRotation * Quaternion.Inverse(rb.rotation);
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

            Vector3 omega = rb.angularVelocity;

            if (angleErrorWorld.sqrMagnitude < angleEpsRad * angleEpsRad && omega.sqrMagnitude < omegaEps * omegaEps)
            {
                return Vector3.zero;
            }

            float kp = frequency * frequency;
            float kd = 2f * frequency * damping;
            float dt = Time.fixedDeltaTime;
            float g = 1f / (1f + kd * dt + kp * dt * dt);
            float ksg = kp * g;
            float kdg = (kd + kp * dt) * g;

            Vector3 accelPD = ksg * angleErrorWorld - kdg * omega;

            return TorqueFromAngularAccelWithSaturation(accelPD);
        }

        private Vector3 PositionController()
        {
            return transform.TransformVector(translation) * 1000;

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

        private Vector3 targetPreviousVelocity;
        public void Ram(Body targetBody)
        {
            var relativePosition = targetBody.rb.position - body.rb.position;
            var relativeVelocity = targetBody.rb.velocity - body.rb.velocity;
            var targetAcceleration = (targetBody.rb.velocity - targetPreviousVelocity) / Time.fixedDeltaTime;
            targetPreviousVelocity = targetBody.rb.velocity;

            var relativeAcceleration = targetAcceleration - (transform.forward * maxAcceleration);

            var timeToHit = PhysicsManager.ClosestTimeToCollision(relativePosition, relativeVelocity, relativeAcceleration, 30f);
            var interceptDirection = PhysicsManager.PredictPosition(relativePosition, relativeVelocity, relativeAcceleration, timeToHit).normalized;

            var direction = relativePosition.normalized;
            if (Vector3.Dot(interceptDirection, direction) < 0)
            {
                interceptDirection = direction;
            }

            Vector3 accelCmdWorld = (interceptDirection * rb.velocity.magnitude - rb.velocity) / Mathf.Max(0.5f, 0.01f);
            Vector3 forward = transform.forward;
            Vector3 lateralAccelCmdLocal = transform.InverseTransformDirection(accelCmdWorld - Vector3.Dot(accelCmdWorld, forward) * forward);

            translation = Vector3.zero;
            translation.x = Mathf.Clamp(lateralAccelCmdLocal.x / maxAcceleration, -1f, 1f);
            translation.y = Mathf.Clamp(lateralAccelCmdLocal.y / maxAcceleration, -1f, 1f);

            float alignVel = Vector3.Dot(rb.velocity.normalized, interceptDirection);
            if (alignVel > 0.995f && relativeVelocity.magnitude > 10)
            {
                translation.x = 0f;
                translation.y = 0f;
            }

            mainEngine = 1;
            translation.z = 1;

            targetRotation = Quaternion.LookRotation(interceptDirection, transform.up);
        }

        public void Engage(Body targetBody, Vector3 offset)
        {
            var relativePosition = targetBody.rb.position + offset - body.rb.position;
            var relativeVelocity = targetBody.rb.velocity - body.rb.velocity;
            var targetAcceleration = (targetBody.rb.velocity - targetPreviousVelocity) / Time.fixedDeltaTime;
            targetPreviousVelocity = targetBody.rb.velocity;

            var relativeAcceleration = targetAcceleration - (transform.forward * maxAcceleration);

            var timeToHit = PhysicsManager.ClosestTimeToCollision(relativePosition, relativeVelocity, relativeAcceleration, 30f);
            var interceptDirection = PhysicsManager.PredictPosition(relativePosition, relativeVelocity, relativeAcceleration, timeToHit).normalized;

            var direction = relativePosition.normalized;
            if (Vector3.Dot(interceptDirection, direction) < 0)
            {
                interceptDirection = direction;
            }

            Vector3 accelCmdWorld = (interceptDirection * rb.velocity.magnitude - rb.velocity) / Mathf.Max(0.5f, 0.01f);
            Vector3 forward = transform.forward;
            Vector3 lateralAccelCmdLocal = transform.InverseTransformDirection(accelCmdWorld - Vector3.Dot(accelCmdWorld, forward) * forward);

            translation = Vector3.zero;
            translation.x = Mathf.Clamp(lateralAccelCmdLocal.x / maxAcceleration, -1f, 1f);
            translation.y = Mathf.Clamp(lateralAccelCmdLocal.y / maxAcceleration, -1f, 1f);

            mainEngine = 2;
            translation.z = 1;
            targetRotation = Quaternion.LookRotation(interceptDirection, transform.up);

            float alignVel = Vector3.Dot(rb.velocity.normalized, interceptDirection);
            if (alignVel > 0.6f && relativeVelocity.magnitude > 100)
            {
                translation.x *= 0.1f;
                translation.y *= 0.1f;
                translation.z = 0f;
                mainEngine = 0;
            }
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
