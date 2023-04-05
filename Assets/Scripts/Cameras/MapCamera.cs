using UnityEngine;

public class MapCamera : MonoBehaviour
{
    public Transform target;
    [SerializeField] private Vector3 defaultPosition;
    [SerializeField] private float zoomLerpSpeed = 0.1f;
    [SerializeField] private float panLerpSpeed = 0.1f;
    [SerializeField] private float returnPanLerpSpeed = 0.1f;
    [SerializeField] private float xSpeed = 120;
    [SerializeField] private float ySpeed = 120;
    [SerializeField] private float zSpeed = 20;
    [SerializeField] private float yMinLimit = -80;
    [SerializeField] private float yMaxLimit = 80;
    [SerializeField] private float distanceMin = 1;
    [SerializeField] private float distanceMax = 1000;
    [SerializeField] private int unlockThreshold = 5;
    [SerializeField] private bool spinUnlocked;
    private Vector2 firstMousePosition;
    private float x;
    private float y;
    private Vector3 wantedPosition;
    private Vector3 currentPosition;
    private float wantedDistance;
    private float currentDistance;

    private void Start()
    {
        Vector3 angles = transform.eulerAngles;
        x = angles.y;
        y = angles.x;

        currentDistance = Mathf.Abs(defaultPosition.magnitude);
        wantedDistance = Mathf.Abs(defaultPosition.magnitude);
    }

    private void LateUpdate()
    {
        if (target)
        {
            zSpeed = Mathf.Pow(currentDistance, 0.9f);

            if (Input.GetKeyDown(KeyCode.Mouse1))
            {
                firstMousePosition = Input.mousePosition;
            }

            if (Input.GetKey(KeyCode.Mouse1))
            {
                if (Vector2.Distance(Input.mousePosition, firstMousePosition) >= unlockThreshold && spinUnlocked == false)
                {
                    spinUnlocked = true;

                    Cursor.visible = false;
                    Cursor.lockState = CursorLockMode.Locked;
                }
            }

            if (Input.GetKeyUp(KeyCode.Mouse1))
            {
                spinUnlocked = false;

                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
            }

            if (spinUnlocked)
            {
                x += Input.GetAxis("Mouse X") * xSpeed * 0.02f;
                y -= Input.GetAxis("Mouse Y") * ySpeed * 0.02f;

                y = ClampAngle(y, yMinLimit, yMaxLimit);
            }
            else
            {
                Vector3 offset = Vector3.zero;

                transform.rotation = Quaternion.Lerp(transform.rotation, Quaternion.Euler(target.rotation.eulerAngles), returnPanLerpSpeed);
                transform.localPosition = Vector3.Lerp(transform.localPosition - offset, defaultPosition, returnPanLerpSpeed);
            }

            Quaternion rotation = Quaternion.Euler(y, x, 0);

            wantedDistance = Mathf.Clamp(wantedDistance - Input.GetAxis("Mouse ScrollWheel") * zSpeed, distanceMin, distanceMax);
            currentDistance = Mathf.Lerp(currentDistance, wantedDistance, zoomLerpSpeed);

            Vector3 negDistance = new Vector3(0.0f, 0.0f, -currentDistance);

            wantedPosition = target.position;
            currentPosition = Vector3.Lerp(currentPosition, wantedPosition, panLerpSpeed);

            Vector3 position = rotation * negDistance + currentPosition;

            transform.rotation = rotation;
            transform.position = position;
        }
    }

    private float ClampAngle(float angle, float min, float max)
    {
        if (angle < -360F)
        {
            angle += 360F;
        }
        if (angle > 360F)
        {
            angle -= 360F;
        }

        return Mathf.Clamp(angle, min, max);
    }
}

