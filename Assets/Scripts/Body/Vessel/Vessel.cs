using UnityEngine;

public class Vessel : MonoBehaviour
{
    public string vesselName;
    public bool controlable;
    public bool disabled;
    public float disabledTimer;
    public bool retrogradeAttitude;
    public bool maneuverAttitude;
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
            if (CursorManager.instance && CursorManager.MouseOverUI) { return; }
            PhysicsManager.TimeScale = 1;
            if (retrogradeAttitude)
            {
                mover.targetAttitude = Quaternion.LookRotation(
                    cameraTransform.TransformDirection(Vector3.back), Vector3.up);
            }
            else
            {
                mover.targetAttitude = cameraTransform.rotation;
            }
        }

        if (Quaternion.Angle(mover.targetAttitude, transform.rotation) < minThrustAngle && mainEngine)
        {
            mover.throttle = 1;
        }
        else
        {
            mover.throttle = 0;
        }

        mover.throttle = Mathf.Clamp01(mover.throttle);

        if (Input.GetKey(KeyCode.W))
        {
            if (Input.GetKeyDown(KeyCode.W))
            {
                mover.translationInputs.z = 1;
                retrogradeAttitude = false;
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
                    if (body.relitiveVelocity != Vector3d.zero)
                    {
                        mover.targetAttitude = Quaternion.LookRotation(-(Vector3)body.relitiveVelocity, Vector3.up);
                    }
                    else
                    {
                        mover.targetAttitude = Quaternion.LookRotation(cameraTransform.TransformDirection(Vector3.back), Vector3.up);
                    }

                    mover.translationInputs.z = 0;
                }
                lastTapTime = Time.time;
            }
        }
        else
        {
            mover.translationInputs.z = 0;
        }

        if (Input.GetKeyDown(KeyCode.LeftShift))
        {
            mainEngine = !mainEngine;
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
