using UnityEngine;

namespace Decel
{
    public class LocalCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        public bool lockInput;
        [SerializeField] private Vector3 sensitivity = new Vector3(1, 1, 60);
        [SerializeField] private float scrollSpeed = 10;
        [SerializeField] private float minScrollSpeed = 10;
        [SerializeField] private float maxScrollSpeed = 100000;
        [SerializeField] private float distanceMin = 10;
        [SerializeField] private float distanceMax = 1000;
        private float wantedDistance;
        private float currentDistance;
        private float mouseScroll;
        private Vector3 offset;

        public void SwitchTarget(Transform newTarget)
        {
            target = newTarget;
            //distanceMin = PhysicsManager.LocalBounds(targetTransform).extents.magnitude;
            currentDistance = distanceMin;
            wantedDistance = distanceMin;
            transform.position = target.localPosition + new Vector3(0f, 0f, -currentDistance);
        }

        private void Update()
        {
            if (target == null) { return; }
            if (PhysicsManager.MainBody != null)
            {
                SwitchTarget(PhysicsManager.MainBody.transform);
                return;
            }

            UpdateCamera();
        }

        private void UpdateCamera()
        {
            var lookInputs = new Vector3();
            if (lockInput == false)
            {
                lookInputs = new Vector3(
                -Input.GetAxisRaw("Mouse Y") * sensitivity.y,
                Input.GetAxisRaw("Mouse X") * sensitivity.x,
                Input.GetAxisRaw("Rotate Z") * sensitivity.z * Time.deltaTime);
                mouseScroll = Input.GetAxis("Mouse ScrollWheel");
            }

            transform.Rotate(lookInputs);
            scrollSpeed = Mathf.Clamp((distanceMin * (currentDistance * 0.1f)) + minScrollSpeed, minScrollSpeed, maxScrollSpeed);
            wantedDistance = Mathf.Clamp(wantedDistance - (mouseScroll * scrollSpeed), distanceMin, distanceMax);
            currentDistance = Mathf.MoveTowards(currentDistance, wantedDistance, Time.deltaTime * scrollSpeed * 2f);
            Vector3 negativeDistance = new Vector3(0f, 0f, -currentDistance);
            Vector3 position = target.position + target.InverseTransformVector(offset) + (transform.rotation * negativeDistance);
            transform.position = position;
        }
    }
}