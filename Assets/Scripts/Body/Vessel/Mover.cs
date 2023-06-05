using UnityEngine;

public class Mover : MonoBehaviour
{
    [SerializeField] private ThrusterData thrusterData;
    public Quaternion targetAttitude;
    [SerializeField] private Quaternion currentAttitude;
    public Vector3 translationInputs;
    public float throttle;
    public float occupantsDistance;
    [SerializeField] private Gains rotationGains;
    [SerializeField] private float frequency;
    [SerializeField] private float damping;
    public Vector3 torque;
    public Vector3d inducedAccelerations;

    private Thruster[] thrusters;
    private Rigidbody _rigidbody;
    private Body body;
    private Vector3d previousVelocity;
    private Vector3 previousAngularVelocity;

    private void Start()
    {
        _rigidbody = GetComponent<Rigidbody>();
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
        if (Time.frameCount % 10 == 0)
        {
            HandleThrusters();
        }
    }

    public void FixedUpdateLogic()
    {
        var velocity = body.bodyData.velocity + OriginManager.instance.velocityFrame;
        var angularVelocity = _rigidbody.angularVelocity;

        inducedAccelerations = ((previousVelocity - velocity) +
            (Vector3d)(previousAngularVelocity - angularVelocity)) / PhysicsManager.DeltaTime;

        previousVelocity = velocity;
        previousAngularVelocity = _rigidbody.angularVelocity;

        currentAttitude = transform.rotation;
        HandleRotation();

        _rigidbody.AddTorque(torque);
        var thrusters = translationInputs * thrusterData.thrusterForce;
        var mainThrusters = Vector3.forward * thrusterData.mainThrusterForce * throttle;
        body.AddForce(thrusters + mainThrusters, PhysicsManager.DeltaTime);
    }

    private void HandleRotation()
    {
        rotationGains.kp = (6f * frequency) * (6f * frequency) * 0.25f;
        rotationGains.kd = 4.5f * frequency * damping;
        Vector3 x;
        float xMag;
        Quaternion quaternion = targetAttitude * Quaternion.Inverse(currentAttitude);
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
        torque = rotationGains.kp * x * xMag - rotationGains.kd * _rigidbody.angularVelocity;
        Quaternion rotInertia2World = _rigidbody.inertiaTensorRotation * currentAttitude;
        torque = Quaternion.Inverse(rotInertia2World) * torque;
        torque.Scale(_rigidbody.inertiaTensor);
        torque = rotInertia2World * torque;
    }

    private void HandleThrusters()
    {
        var minThrusterAngle = 20;

        foreach (Thruster thruster in thrusters)
        {
            if (throttle > 0 && thruster.mainDrive)
            {
                thruster.StartThruster();
                continue;
            }
            else
            {
                thruster.StopThruster();
            }

            if (thruster.backwardAngle < minThrusterAngle && translationInputs.z > 0.1f && !thruster.mainDrive)
            {
                thruster.StartThruster();
                continue;
            }
            else if (thruster.forwardAngle < minThrusterAngle && translationInputs.z < -0.1f && !thruster.mainDrive)
            {
                thruster.StartThruster();
                continue;
            }
            else
            {
                thruster.StopThruster();
            }

            if (thruster.leftAngle < minThrusterAngle && translationInputs.x > 0.1f)
            {
                thruster.StartThruster();
                continue;
            }
            else if (thruster.thrusterRightAngle < minThrusterAngle && translationInputs.x < -0.1f)
            {
                thruster.StartThruster();
                continue;
            }
            else
            {
                thruster.StopThruster();
            }

            if (thruster.thrusterDownAngle < minThrusterAngle && translationInputs.y > 0.1f)
            {
                thruster.StartThruster();
                continue;
            }
            else if (thruster.thrusterUpAngle < minThrusterAngle && translationInputs.y < -0.1f)
            {
                thruster.StartThruster();
                continue;
            }
            else
            {
                thruster.StopThruster();
            }

            //--------------------------------------Test
            if (thruster.thrusterDownAngle < minThrusterAngle && translationInputs.y > 0.1f)
            {
                if (thruster.thrusterVerticalPosition > 0)
                    thruster.StartThruster();
                continue;
            }
            else if (thruster.thrusterUpAngle < minThrusterAngle && translationInputs.y < -0.1f)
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
