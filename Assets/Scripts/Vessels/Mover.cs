using UnityEngine;

namespace Decel
{
    public class Mover : MonoBehaviour
    {
        public MoverData moverData;
        public Vector3 translation;
        public int mainEngine;
        [SerializeField] private Gains rotationGains;
        [SerializeField] private Quaternion rotation;
        public Quaternion targetRotation;
        [SerializeField] private Vector3 force;
        [SerializeField] private Vector3 torque;
        public Vector3 acceleration;
        public Vector3 angularAcceleration;

        private Thruster[] thrusters;
        private Body body;
        private Rigidbody _rigidbody;

        private Vector3 previousVelocity;
        private Vector3 previousAngularVelocity;

        private void Start()
        {
            body = GetComponent<Body>();
            _rigidbody = body._rigidbody;
            moverData.Calculate(body.bodyData.mass);

            // thrusters = GetComponentsInChildren<Thruster>();
            // foreach (Thruster thruster in thrusters)
            // {
            //     thruster.forwardAngle = Mathf.Abs(Vector3.Angle(transform.forward, thruster.transform.forward));
            //     thruster.backwardAngle = Mathf.Abs(Vector3.Angle(transform.forward, -thruster.transform.forward));
            //     thruster.leftAngle = Mathf.Abs(Vector3.Angle(transform.forward, -thruster.transform.right));
            //     thruster.thrusterRightAngle = Mathf.Abs(Vector3.Angle(transform.forward, thruster.transform.right));
            //     thruster.thrusterDownAngle = Mathf.Abs(Vector3.Angle(transform.forward, -thruster.transform.up));
            //     thruster.thrusterUpAngle = Mathf.Abs(Vector3.Angle(transform.forward, thruster.transform.up));
            //     //thruster.Initalize();

            //     //Physics formula Weight * distance = force.
            //     //Do some direction checks and get a list of thrusters that points in the direction you want to go.
            //     //Using that list:
            //     //Max Thruster output* distance to centre = Thruster01Force
            //     //Thruster01Force + thruster02Force + ....+Last = Total Thrust Force
            //     //Thruster01Force / TotalThrustForce = thruster contribution %
            //     //Thruster01.addforce(thrustercontribution % *speed)
            //     //Pretty sure u might need use some cos or sin for thrusters that point diagonally.
            //     //Then u need to zero out the velocities that is pointing in a different direction caused by the diagonal with other thrusters.
            //     //But yea, I would agree with the other comments to fake it.
            // }

            rotationGains.kp = 6f * rotationGains.frequency * (6f * rotationGains.frequency) * 0.25f;
            rotationGains.kd = 4.5f * rotationGains.frequency * rotationGains.damping;
        }

        private void Update()
        {
            // if (Time.frameCount % 2 == 0)
            // {
            //     UpdateThrusters();
            // }
        }

        private void FixedUpdate()
        {
            force = Vector3.zero;
            rotation = _rigidbody.rotation;

            Vector3 velocity = (Vector3)body.bodyData.velocity;
            Vector3 angularVelocity = _rigidbody.angularVelocity;

            acceleration = (previousVelocity - velocity) / Time.fixedDeltaTime;
            angularAcceleration = (previousAngularVelocity - angularVelocity) / Time.fixedDeltaTime;

            previousVelocity = velocity;
            previousAngularVelocity = angularVelocity;

            UpdateRotation();

            _rigidbody.AddTorque(torque);

            force += translation * moverData.controlThruster.force;
            if (mainEngine == 1)
            {
                force += Vector3.forward * moverData.mainThruster.force;
            }
            else if (mainEngine == 2)
            {
                force += Vector3.forward * moverData.mainThrusterMax.force;
            }

            body.AddForce(force, PhysicsManager.DeltaTime);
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

            torque = (rotationGains.kp * rotationDirection * rotationMagnitude) - (rotationGains.kd * _rigidbody.angularVelocity);
            Quaternion inertiaWorldRotation = _rigidbody.inertiaTensorRotation * rotation;
            torque = Quaternion.Inverse(inertiaWorldRotation) * torque;
            torque.Scale(_rigidbody.inertiaTensor);
            torque = inertiaWorldRotation * torque;
        }

        private void UpdateThrusters()
        {
            foreach (Thruster thruster in thrusters)
            {
                float minTargetAngle = 5;

                if (mainEngine > 0 && thruster.mainDrive)
                {
                    thruster.StartThruster();
                    continue;
                }
                else
                {
                    thruster.StopThruster();
                }

                if (thruster.backwardAngle < minTargetAngle && translation.z > 0.1f && !thruster.mainDrive)
                {
                    thruster.StartThruster();
                    continue;
                }
                else if (thruster.forwardAngle < minTargetAngle && translation.z < -0.1f && !thruster.mainDrive)
                {
                    thruster.StartThruster();
                    continue;
                }
                else
                {
                    thruster.StopThruster();
                }

                if (thruster.leftAngle < minTargetAngle && translation.x > 0.1f)
                {
                    thruster.StartThruster();
                    continue;
                }
                else if (thruster.thrusterRightAngle < minTargetAngle && translation.x < -0.1f)
                {
                    thruster.StartThruster();
                    continue;
                }
                else
                {
                    thruster.StopThruster();
                }

                if (thruster.thrusterDownAngle < minTargetAngle && translation.y > 0.1f)
                {
                    thruster.StartThruster();
                    continue;
                }
                else if (thruster.thrusterUpAngle < minTargetAngle && translation.y < -0.1f)
                {
                    thruster.StartThruster();
                    continue;
                }
                else
                {
                    thruster.StopThruster();
                }
            }
        }
    }

    [System.Serializable]
    public class Gains
    {
        public float kp, kd, ki, frequency, damping;
    }

    [System.Serializable]
    public class MoverData
    {
        public ThrusterParameters controlThruster;
        public ThrusterParameters mainThruster;
        public ThrusterParameters mainThrusterMax;

        public void Calculate(double vesselMass)
        {
            controlThruster.massFlowRate = controlThruster.acceleration * (float)vesselMass / (controlThruster.isp * Constant.G0);
            controlThruster.force = controlThruster.massFlowRate * controlThruster.isp * Constant.G0;

            mainThruster.massFlowRate = mainThruster.acceleration * (float)vesselMass / (mainThruster.isp * Constant.G0);
            mainThruster.force = mainThruster.massFlowRate * mainThruster.isp * Constant.G0;

            mainThrusterMax.massFlowRate = mainThrusterMax.acceleration * (float)vesselMass / (mainThrusterMax.isp * Constant.G0);
            mainThrusterMax.force = mainThrusterMax.massFlowRate * mainThrusterMax.isp * Constant.G0;
        }

        [System.Serializable]
        public class ThrusterParameters
        {
            public float isp = 1;
            public float acceleration;
            public float massFlowRate;
            public float force;
        }
    }
}
