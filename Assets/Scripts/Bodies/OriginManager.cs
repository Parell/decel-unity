using UnityEngine;

namespace Decel
{
    [DefaultExecutionOrder(-200)]
    public class OriginManager : MonoBehaviour
    {
        public static OriginManager instance;
        [SerializeField] private Transform localCamera;
        [SerializeField] private Transform scaledCamera;
        [SerializeField] private int threshold = 10000;
        [SerializeField] private Vector3d localOrigin;
        [SerializeField] private Vector3d scaledOrigin;
        [SerializeField] private int velocityThreshold = 700;
        [SerializeField] private Vector3d velocity;

        private void Awake()
        {
            instance = this;
        }

        private void FixedUpdate()
        {
            UpdateOrigins();
            UpdateVelocity();
        }

        private void UpdateVelocity()
        {
            Body mainBody = PhysicsManager.MainBody;

            if (mainBody.bodyData.velocity.magnitude > velocityThreshold)
            {
                foreach (Body body in PhysicsManager.Bodies)
                {
                    if (body == mainBody) { continue; }

                    if (body.lowPhysics)
                    {
                        body._rigidbody.velocity -= mainBody._rigidbody.velocity;
                    }
                    else
                    {
                        body.bodyData.velocity -= mainBody.bodyData.velocity;
                    }
                }

                if (mainBody.lowPhysics)
                {
                    velocity += (Vector3d)mainBody._rigidbody.velocity;
                    mainBody._rigidbody.velocity = Vector3.zero;
                }
                else
                {
                    velocity += mainBody.bodyData.velocity;
                    mainBody.bodyData.velocity = Vector3d.zero;
                }
            }
        }

        private void UpdateOrigins()
        {
            Vector3 localPosition = localCamera.position;
            if (localPosition.magnitude > threshold)
            {
                localOrigin += (Vector3d)localPosition;

                foreach (Body body in PhysicsManager.Bodies)
                {
                    body.bodyData.position -= (Vector3d)localPosition;
                    body._rigidbody.MovePosition(body._rigidbody.position - localPosition);
                }

            }

            Vector3 scaledPosition = scaledCamera.position;
            if (scaledPosition.magnitude > threshold)
            {
                scaledOrigin += (Vector3d)scaledPosition;
                MoveLineRenderers(scaledPosition);
            }
        }

        private void MoveLineRenderers(Vector3 referencePosition)
        {
            LineRenderer[] lines = FindObjectsOfType<LineRenderer>();
            foreach (LineRenderer line in lines)
            {
                Vector3[] positions = new Vector3[line.positionCount];

                int positionCount = line.GetPositions(positions);
                for (int i = 0; i < positionCount; ++i)
                    positions[i] -= referencePosition;

                line.SetPositions(positions);
            }
        }

        public static Vector3d LocalOrigin
        {
            get { return instance.localOrigin; }
        }

        public static Vector3d ScaledOrigin
        {
            get { return instance.scaledOrigin; }
        }

        public static Vector3d Velocity
        {
            get { return instance.velocity; }
        }
    }
}
