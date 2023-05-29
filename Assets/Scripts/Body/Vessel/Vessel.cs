using UnityEngine;

public class Vessel : MonoBehaviour
{
    public bool controlable;
    public bool disabled;
    public float disabledTimer;
    public bool retrogradeAttitude;
    public bool maneuverAttitude;
    public bool lockThrottle;
    public bool mainEngine;
    [SerializeField] private float minThrustAngle = 20;
    [SerializeField] private float tapSpeed = 0.3f;
    private float lastTapTime;
    private Transform cameraTransform;
    private Mover mover;
    private Body body;

    private void Start()
    {
        cameraTransform = Camera.main.transform;
        mover = GetComponent<Mover>();
        body = GetComponent<Body>();
    }

    private void Update()
    {
        Inputs();
        mover.UpdateLogic();
    }

    private void FixedUpdate()
    {
        mover.FixedUpdateLogic();
    }

    private void Inputs()
    {
        if (!controlable) { return; }
        if (disabledTimer <= 0)
        {
            disabled = false;
            disabledTimer = 0;
        }
        if (disabled)
        {
            disabledTimer -= Time.deltaTime;
            return;
        }

        if (Input.GetMouseButton(1))
        {
            PhysicsManager.TimeScale = 1;
            if (retrogradeAttitude)
            {
                mover.targetAttitude = Quaternion.LookRotation(
                    cameraTransform.TransformDirection(Vector3.back), Vector3.up);
            }
            else if (maneuverAttitude)
            {

            }
            else
            {
                mover.targetAttitude = cameraTransform.rotation;
            }
        }

        mover.throttle = Mathf.Clamp01(mover.throttle);

        if (Input.GetKeyDown(KeyCode.T))
        {
            mover.attitudeControl = !mover.attitudeControl;
        }

        if (Input.GetKeyDown(KeyCode.Alpha1))
        {
            retrogradeAttitude = false;
            maneuverAttitude = !maneuverAttitude;
        }

        if (Quaternion.Angle(mover.targetAttitude, transform.rotation) < minThrustAngle && mainEngine)
        {
            mover.throttle = 1;
        }
        else
        {
            mover.throttle = 0;
        }

        if (Input.GetKey(KeyCode.W))
        {
            if (Input.GetKeyDown(KeyCode.W))
            {
                mover.translationInputs.z = 1;
                retrogradeAttitude = false;

                if ((Time.time - lastTapTime) < tapSpeed)
                {
                    mainEngine = true;
                    mover.translationInputs.z = 0;
                }
                lastTapTime = Time.time;
            }
        }
        else if (Input.GetKey(KeyCode.S))
        {
            if (Input.GetKeyDown(KeyCode.S))
            {
                mover.translationInputs.z = -1;
                if ((Time.time - lastTapTime) < tapSpeed)
                {
                    retrogradeAttitude = true;
                    mover.targetAttitude = Quaternion.LookRotation(
                        -(Vector3)body.bodyData.relitiveVelocity, Vector3.up);
                    mainEngine = true;
                    mover.translationInputs.z = 0;
                }
                lastTapTime = Time.time;
            }
        }
        else
        {
            mover.translationInputs.z = 0;
            mainEngine = false;
        }

        if (Input.GetKeyDown(KeyCode.LeftShift))
        {
            lockThrottle = !lockThrottle;
        }

        if (lockThrottle)
        {
            mover.throttle = 1;
        }

        if (Input.GetKey(KeyCode.D))
        {
            mover.translationInputs.x = 1;
        }
        else if (Input.GetKey(KeyCode.A))
        {
            mover.translationInputs.x = -1;
        }
        else
        {
            mover.translationInputs.x = 0;
        }

        if (Input.GetKey(KeyCode.R))
        {
            mover.translationInputs.y = 1;
        }
        else if (Input.GetKey(KeyCode.F))
        {
            mover.translationInputs.y = -1;
        }
        else
        {
            mover.translationInputs.y = 0;
        }
    }
}
