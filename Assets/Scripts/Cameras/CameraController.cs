using UnityEngine;

public class CameraController : MonoBehaviour
{
    public Transform target;
    [SerializeField] private float defaultDistance;
    [SerializeField] private Vector3 offsetPosition;
    [SerializeField] private Vector3 defaultPosition;
    [SerializeField] private float zoomSpeed = 0.1f;
    [SerializeField] private float wantedDistance;
    [SerializeField] private float currentDistance;
    [SerializeField] private float panSpeed = 0.1f;
    [SerializeField] private Vector3 wantedPosition;
    [SerializeField] private Vector3 currentPosition;
    [SerializeField] private float xSpeed = 120;
    [SerializeField] private float ySpeed = 120;
    [SerializeField] private float zSpeed = 20;
    [SerializeField] private float distanceMin = 1f;
    [SerializeField] private float distanceMax = 1000;
    [SerializeField] private Vector2 firstMousePosition;
    [SerializeField] private int unlockThreshold = 5;
    [SerializeField] private bool spinUnlocked = false;
    [SerializeField] private float x = 0.0f;
    [SerializeField] private float y = 0.0f;

    private void Start()
    {
        Initialize();
    }

    public void Initialize()
    {
        Vector3 angles = transform.eulerAngles;
        x = angles.y;
        y = angles.x;

        currentDistance = defaultDistance;
        wantedDistance = defaultDistance;

        target = GameController.Instance.selectedObject;
    }

    private void LateUpdate()
    {
        zSpeed = Mathf.Pow(currentDistance, 0.9f);

        if (Input.GetKeyDown(KeyCode.Mouse1))
        {
            firstMousePosition = Input.mousePosition;
        }

        if (Input.GetKey(KeyCode.Mouse1))
        {
            if (!spinUnlocked)
            {
                if (Vector2.Distance(Input.mousePosition, firstMousePosition) >= unlockThreshold)
                {
                    spinUnlocked = true;

                    Cursor.visible = false;
                    Cursor.lockState = CursorLockMode.Locked;
                }
            }
        }

        if (Input.GetKeyUp(KeyCode.Mouse1))
        {
            spinUnlocked = false;

            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }

        if (target)
        {
            Quaternion rotation = Quaternion.Euler(y, x, 0);

            wantedDistance = Mathf.Clamp(wantedDistance - Input.GetAxis("Mouse ScrollWheel") * zSpeed, distanceMin, distanceMax);
            currentDistance = Mathf.Lerp(currentDistance, wantedDistance, zoomSpeed);

            Vector3 negDistance = new Vector3(0.0f, 0.0f, -currentDistance);

            wantedPosition = target.position + offsetPosition;
            currentPosition = Vector3.Lerp(currentPosition, wantedPosition, panSpeed);

            Vector3 position = rotation * negDistance + currentPosition;

            transform.rotation = rotation;
            transform.position = position;

            if (spinUnlocked)
            {
                if (Vector3.Dot(transform.up, Vector3.up) <= -0.001f)
                {
                    x -= Input.GetAxisRaw("Mouse X") * xSpeed * 0.02f;
                }
                else
                {
                    x += Input.GetAxisRaw("Mouse X") * xSpeed * 0.02f;
                }

                y -= Input.GetAxisRaw("Mouse Y") * ySpeed * 0.02f;
            }
            else
            {
                transform.rotation = rotation;
                transform.position = position;
            }
        }
    }
}
