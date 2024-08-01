using UnityEngine;

namespace Decel
{
    [DefaultExecutionOrder(1)]
    public class LocalCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private Vector3 offset;
        [SerializeField] private Vector3 sensitivity = new Vector3(1, 1, 60);
        [SerializeField] private float scrollSpeed;
        [SerializeField] private Vector2 minMaxScrollSpeed;
        [SerializeField] private float wantedDistance;
        [SerializeField] private float currentDistance;
        [SerializeField] private float minPadding;
        [SerializeField] private Vector2 minMaxDistance;
        [SerializeField] private LayerMask pullLayerMask;
        private Transform lastTarget;
        private Vector3 startOffset;

        private void Start()
        {
            startOffset = offset;
        }

        private void Update()
        {
            if (target != null)
            {
                UpdateCamera();
            }

            if (lastTarget != target)
            {
                Vector3 extents = Body.FindBounds(target).extents;
                //minMaxDistance.x = extents.magnitude;
                wantedDistance = extents.magnitude + minPadding;
                currentDistance = wantedDistance;
            }

            lastTarget = target;
        }

        public void CameraShake(float magnitude = 1)
        {
            offset = startOffset + Random.insideUnitSphere * magnitude;
        }

        private void UpdateCamera()
        {
            Vector3 lookInput = new Vector3(
            Input.GetAxisRaw("Mouse Y") * sensitivity.y,
            Input.GetAxisRaw("Mouse X") * sensitivity.x,
            Input.GetAxisRaw("Rotate Z") * sensitivity.z * Time.unscaledDeltaTime);
            float scrollInput = Input.GetKey(KeyCode.LeftAlt) ? 0 : Input.GetAxis("Mouse ScrollWheel");

            transform.Rotate(lookInput);
            scrollSpeed = Mathf.Clamp(currentDistance - minMaxDistance.x + minMaxScrollSpeed.x, minMaxScrollSpeed.x, minMaxScrollSpeed.y);
            wantedDistance = Mathf.Clamp(wantedDistance - (scrollInput * scrollSpeed), minMaxDistance.x, minMaxDistance.y);
            currentDistance = Mathf.MoveTowards(currentDistance, wantedDistance, Time.unscaledDeltaTime * scrollSpeed * 2f);
            Vector3 negativeDistance = new Vector3(0f, 0f, -currentDistance);
            Vector3 position = target.position + transform.TransformVector(offset) + (transform.rotation * negativeDistance);

            RaycastHit hit;
            if (Physics.Linecast(target.position, position, out hit, pullLayerMask))
            {
                position = new Vector3(hit.point.x + hit.normal.x * 0.5f, hit.point.y + hit.normal.y * 0.5f, hit.point.z + hit.normal.z * 0.5f);
            }

            transform.position = position;
        }
    }
}