using UnityEngine;

[DefaultExecutionOrder(-300)]
public class LocalCamera : MonoBehaviour
{
    [SerializeField] private float xSpeed = 100;
    [SerializeField] private float ySpeed = 100;
    public bool lockInputs;
    [SerializeField] private float scrollSpeed = 10;
    [SerializeField] private float minScrollSpeed = 10;
    [SerializeField] private float maxScrollSpeed = 100000;
    [SerializeField] private float distanceMin = 10;
    [SerializeField] private float distanceMax = 1000;
    private Transform target;
    private float x;
    private float y;
    private float wantedDistance;
    private float currentDistance;
    private float mouseScroll;
    private Vector3 offset;

    private void Awake()
    {
        PhysicsManager.OnMainBodyChange += OnMainBodyChangeHandle;
    }

    private void OnMainBodyChangeHandle(Body newMainBody)
    {
        target = newMainBody.transform;
        distanceMin = target.GetComponentInChildren<Collider>().bounds.extents.magnitude * 1.2f;

        Vector3 angles = transform.eulerAngles;
        x = angles.y;
        y = angles.x;
        currentDistance = distanceMin;
        wantedDistance = distanceMin;

        target.position = target.localPosition + new Vector3(0f, 0f, -currentDistance);
    }

    private void Update()
    {
        scrollSpeed = Mathf.Clamp(distanceMin * (currentDistance * 0.01f) + minScrollSpeed, minScrollSpeed, maxScrollSpeed);

        if (lockInputs == false)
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

        if (target == false) { return; }

        Quaternion rotation = Quaternion.Euler(y, x, 0f);

        wantedDistance = Mathf.Clamp(wantedDistance - mouseScroll * scrollSpeed, distanceMin, distanceMax);
        currentDistance = Mathf.MoveTowards(currentDistance, wantedDistance, Time.deltaTime * scrollSpeed * 2f);

        Vector3 negativeDistance = new Vector3(0f, 0f, -currentDistance);
        Vector3 position = target.position + target.InverseTransformVector(offset) + rotation * negativeDistance;

        transform.SetPositionAndRotation(position, rotation);
    }
}
