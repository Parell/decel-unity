using UnityEngine;

namespace Decel
{
    [DefaultExecutionOrder(1)]
    public class LocalCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        public bool lockInput;
        //[SerializeField] private Vector2 lookLimits = new Vector2(60, 60);
        [SerializeField] private Vector3 sensitivity = new Vector3(1, 1, 60);
        [SerializeField] private Vector3 velocity;
        [SerializeField] private float scrollSpeed = 10;
        [SerializeField] private float minScrollSpeed = 10;
        [SerializeField] private float maxScrollSpeed = 100000;
        [SerializeField] private float distanceMin = 10;
        [SerializeField] private float distanceMax = 1000;
        [SerializeField] private Vector3 offset;
        private float wantedDistance;
        private float currentDistance;
        private float mouseScroll;

        private void OnEnable()
        {
            //wantedDistance = (target.position - transform.position).magnitude;
            currentDistance = wantedDistance;
        }

        private void Update()
        {
            UpdateCamera();
        }

        private void UpdateCamera()
        {
            if (!target) { return; }

            var lookInputs = new Vector3();
            if (lockInput == false)
            {
                lookInputs = new Vector3(
                -Input.GetAxisRaw("Mouse Y") * sensitivity.y,
                Input.GetAxisRaw("Mouse X") * sensitivity.x,
                Input.GetAxisRaw("Rotate Z") * sensitivity.z * Time.unscaledDeltaTime);
                mouseScroll = Input.GetAxis("Mouse ScrollWheel");
            }

            transform.Rotate(lookInputs);
            scrollSpeed = Mathf.Clamp((distanceMin * (currentDistance * 0.1f)) + minScrollSpeed, minScrollSpeed, maxScrollSpeed);
            wantedDistance = Mathf.Clamp(wantedDistance - (mouseScroll * scrollSpeed), distanceMin, distanceMax);
            currentDistance = Mathf.MoveTowards(currentDistance, wantedDistance, Time.unscaledDeltaTime * scrollSpeed * 2f);
            Vector3 negativeDistance = new Vector3(0f, 0f, -currentDistance);
            Vector3 position = target.transform.position + target.transform.InverseTransformVector(offset) + (transform.rotation * negativeDistance);
            transform.position = position;
        }
    }
}