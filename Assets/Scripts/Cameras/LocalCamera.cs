using UnityEngine;

public class LocalCamera : MonoBehaviour
{
    public Transform target;
    [SerializeField] private Vector3 offsetPosition;
    [SerializeField] private float defaultDistance;
    [SerializeField] private float zoomLerpSpeed = 0.1f;
    [SerializeField] private float xSpeed = 120;
    [SerializeField] private float ySpeed = 120;
    [SerializeField] private float zSpeed;
    [SerializeField] private float distanceMin = 1;
    [SerializeField] private float distanceMax = 1000;
    private float x;
    private float y;
    private Vector3 currentPosition;
    private float wantedDistance;
    private float currentDistance;
    private float mouseScroll;

    private void Start()
    {
        Vector3 angles = transform.eulerAngles;
        x = angles.y;
        y = angles.x;

        currentDistance = defaultDistance;
        wantedDistance = defaultDistance;
    }

    private void Update()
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

        mouseScroll = Input.GetAxis("Mouse ScrollWheel");
    }

    private void FixedUpdate()
    {
        if (!target) { return; }

        Quaternion rotation = Quaternion.Euler(y, x, 0);

        wantedDistance = Mathf.Clamp(wantedDistance - mouseScroll * zSpeed, distanceMin, distanceMax);
        currentDistance = SmoothDamp.Move(currentDistance, wantedDistance, zoomLerpSpeed, Time.deltaTime);

        Vector3 negDistance = new Vector3(0.0f, 0.0f, -currentDistance);

        currentPosition = target.position + offsetPosition;

        Vector3 position = rotation * negDistance + currentPosition;

        transform.rotation = rotation;
        transform.position = position;
    }
}
