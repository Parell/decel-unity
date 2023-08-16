using UnityEngine;

namespace Decel
{
    [DefaultExecutionOrder(-300)]
    public class LocalCamera : MonoBehaviour
    {
        [SerializeField] private Body body;
        [SerializeField] private Transform bodyTransform;
        public bool lockInputs;
        [SerializeField] private float xSpeed = 100;
        [SerializeField] private float ySpeed = 100;
        [SerializeField] private float scrollSpeed = 10;
        [SerializeField] private float minScrollSpeed = 10;
        [SerializeField] private float maxScrollSpeed = 100000;
        [SerializeField] private float distanceMin = 10;
        [SerializeField] private float distanceMax = 1000;
        private float x;
        private float y;
        private float wantedDistance;
        private float currentDistance;
        private float mouseScroll;
        private Vector3 offset;

        private void Start()
        {
            SwitchBody(PhysicsManager.MainBody);
        }

        public void SwitchBody(Body newBody)
        {
            body = newBody;
            bodyTransform = body.transform;

            //distanceMin = Body.FindBounds(bodyTransform).extents.magnitude * 1.0f;
            Vector3 angles = transform.eulerAngles;
            x = angles.y;
            y = angles.x;
            currentDistance = distanceMin;
            wantedDistance = distanceMin;
            bodyTransform.position = bodyTransform.localPosition + new Vector3(0f, 0f, -currentDistance);
        }

        private void Update()
        {
            Body mainBody = PhysicsManager.MainBody;
            if (body != mainBody)
            {
                SwitchBody(mainBody);
            }

            scrollSpeed = Mathf.Clamp((distanceMin * (currentDistance * 0.1f)) + minScrollSpeed, minScrollSpeed, maxScrollSpeed);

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

            if (body == false) { return; }

            Quaternion rotation = Quaternion.Euler(y, x, 0f);

            wantedDistance = Mathf.Clamp(wantedDistance - (mouseScroll * scrollSpeed), distanceMin, distanceMax);
            currentDistance = Mathf.MoveTowards(currentDistance, wantedDistance, Time.deltaTime * scrollSpeed * 2f);

            Vector3 negativeDistance = new Vector3(0f, 0f, -currentDistance);
            Vector3 position = bodyTransform.position + bodyTransform.InverseTransformVector(offset) + (rotation * negativeDistance);

            transform.SetPositionAndRotation(position, rotation);
        }
    }
}
