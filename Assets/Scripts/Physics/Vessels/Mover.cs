using UnityEngine;

namespace Decel
{
    [RequireComponent(typeof(Body))]
    public class Mover : MonoBehaviour
    {
        public ThrusterParameters controlThruster;
        public ThrusterParameters mainThruster;
        public Vector3 translation;
        public bool mainEngine;
        [SerializeField] private Gains rotationGains;
        [SerializeField] private Quaternion rotation;
        public Quaternion targetRotation;
        public Vector3 force;
        public Vector3 torque;
        public Vector3 acceleration;
        private Vector3 lastVelocity;
        private Body body;
        private Rigidbody rb;
        [SerializeField] private Thruster[] thrusters;
        [SerializeField] private Thruster[] mainThrusters;
        [SerializeField] private bool torqueClamping = true;
        [SerializeField] private Vector3 forceSaturation;
        [SerializeField] private Vector3 maxTorqueSaturation;
        [SerializeField] private Vector3 minTorqueSaturation;
        [SerializeField] private float thrusterOcclusionDistance;
        private Transform cameraTransform;
        private Vector3 lastPositionError;

        private Vector3 targetVector;
        private Vector3 interceptVector;
        private float timeToHit;
        private float maxAcceleration;
        private float t;

        private void Start()
        {
            body = GetComponent<Body>();
            rb = body.rb;
            cameraTransform = Camera.main.transform;

            controlThruster.Calculate(body.bodyData.mass);
            mainThruster.Calculate(body.bodyData.mass);

            targetRotation = transform.rotation;

            rotationGains.Calculate();

            Vector3 amountOnAxis = Vector3.zero;
            for (int i = 0; i < thrusters.Length; i++)
            {
                thrusters[i].force = thrusters[i].transform.localRotation * Vector3.back * controlThruster.force;
                Vector3 localPosition = thrusters[i].transform.localPosition - rb.centerOfMass;
                thrusters[i].torque = -Vector3.Cross(thrusters[i].force, localPosition);

                float forceMargin = 0.5f;

                thrusters[i].force.x = thrusters[i].force.x > controlThruster.force * forceMargin || thrusters[i].force.x < -controlThruster.force * forceMargin ? thrusters[i].force.x : 0;
                thrusters[i].force.y = thrusters[i].force.y > controlThruster.force * forceMargin || thrusters[i].force.y < -controlThruster.force * forceMargin ? thrusters[i].force.y : 0;
                thrusters[i].force.z = thrusters[i].force.z > controlThruster.force * forceMargin || thrusters[i].force.z < -controlThruster.force * forceMargin ? thrusters[i].force.z : 0;

                if (thrusters[i].mainEngine) { continue; }

                amountOnAxis.x += thrusters[i].torque.x != 0 ? 1 : 0;
                amountOnAxis.y += thrusters[i].torque.y != 0 ? 1 : 0;
                amountOnAxis.z += thrusters[i].torque.z != 0 ? 1 : 0;

                forceSaturation += new Vector3(Mathf.Abs(thrusters[i].force.x), Mathf.Abs(thrusters[i].force.y), Mathf.Abs(thrusters[i].force.z));

                maxTorqueSaturation += new Vector3(Mathf.Abs(thrusters[i].torque.x), Mathf.Abs(thrusters[i].torque.y), Mathf.Abs(thrusters[i].torque.z));
            }
            minTorqueSaturation = new Vector3(maxTorqueSaturation.x / amountOnAxis.x, maxTorqueSaturation.y / amountOnAxis.y, maxTorqueSaturation.z / amountOnAxis.z);
        }

        private void FixedUpdate()
        {
            if (PhysicsManager.timeScale > 1)
            {
                targetRotation = rb.rotation;
            }

            rotation = rb.rotation;

            acceleration = (rb.velocity - lastVelocity) / Time.fixedDeltaTime;
            lastVelocity = rb.velocity;

            Quaternion deltaRotation = targetRotation * Quaternion.Inverse(rotation);
            if (deltaRotation.w < 0) { deltaRotation.x = -deltaRotation.x; deltaRotation.y = -deltaRotation.y; deltaRotation.z = -deltaRotation.z; deltaRotation.w = -deltaRotation.w; }

            float rotationAngle;
            Vector3 rotationAxis;
            deltaRotation.ToAngleAxis(out rotationAngle, out rotationAxis);
            rotationAxis = rotationAxis.normalized * Mathf.Deg2Rad;

            Vector3 targetTorque = rotationGains.kp * rotationAxis * rotationAngle - rotationGains.kd * rb.angularVelocity;

            Quaternion inertiaWorldRotation = rb.inertiaTensorRotation * rotation;
            targetTorque = Quaternion.Inverse(inertiaWorldRotation) * targetTorque;
            targetTorque.Scale(rb.inertiaTensor);
            targetTorque = inertiaWorldRotation * targetTorque;

            if (torqueClamping)
            {
                targetTorque.x = targetTorque.x > minTorqueSaturation.x || targetTorque.x < -minTorqueSaturation.x ? Mathf.Clamp(targetTorque.x, -maxTorqueSaturation.x, maxTorqueSaturation.x) : 0;
                targetTorque.y = targetTorque.y > minTorqueSaturation.y || targetTorque.y < -minTorqueSaturation.y ? Mathf.Clamp(targetTorque.y, -maxTorqueSaturation.y, maxTorqueSaturation.y) : 0;
                targetTorque.z = targetTorque.z > minTorqueSaturation.z || targetTorque.z < -minTorqueSaturation.z ? Mathf.Clamp(targetTorque.z, -maxTorqueSaturation.z, maxTorqueSaturation.z) : 0;
            }

            torque = targetTorque;

            rb.AddTorque(torque);

            Vector3 targetForce = Vector3.Scale(translation, forceSaturation);
            //Vector3 targetForce = Vector3.Scale(translation, Vector3.one * controlThruster.force);

            force = targetForce;
            if (mainEngine)
            {
                force += Vector3.forward * mainThruster.force;
            }

            body.AddForce(transform.TransformVector(force));

            // if (MathExtentions.FastMagnitude(cameraTransform.position - transform.position) < thrusterOcclusionDistance)
            // {
            float[] throttle = new float[thrusters.Length];
            float remainingTorque = Mathf.Max(Mathf.Abs(torque.x), Mathf.Abs(torque.y), Mathf.Abs(torque.z));
            float remainingForce = Mathf.Max(Mathf.Abs(force.x), Mathf.Abs(force.y), Mathf.Abs(force.z));

            for (int i = 0; i < thrusters.Length; i++)
            {
                if (thrusters[i].mainEngine) { continue; }

                float effectivenessX_Torque = (torque.x != 0 && Mathf.Sign(thrusters[i].torque.x) == Mathf.Sign(torque.x)) ? thrusters[i].torque.x / torque.x : 0;
                float effectivenessY_Torque = (torque.y != 0 && Mathf.Sign(thrusters[i].torque.y) == Mathf.Sign(torque.y)) ? thrusters[i].torque.y / torque.y : 0;
                float effectivenessZ_Torque = (torque.z != 0 && Mathf.Sign(thrusters[i].torque.z) == Mathf.Sign(torque.z)) ? thrusters[i].torque.z / torque.z : 0;

                float effectivenessZ_Force = (force.z != 0 && Mathf.Sign(thrusters[i].force.z) == Mathf.Sign(force.z)) ? thrusters[i].force.z / force.z : 0;
                float effectivenessX_Force = (force.x != 0 && Mathf.Sign(thrusters[i].force.x) == Mathf.Sign(force.x)) ? thrusters[i].force.x / force.x : 0;
                float effectivenessY_Force = (force.y != 0 && Mathf.Sign(thrusters[i].force.y) == Mathf.Sign(force.y)) ? thrusters[i].force.y / force.y : 0;

                if (force.z == mainThruster.force)
                {
                    effectivenessZ_Force = 0;
                }

                float totalEffectiveness_Torque = Mathf.Sqrt(effectivenessX_Torque * effectivenessX_Torque + effectivenessY_Torque * effectivenessY_Torque + effectivenessZ_Torque * effectivenessZ_Torque);
                float totalEffectiveness_Force = Mathf.Sqrt(effectivenessX_Force * effectivenessX_Force + effectivenessY_Force * effectivenessY_Force + effectivenessZ_Force * effectivenessZ_Force);

                float totalEffectiveness = (totalEffectiveness_Torque + totalEffectiveness_Force) * 0.5f;

                if (totalEffectiveness > 0)
                {
                    throttle[i] = totalEffectiveness / (remainingTorque + remainingForce);

                    throttle[i] = Mathf.Clamp(throttle[i], 0, 1);

                    remainingTorque -= totalEffectiveness_Torque * throttle[i];
                    remainingForce -= totalEffectiveness_Force * throttle[i];
                }
                else
                {
                    throttle[i] = 0;
                }
            }

            for (int i = 0; i < thrusters.Length; i++)
            {
                // if (throttle[i] > 0)
                // {
                thrusters[i].throttle = throttle[i];
                thrusters[i].SetThrottle(thrusters[i].throttle);
                // }
                // else
                // {
                //     thrusters[i].throttle = 0;
                //     thrusters[i].SetThrottle(thrusters[i].throttle);
                //     thrusters[i].StopThruster();
                // }
            }

            // }
            // else
            // {
            //     for (int i = 0; i < thrusters.Length; i++)
            //     {
            //         thrusters[i].throttle = 0;
            //         thrusters[i].SetThrottle(thrusters[i].throttle);
            //         thrusters[i].StopThruster();
            //     }
            // }

            if (mainEngine)
            {
                for (int i = 0; i < mainThrusters.Length; i++)
                {
                    if (mainThruster.acceleration == 100)
                    {
                        t = 1f;
                    }
                    else
                    {
                        t = 0.25f;
                    }
                    mainThrusters[i].throttle = Mathf.MoveTowards(mainThrusters[i].throttle, t, 3 * Time.fixedDeltaTime);
                    mainThrusters[i].SetThrottle(mainThrusters[i].throttle);

                    if (mainThrusters[i].throttle >= 0.25)
                    {
                        //var scaledBody = GetComponent<ScaledBody>();
                        // if (scaledBody.dirty == true)
                        // {
                        //     //scaledBody.Rebuild();
                        //     //scaledBody.dirty = false;
                        // }
                    }
                }
            }
            else
            {
                for (int i = 0; i < mainThrusters.Length; i++)
                {
                    t = 0;
                    mainThrusters[i].throttle = Mathf.MoveTowards(mainThrusters[i].throttle, t, 8 * Time.fixedDeltaTime);
                    mainThrusters[i].SetThrottle(mainThrusters[i].throttle);
                    //mainThrusters[i].SetThrottle(t);
                    mainThrusters[i].StopThruster();

                    if (mainThrusters[i].throttle <= 0)
                    {
                        // var scaledBody = GetComponent<ScaledBody>();
                        // if (scaledBody.dirty == false)
                        // {
                        //     scaledBody.Rebuild();
                        //     scaledBody.dirty = true;
                        // }
                    }
                }
            }
        }

        // move to position(relitive, long distances, hovering) decided by mission and dialouge controllers, 
        // Engage is intercept but with an offset on the target position behind or infront of target, 
        // evade is just turning and burning away from target or 'random' burn directions.
        // public void MoveToPosition(Vector3 targetPosition, Vector3 currentPosition)
        // {
        //     // Vector3 error = targetPosition - currentPosition;
        //     // error.y = -error.y;
        //     // Vector3 errorRateOfChange = (error - lastPositionError) / Time.deltaTime;
        //     // lastPositionError = error;
        //     // translation = Vector3.ClampMagnitude(0.1f * -error - 0.1f * errorRateOfChange, 1);

        //     // Use RCS to move to a specific location might use main drive if significant enough, cancel gravity.
        //     // If far away burn towards target and cancel gravity, cost when 30% of distance and prepare a stopping burn.
        // }

        // public void DockAtDockingPort()
        // {
        //     // Use Move and follow points till you are close enough to dock.
        // }

        // public void EngageTarget()
        // {
        //     // Basically burn towards and away from the target while shooting all gun types.
        // }

        // public void Evasive()
        // {
        //     // Use if about to collide or trying to dodge missiles or railguns.
        // }

        // public void Retreat()
        // {
        //     // Fly in the exact opposite dirrection of your enemy and planets.
        // }

        public void Ram(Body targetBody, Mover targetMover)
        {
            targetVector = targetBody.rb.position - body.rb.position;
            maxAcceleration = mainThruster.force / body.rb.mass;
            Vector3 acceleration = transform.forward * maxAcceleration;
            Vector3 targetRelVel = targetBody.rb.velocity - body.rb.velocity;

            timeToHit = ClosestTimeToCollision(targetVector, targetRelVel, targetMover.acceleration - acceleration, 30f);
            interceptVector = PredictPosition(targetVector, targetRelVel, targetMover.acceleration - (acceleration * 0.5f), timeToHit).normalized;

            if (Vector3.Dot(interceptVector, targetVector.normalized) < 0)
            {
                interceptVector = targetVector.normalized;
            }

            mainEngine = true;
            targetRotation = Quaternion.LookRotation(interceptVector.normalized, transform.up);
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

    [System.Serializable]
    public class Gains
    {
        public float kp, kd, ki, frequency = 1, damping = 1;

        public void Calculate()
        {
            kp = 6f * frequency * (6f * frequency) * 0.25f;
            kd = 4.5f * frequency * damping;
        }
    }

    [System.Serializable]
    public class ThrusterParameters
    {
        public float acceleration;
        public float force;

        public void Calculate(double vesselMass)
        {
            force = acceleration * (float)vesselMass;
        }
    }
}
