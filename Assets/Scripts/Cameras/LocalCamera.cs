using UnityEngine;

public class LocalCamera : MonoBehaviour
{
    [SerializeField] private Transform target;
    public bool input;
    [SerializeField] private Vector3 offsetPosition;
    [SerializeField] private float defaultDistance;
    [SerializeField] private float zoomSpeed = 10f;
    [SerializeField] private float xSpeed = 100;
    [SerializeField] private float ySpeed = 100;
    [SerializeField] private float scrollSpeed;
    [SerializeField] private float distanceMin = 10;
    [SerializeField] private float distanceMax = 1000;
    private float x;
    private float y;
    private Vector3 currentPosition;
    private float wantedDistance;
    private float currentDistance;
    private float mouseScroll;

    private void Start()
    {
        transform.parent = target;
        Vector3 angles = transform.eulerAngles;
        x = angles.y;
        y = angles.x;
        currentDistance = defaultDistance;
        wantedDistance = defaultDistance;
    }

    private void Update()
    {
        if (!input) { return; }
        if (Vector3.Dot(transform.up, Vector3.up) <= -0.001f)
        {
            x -= Input.GetAxisRaw("Mouse X") * xSpeed * 0.02f;
        }
        else
        {
            x += Input.GetAxisRaw("Mouse X") * xSpeed * 0.02f;
        }

        y -= Input.GetAxisRaw("Mouse Y") * ySpeed * 0.02f;

        mouseScroll = Input.GetAxis("Mouse ScrollWheel");
    }

    private void FixedUpdate()
    {
        if (!target) { return; }

        Quaternion rotation = Quaternion.Euler(y, x, 0);

        wantedDistance = Mathf.Clamp(wantedDistance - mouseScroll * scrollSpeed, distanceMin, distanceMax);
        currentDistance = Mathf.MoveTowards(currentDistance, wantedDistance, Time.deltaTime * zoomSpeed);

        Vector3 negDistance = new Vector3(0.0f, 0.0f, -currentDistance);

        currentPosition = target.position + offsetPosition;

        Vector3 position = rotation * negDistance + currentPosition;

        transform.rotation = rotation;
        transform.position = position;
    }
}
