using System.Drawing;
using UnityEngine;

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
        foreach (var thruster in thrusters)
        {
            thruster.forwardAngle = Mathf.Abs(Vector3.Angle(transform.forward, thruster.transform.forward));
            thruster.backwardAngle = Mathf.Abs(Vector3.Angle(transform.forward, -thruster.transform.forward));
            thruster.leftAngle = Mathf.Abs(Vector3.Angle(transform.forward, -thruster.transform.right));
            thruster.thrusterRightAngle = Mathf.Abs(Vector3.Angle(transform.forward, thruster.transform.right));
            thruster.thrusterDownAngle = Mathf.Abs(Vector3.Angle(transform.forward, -thruster.transform.up));
            thruster.thrusterUpAngle = Mathf.Abs(Vector3.Angle(transform.forward, thruster.transform.up));
            //thruster.Initalize();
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

        Vector3 velocity = _rigidbody.velocity;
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

        torque = rotationGains.kp * rotationDirection * rotationMagnitude - rotationGains.kd * _rigidbody.angularVelocity;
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

