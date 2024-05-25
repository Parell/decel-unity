using System;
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

            // float[,] trusterMatrix = new float[6, thrusters.Length];

            // // A, int[,] numbers = { {force x, force y, force z, torque x, torque y, torque z}, thrusters.count... }; // populate matrix
            // for (int i = 0; i < thrusters.Length; i++)
            // {
            //     trusterMatrix[0, i] = thrusters[i].force.x;
            //     trusterMatrix[1, i] = thrusters[i].force.y;
            //     trusterMatrix[2, i] = thrusters[i].force.z;
            //     trusterMatrix[3, i] = thrusters[i].torque.x;
            //     trusterMatrix[4, i] = thrusters[i].torque.x;
            //     trusterMatrix[5, i] = thrusters[i].torque.x;
            // }

            // // B, put target data in a simular [6,1] matrix {force x, force y, force z, torque x, torque y, torque z}
            // float[,] targetMatrix = new float[6, 1];

            // targetMatrix[0, 0] = force.x;
            // targetMatrix[1, 0] = force.y;
            // targetMatrix[2, 0] = force.z;
            // targetMatrix[3, 0] = torque.x;
            // targetMatrix[4, 0] = torque.x;
            // targetMatrix[5, 0] = torque.x;

            if (thrusters.Length > 0)
            {
                if (mainEngine)
                {
                    thrusters[0].StartThruster();
                }
                else
                {
                    thrusters[0].StopThruster();
                }
            }

            //solve a system of equations with least squares linear optimization using A & B matricies

            // should approuch or minimize error

            // with bounds for max and min thrusts?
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
