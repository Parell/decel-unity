using System.Security.Cryptography;
using UnityEngine;

public class Mover : MonoBehaviour
{
    public ThrusterData thrusterData;
    public Quaternion targetRotation;
    [SerializeField] private Quaternion currentRotation;
    public Vector3 moveInput;
    public bool mainDrive;
    public Gains rotationGains;
    public float frequency;
    public float damping;
    public Vector3 torque;
    public Vector3 thrustAcceleration;
    public Vector3 force;
    private Thruster[] thrusters;
    private new Rigidbody rigidbody;
    private Body body;
    private float updateInterval = 0.05f;
    private float updateTimer;

    private void Start()
    {
        rigidbody = GetComponent<Rigidbody>();
        body = GetComponent<Body>();
        thrusters = GetComponentsInChildren<Thruster>();
        thrusterData.Calculate();
        foreach (var thruster in thrusters)
        {
            thruster.forwardAngle = Mathf.Abs(Vector3.Angle(thruster.transform.forward, transform.forward));
            thruster.backwardAngle = Mathf.Abs(Vector3.Angle(thruster.transform.forward, -transform.forward));
            thruster.leftAngle = Mathf.Abs(Vector3.Angle(thruster.transform.forward, -transform.right));
            thruster.thrusterRightAngle = Mathf.Abs(Vector3.Angle(thruster.transform.forward, transform.right));
            thruster.thrusterDownAngle = Mathf.Abs(Vector3.Angle(thruster.transform.forward, -transform.up));
            thruster.thrusterUpAngle = Mathf.Abs(Vector3.Angle(thruster.transform.forward, transform.up));

            thruster.thrusterVerticalPosition = thruster.transform.position.y - transform.position.y;
        }
    }

    public void UpdateLogic()
    {
        updateTimer -= Time.deltaTime;
        if (updateTimer < 0)
        {
            HandleThrusters();
            updateTimer = updateInterval;
        }
    }

    public void FixedUpdateLogic()
    {
        currentRotation = transform.rotation;
        HandleRotation();
    }

    private void FixedUpdate()
    {
        body.AddForce(moveInput * thrusterData.thrusterForce, PhysicsManager.DeltaTime);
        rigidbody.AddTorque(torque);
        thrustAcceleration = (moveInput * thrusterData.thrusterForce) / (float)body.bodyData.mass;
        if (mainDrive == true)
        {
            thrustAcceleration = (moveInput * thrusterData.thrusterForce + (Vector3.forward * thrusterData.mainThrusterForce)) / (float)body.bodyData.mass;
            body.AddForce(Vector3.forward * thrusterData.mainThrusterForce, PhysicsManager.DeltaTime);
        }
    }

    private void HandleRotation()
    {
        rotationGains.kp = (6f * frequency) * (6f * frequency) * 0.25f;
        rotationGains.kd = 4.5f * frequency * damping;
        Vector3 x;
        float xMag;
        Quaternion quaternion = targetRotation * Quaternion.Inverse(currentRotation);
        if (quaternion.w < 0)
        {
            quaternion.x = -quaternion.x;
            quaternion.y = -quaternion.y;
            quaternion.z = -quaternion.z;
            quaternion.w = -quaternion.w;
        }
        quaternion.ToAngleAxis(out xMag, out x);
        x.Normalize();
        x *= Mathf.Deg2Rad;
        torque = rotationGains.kp * x * xMag - rotationGains.kd * rigidbody.angularVelocity;
        Quaternion rotInertia2World = rigidbody.inertiaTensorRotation * currentRotation;
        torque = Quaternion.Inverse(rotInertia2World) * torque;
        torque.Scale(rigidbody.inertiaTensor);
        torque = rotInertia2World * torque;
    }

    private void HandleThrusters()
    {
        var minThrusterAngle = 20;

        foreach (Thruster thruster in thrusters)
        {
            if (mainDrive == true && thruster.mainDrive)
            {
                thruster.StartThruster();
                continue;
            }
            else
            {
                thruster.StopThruster();
            }

            if (thruster.backwardAngle < minThrusterAngle && moveInput.z > 0.1f && !thruster.mainDrive)
            {
                thruster.StartThruster();
                continue;
            }
            else if (thruster.forwardAngle < minThrusterAngle && moveInput.z < -0.1f && !thruster.mainDrive)
            {
                thruster.StartThruster();
                continue;
            }
            else
            {
                thruster.StopThruster();
            }

            if (thruster.leftAngle < minThrusterAngle && moveInput.x > 0.1f)
            {
                thruster.StartThruster();
                continue;
            }
            else if (thruster.thrusterRightAngle < minThrusterAngle && moveInput.x < -0.1f)
            {
                thruster.StartThruster();
                continue;
            }
            else
            {
                thruster.StopThruster();
            }

            if (thruster.thrusterDownAngle < minThrusterAngle && moveInput.y > 0.1f)
            {
                thruster.StartThruster();
                continue;
            }
            else if (thruster.thrusterUpAngle < minThrusterAngle && moveInput.y < -0.1f)
            {
                thruster.StartThruster();
                continue;
            }
            else
            {
                thruster.StopThruster();
            }

            //--------------------------------------Test
            if (thruster.thrusterDownAngle < minThrusterAngle && moveInput.y > 0.1f)
            {
                if (thruster.thrusterVerticalPosition > 0)
                thruster.StartThruster();
                continue;
            }
            else if (thruster.thrusterUpAngle < minThrusterAngle && moveInput.y < -0.1f)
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
