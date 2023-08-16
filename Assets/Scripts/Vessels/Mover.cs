using UnityEngine;

namespace Decel
{
    public class Mover : MonoBehaviour
    {
        public ThrusterData thrusterData;
        public Vector3 translation;
        public bool mainEngine;
        [SerializeField] private Quaternion rotation;
        public Quaternion targetRotation;
        [SerializeField] private Gains rotationGains;
        [SerializeField] private float frequency;
        [SerializeField] private float damping;
        [SerializeField] private Vector3 force;
        [SerializeField] private Vector3 torque;
        public Vector3 acceleration;
        public Vector3 angularAcceleration;
        private float deltaTime;
        private Vector3 previousVelocity;
        private Vector3 previousAngularVelocity;
        [SerializeField] private Thruster[] thrusters;
        private Body body;
        private Rigidbody _rigidbody;

        private void Start()
        {
            body = GetComponent<Body>();
            _rigidbody = body._rigidbody;

            thrusters = GetComponentsInChildren<Thruster>();
            foreach (Thruster thruster in thrusters)
            {
                thruster.forwardAngle = Mathf.Abs(Vector3.Angle(transform.forward, thruster.transform.forward));
                thruster.backwardAngle = Mathf.Abs(Vector3.Angle(transform.forward, -thruster.transform.forward));
                thruster.leftAngle = Mathf.Abs(Vector3.Angle(transform.forward, -thruster.transform.right));
                thruster.thrusterRightAngle = Mathf.Abs(Vector3.Angle(transform.forward, thruster.transform.right));
                thruster.thrusterDownAngle = Mathf.Abs(Vector3.Angle(transform.forward, -thruster.transform.up));
                thruster.thrusterUpAngle = Mathf.Abs(Vector3.Angle(transform.forward, thruster.transform.up));
                //thruster.Initalize();

                //Here's what I'll try.
                //Physics formula Weight * distance = force.
                //Do some direction checks and get a list of thrusters that points in the direction you want to go.
                //Using that list:
                //Max Thruster output* distance to centre = Thruster01Force
                //Thruster01Force + thruster02Force + ....+Last = Total Thrust Force
                //Thruster01Force / TotalThrustForce = thruster contribution %
                //Thruster01.addforce(thrustercontribution % *speed)
                //Pretty sure u might need use some cos or sin for thrusters that point diagonally.
                //Then u need to zero out the velocities that is pointing in a different direction caused by the diagonal with other thrusters.
                //But yea, I would agree with the other comments to fake it.
            }
        }

        private void Update()
        {
            if (Time.frameCount % 2 == 0)
            {
                UpdateThrusters();
            }
        }

        private void FixedUpdate()
        {
            thrusterData.Calculate();
            deltaTime = Time.fixedDeltaTime;
            rotation = _rigidbody.rotation;
            rotationGains.kp = 6f * frequency * (6f * frequency) * 0.25f;
            rotationGains.kd = 4.5f * frequency * damping;

            Vector3 velocity = (Vector3)body.bodyData.velocity;
            Vector3 angularVelocity = _rigidbody.angularVelocity;

            acceleration = (previousVelocity - velocity) / deltaTime;
            angularAcceleration = (previousAngularVelocity - angularVelocity) / deltaTime;

            previousVelocity = velocity;
            previousAngularVelocity = angularVelocity;

            UpdateRotation();

            _rigidbody.AddTorque(torque);

            force = translation * thrusterData.thrusterForce;
            force += Vector3.zero;
            if (mainEngine == true)
            {
                force += Vector3.forward * thrusterData.mainThrusterForce;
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

                if (mainEngine == true && thruster.mainDrive)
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
        public float kp, kd;
    }
}
