using UnityEngine;

public class LocalCamera : MonoBehaviour
{
    public Transform target;
    [SerializeField] private Vector3 offsetPosition;
    [SerializeField] private float defaultDistance;
    [SerializeField] private float zoomLerpSpeed = 0.1f;
    [SerializeField] private float panLerpSpeed = 0.1f;
    [SerializeField] private float xSpeed = 120;
    [SerializeField] private float ySpeed = 120;
    [SerializeField] private float zSpeed = 20;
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

        currentDistance = defaultDistance;
        wantedDistance = defaultDistance;
    }

    private void LateUpdate()
    {
        if (target)
        {
            zSpeed = Mathf.Pow(currentDistance, 0.9f);
                    spinUnlocked = true;

                    Cursor.visible = false;
                    Cursor.lockState = CursorLockMode.Locked;

            //if (Input.GetKeyDown(KeyCode.Mouse1))
            //{
            //    firstMousePosition = Input.mousePosition;
            //}

            //if (Input.GetKey(KeyCode.Mouse1))
            //{
            //    if (Vector2.Distance(Input.mousePosition, firstMousePosition) >= unlockThreshold && spinUnlocked == false)
            //    {
            //      spinUnlocked = true;

            //      Cursor.visible = false;
            //         Cursor.lockState = CursorLockMode.Locked;
            //    }
            //}

            //if (Input.GetKeyUp(KeyCode.Mouse1))
            //{
            //    spinUnlocked = false;

            //    Cursor.visible = true;
            //    Cursor.lockState = CursorLockMode.None;
            //}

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

            Quaternion rotation = Quaternion.Euler(y, x, 0);

            wantedDistance = Mathf.Clamp(wantedDistance - Input.GetAxis("Mouse ScrollWheel") * zSpeed, distanceMin, distanceMax);
            currentDistance = Mathf.Lerp(currentDistance, wantedDistance, zoomLerpSpeed);

            Vector3 negDistance = new Vector3(0.0f, 0.0f, -currentDistance);

            wantedPosition = target.position + offsetPosition;
            currentPosition = Vector3.Lerp(currentPosition, wantedPosition, panLerpSpeed);

            Vector3 position = rotation * negDistance + currentPosition;

            transform.rotation = rotation;
            transform.position = position;
        }
    }
}
