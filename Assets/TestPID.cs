using UnityEngine;

namespace Decel
{
    public class TestPID : MonoBehaviour
    {
        [SerializeField] private Quaternion targetRotation;
        [SerializeField] private float maxFroce;
        [SerializeField] private Gain rotationGains;
        [SerializeField] private Vector3 torque;
        [SerializeField] private TestThruster[] thrusters;
        [SerializeField] private float deadband = 0.5f;
        [SerializeField] Vector3[] torqueEffectiveness;
        private new Rigidbody rigidbody;
        [SerializeField] private float test;

        private void Start()
        {
            Application.targetFrameRate = 30;
            Physics.autoSimulation = true;
            rigidbody = GetComponent<Rigidbody>();
            thrusters = GetComponentsInChildren<TestThruster>();
            torqueEffectiveness = new Vector3[thrusters.Length];

            rotationGains.kp = 6f * rotationGains.frequency * (6f * rotationGains.frequency) * 0.25f;
            rotationGains.kd = 4.5f * rotationGains.frequency * rotationGains.damping;

            // negitive cause backwards is thrust direction
            for (int i = 0; i < thrusters.Length; i++)
            {
                thrusters[i].maxForce = thrusters[i].transform.localRotation * Vector3.back * maxFroce;
                thrusters[i].localPosition = thrusters[i].transform.localPosition - rigidbody.centerOfMass;
                thrusters[i].maxTorque = -Vector3.Cross(thrusters[i].maxForce, thrusters[i].localPosition);
            }
        }

        private void FixedUpdate()
        {
            if (Time.frameCount % (30 * 8) == 0)
            {
                targetRotation = Random.rotation;
            }

            var rotation = transform.rotation;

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
            torque = torque.magnitude < maxFroce * deadband ? Vector3.zero : torque; // minimum

            //https://github.com/ProdiG66/PID_Controller/blob/main/Assets/_Scripts/PID_Controller.cs
            //https://en.wikipedia.org/wiki/Proportional%E2%80%93integral%E2%80%93derivative_controller#Fundamental_operation

            rigidbody.AddTorque(torque);

            // Torque ratio

            for (int i = 0; i < thrusters.Length; i++)
            {
                if (torque.x == 0)
                {
                    thrusters[i].torqueEffectiveness.x = 0;
                }
                else
                {
                    thrusters[i].torqueEffectiveness.x = thrusters[i].maxTorque.x / torque.x;
                }
                if (torque.y == 0)
                {
                    thrusters[i].torqueEffectiveness.y = 0;
                }
                else
                {
                    thrusters[i].torqueEffectiveness.y = thrusters[i].maxTorque.y / torque.y;
                }
                if (torque.z == 0)
                {
                    thrusters[i].torqueEffectiveness.z = 0;
                }
                else
                {
                    thrusters[i].torqueEffectiveness.z = thrusters[i].maxTorque.z / torque.z;
                }
                torqueEffectiveness[i] = thrusters[i].torqueEffectiveness;

                // this allows for weak positives maybe set a weighted deadband
                if (
                    thrusters[i].torqueEffectiveness.x > thrusters[i].maxTorque.magnitude * test || thrusters[i].torqueEffectiveness.y > thrusters[i].maxTorque.magnitude * test || thrusters[i].torqueEffectiveness.z > thrusters[i].maxTorque.magnitude * test)
                {
                    thrusters[i].SetOn();
                }
                else
                {
                    thrusters[i].SetOff();
                }
            }
        }

        [System.Serializable]
        public class Gain
        {
            public float kp, kd, ki, frequency = 1, damping = 1;
        }
    }
}
