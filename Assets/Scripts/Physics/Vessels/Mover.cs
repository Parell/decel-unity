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
        [SerializeField] private float deadband;
        [SerializeField] private Vector3[] torqueEffectiveness;
        private Vector3 lastVelocity;
        private Body body;
        private new Rigidbody rigidbody;
        private Thruster[] thrusters;

        private void Start()
        {
            body = GetComponent<Body>();
            rigidbody = body.rigidbody;
            thrusters = GetComponentsInChildren<Thruster>();
            controlThruster.Calculate(body.bodyData.mass);
            mainThruster.Calculate(body.bodyData.mass);

            targetRotation = transform.rotation;

            rotationGains.kp = 6f * rotationGains.frequency * (6f * rotationGains.frequency) * 0.25f;
            rotationGains.kd = 4.5f * rotationGains.frequency * rotationGains.damping;

            // negitive cause backwards is thrust direction
            for (int i = 0; i < thrusters.Length; i++)
            {
                thrusters[i].force = thrusters[i].transform.localRotation * Vector3.back * controlThruster.force;
                thrusters[i].localPosition = thrusters[i].transform.localPosition - rigidbody.centerOfMass;
                thrusters[i].torque = -Vector3.Cross(thrusters[i].force, thrusters[i].localPosition);
            }

            torqueEffectiveness = new Vector3[thrusters.Length];
        }

        private void FixedUpdate()
        {
            force = Vector3.zero;
            rotation = rigidbody.rotation;

            acceleration = (rigidbody.velocity - lastVelocity) / Time.fixedDeltaTime;
            lastVelocity = rigidbody.velocity;

            RotationPID();

            force += translation * controlThruster.force;
            if (mainEngine == true)
            {
                force += Vector3.forward * mainThruster.force;
            }

            for (int i = 0; i < thrusters.Length; i++)
            {
                if (torque.x == 0)
                {
                    torqueEffectiveness[i].x = 0;
                }
                else
                {
                    torqueEffectiveness[i].x = thrusters[i].torque.x / torque.x;
                }

                if (torque.y == 0)
                {
                    torqueEffectiveness[i].y = 0;
                }
                else
                {
                    torqueEffectiveness[i].y = thrusters[i].torque.y / torque.y;
                }

                if (torque.z == 0)
                {
                    torqueEffectiveness[i].z = 0;
                }
                else
                {
                    torqueEffectiveness[i].z = thrusters[i].torque.z / torque.z;
                }

                // this allows for weak positives maybe set a weighted deadband
                if (torqueEffectiveness[i].x > thrusters[i].torque.magnitude * deadband || torqueEffectiveness[i].y > thrusters[i].torque.magnitude * deadband || torqueEffectiveness[i].z > thrusters[i].torque.magnitude * deadband)
                {
                    thrusters[i].StartThruster();
                }
                else
                {
                    thrusters[i].StopThruster();
                }
            }

            // Test SVD system

            rigidbody.AddTorque(torque);
            body.AddForce(transform.TransformVector(force));
        }

        private void RotationPID()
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

            torque = torque.magnitude < controlThruster.force * 0.1f ? Vector3.zero : torque;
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
