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

        private Quaternion QuaternionOptimize(Quaternion q)
        {
            if (q.w < 0.0f)
            {
                q.x *= -1.0f;
                q.y *= -1.0f;
                q.z *= -1.0f;
                q.w *= -1.0f;
            }

            return q;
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

            // Vector3 targetForce = Vector3.Scale(translation, forceSaturation);
            Vector3 targetForce = Vector3.Scale(translation, Vector3.one * controlThruster.force);

            force = targetForce;
            if (mainEngine)
            {
                force += Vector3.forward * mainThruster.force;
            }

            body.AddForce(transform.TransformVector(force));

            if (MathExtentions.FastMagnitude(cameraTransform.position - transform.position) < thrusterOcclusionDistance)
            {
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
                    if (throttle[i] > 0)
                    {
                        thrusters[i].SetThrottle(throttle[i]);
                    }
                    else
                    {
                        thrusters[i].StopThruster();
                    }
                }

            }
            else
            {
                for (int i = 0; i < thrusters.Length; i++)
                {
                    thrusters[i].StopThruster();
                }
            }

            if (mainEngine)
            {
                for (int i = 0; i < mainThrusters.Length; i++)
                {
                    mainThrusters[i].SetThrottle(1);
                }
            }
            else
            {
                for (int i = 0; i < mainThrusters.Length; i++)
                {
                    mainThrusters[i].StopThruster();
                }
            }
        }

        public void MoveToPosition(Vector3 targetPosition, Vector3 currentPosition)
        {
            // Vector3 error = targetPosition - currentPosition;
            // error.y = -error.y;
            // Vector3 errorRateOfChange = (error - lastPositionError) / Time.deltaTime;
            // lastPositionError = error;
            // translation = Vector3.ClampMagnitude(0.1f * -error - 0.1f * errorRateOfChange, 1);
        }

        // public void HoverAtPosition() { }

        // public void HoldOrbitalHeight() { }

        // public void LandAtPosition() { }

        // public void RendezvousWithBody() { }

        // public void AttackApprochToBody() { }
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
