using UnityEngine;

namespace Decel
{
    public class Mover : MonoBehaviour
    {
        //     public ThrusterParameters controlThruster;
        //     public ThrusterParameters mainThruster;
        //     public Vector3 translation;
        //     public bool mainEngine;
        //     [SerializeField] private Gains rotationGains;
        //     [SerializeField] private Quaternion rotation;
        //     public Quaternion targetRotation;
        //     [SerializeField] private Vector3 force;
        //     [SerializeField] private Vector3 torque;
        //     public Vector3 acceleration;
        //     public Vector3 angularAcceleration;

        //     private Thruster[] thrusters;
        //     private Body body;
        //     private new Rigidbody rigidbody;

        //     private Vector3 previousVelocity;
        //     private Vector3 previousAngularVelocity;

        //     private void Start()
        //     {
        //         body = GetComponent<Body>();
        //         rigidbody = body.rigidbody;
        //         controlThruster.Calculate(body.bodyData.mass);
        //         mainThruster.Calculate(body.bodyData.mass);

        //         // thrusters = GetComponentsInChildren<Thruster>();
        //         // foreach (Thruster thruster in thrusters)
        //         // {
        //         //     thruster.forwardAngle = Mathf.Abs(Vector3.Angle(transform.forward, thruster.transform.forward));
        //         //     thruster.backwardAngle = Mathf.Abs(Vector3.Angle(transform.forward, -thruster.transform.forward));
        //         //     thruster.leftAngle = Mathf.Abs(Vector3.Angle(transform.forward, -thruster.transform.right));
        //         //     thruster.thrusterRightAngle = Mathf.Abs(Vector3.Angle(transform.forward, thruster.transform.right));
        //         //     thruster.thrusterDownAngle = Mathf.Abs(Vector3.Angle(transform.forward, -thruster.transform.up));
        //         //     thruster.thrusterUpAngle = Mathf.Abs(Vector3.Angle(transform.forward, thruster.transform.up));
        //         //     //thruster.Initalize();

        //         //     //Physics formula Weight * distance = force.
        //         //     //Do some direction checks and get a list of thrusters that points in the direction you want to go.
        //         //     //Using that list:
        //         //     //Max Thruster output* distance to centre = Thruster01Force
        //         //     //Thruster01Force + thruster02Force + ....+Last = Total Thrust Force
        //         //     //Thruster01Force / TotalThrustForce = thruster contribution %
        //         //     //Thruster01.addforce(thrustercontribution % *speed)
        //         //     //Pretty sure u might need use some cos or sin for thrusters that point diagonally.
        //         //     //Then u need to zero out the velocities that is pointing in a different direction caused by the diagonal with other thrusters.
        //         //     //But yea, I would agree with the other comments to fake it.
        //         // }

        //         rotationGains.kp = 6f * rotationGains.frequency * (6f * rotationGains.frequency) * 0.25f;
        //         rotationGains.kd = 4.5f * rotationGains.frequency * rotationGains.damping;
        //     }

        //     private void Update()
        //     {
        //         // if (Time.frameCount % 2 == 0)
        //         // {
        //         //     UpdateThrusters();
        //         // }
        //     }

        //     private void FixedUpdate()
        //     {
        //         force = Vector3.zero;
        //         rotation = rigidbody.rotation;

        //         Vector3 velocity = (Vector3)body.bodyData.velocity;
        //         Vector3 angularVelocity = rigidbody.angularVelocity;

        //         acceleration = (previousVelocity - velocity) / Time.fixedDeltaTime;
        //         angularAcceleration = (previousAngularVelocity - angularVelocity) / Time.fixedDeltaTime;

        //         previousVelocity = velocity;
        //         previousAngularVelocity = angularVelocity;

        //         UpdateRotation();

        //         rigidbody.AddTorque(torque);

        //         force += translation * controlThruster.force;
        //         if (mainEngine == true)
        //         {
        //             force += Vector3.forward * mainThruster.force;
        //         }

        //         body.AddForce(force, PhysicsManager.DeltaTime);
        //     }

        //     private void UpdateRotation()
        //     {
        //         Quaternion wantedRotation = targetRotation * Quaternion.Inverse(rotation);
        //         if (wantedRotation.w < 0)
        //         {
        //             wantedRotation.x = -wantedRotation.x;
        //             wantedRotation.y = -wantedRotation.y;
        //             wantedRotation.z = -wantedRotation.z;
        //             wantedRotation.w = -wantedRotation.w;
        //         }

        //         Vector3 rotationDirection;
        //         float rotationMagnitude;
        //         wantedRotation.ToAngleAxis(out rotationMagnitude, out rotationDirection);
        //         rotationDirection.Normalize();
        //         rotationDirection *= Mathf.Deg2Rad;

        //         torque = (rotationGains.kp * rotationDirection * rotationMagnitude) - (rotationGains.kd * rigidbody.angularVelocity);
        //         Quaternion inertiaWorldRotation = rigidbody.inertiaTensorRotation * rotation;
        //         torque = Quaternion.Inverse(inertiaWorldRotation) * torque;
        //         torque.Scale(rigidbody.inertiaTensor);
        //         torque = inertiaWorldRotation * torque;
        //     }

        //     private void UpdateThrusters()
        //     {
        //         foreach (Thruster thruster in thrusters)
        //         {
        //             float minTargetAngle = 5;

        //             if (mainEngine && thruster.mainDrive)
        //             {
        //                 thruster.StartThruster();
        //                 continue;
        //             }
        //             else
        //             {
        //                 thruster.StopThruster();
        //             }

        //             if (thruster.backwardAngle < minTargetAngle && translation.z > 0.1f && !thruster.mainDrive)
        //             {
        //                 thruster.StartThruster();
        //                 continue;
        //             }
        //             else if (thruster.forwardAngle < minTargetAngle && translation.z < -0.1f && !thruster.mainDrive)
        //             {
        //                 thruster.StartThruster();
        //                 continue;
        //             }
        //             else
        //             {
        //                 thruster.StopThruster();
        //             }

        //             if (thruster.leftAngle < minTargetAngle && translation.x > 0.1f)
        //             {
        //                 thruster.StartThruster();
        //                 continue;
        //             }
        //             else if (thruster.thrusterRightAngle < minTargetAngle && translation.x < -0.1f)
        //             {
        //                 thruster.StartThruster();
        //                 continue;
        //             }
        //             else
        //             {
        //                 thruster.StopThruster();
        //             }

        //             if (thruster.thrusterDownAngle < minTargetAngle && translation.y > 0.1f)
        //             {
        //                 thruster.StartThruster();
        //                 continue;
        //             }
        //             else if (thruster.thrusterUpAngle < minTargetAngle && translation.y < -0.1f)
        //             {
        //                 thruster.StartThruster();
        //                 continue;
        //             }
        //             else
        //             {
        //                 thruster.StopThruster();
        //             }
        //         }
        //     }
        // }

        // [System.Serializable]
        // public class Gains
        // {
        //     public float kp, kd, ki, frequency = 1, damping = 1;
        // }

        // [System.Serializable]
        // public class ThrusterParameters
        // {
        //     public float isp = 1;
        //     public float acceleration;
        //     public float massFlowRate;
        //     public float force;

        //     public void Calculate(double vesselMass)
        //     {
        //         massFlowRate = acceleration * (float)vesselMass / (isp * Constant.G0);
        //         force = massFlowRate * isp * Constant.G0;
        //     }
    }
}
