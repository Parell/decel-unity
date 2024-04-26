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
        private new Rigidbody rigidbody;

        private void Start()
        {
            body = GetComponent<Body>();
            rigidbody = body.rigidbody;
            controlThruster.Calculate(body.bodyData.mass);
            mainThruster.Calculate(body.bodyData.mass);

            targetRotation = transform.rotation;

            rotationGains.kp = 6f * rotationGains.frequency * (6f * rotationGains.frequency) * 0.25f;
            rotationGains.kd = 4.5f * rotationGains.frequency * rotationGains.damping;
        }

        private void FixedUpdate()
        {
            force = Vector3.zero;
            rotation = rigidbody.rotation;

            acceleration = (rigidbody.velocity - lastVelocity) / Time.fixedDeltaTime;
            lastVelocity = rigidbody.velocity;

            UpdateRotation();

            rigidbody.AddTorque(torque);

            force += translation * controlThruster.force;
            if (mainEngine == true)
            {
                force += Vector3.forward * mainThruster.force;
            }

            body.AddForce(transform.TransformVector(force));
        }

        private void UpdateRotation()
        {
            Quaternion wantedRotation = targetRotation * Quaternion.Inverse(rotation);
            if (wantedRotation.w < 0)
            {
                wantedRotation.x = -wantedRotation.x;
                wantedRotation.y = -wantedRotation.y;
                wantedRotation.z = -wantedRotation.z;
                wantedRotation.w = -wantedRotation.w;
            }

            Vector3 rotationDirection;
            float rotationMagnitude;
            wantedRotation.ToAngleAxis(out rotationMagnitude, out rotationDirection);
            rotationDirection.Normalize();
            rotationDirection *= Mathf.Deg2Rad;

            torque = (rotationGains.kp * rotationDirection * rotationMagnitude) - (rotationGains.kd * rigidbody.angularVelocity);
            Quaternion inertiaWorldRotation = rigidbody.inertiaTensorRotation * rotation;
            torque = Quaternion.Inverse(inertiaWorldRotation) * torque;
            torque.Scale(rigidbody.inertiaTensor);
            torque = inertiaWorldRotation * torque;
        }
    }

    [System.Serializable]
    public class Gains
    {
        public float kp, kd, ki, frequency = 1, damping = 1;
    }

    [System.Serializable]
    public class ThrusterParameters
    {
        public float isp = 1;
        public float acceleration;
        public float massFlowRate;
        public float force;

        public void Calculate(double vesselMass)
        {
            massFlowRate = acceleration * (float)vesselMass / (isp * Constant.G0);
            force = massFlowRate * isp * Constant.G0;
        }
    }
}
