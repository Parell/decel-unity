using UnityEngine;

namespace Decel
{
    [DefaultExecutionOrder(-100)]
    public class OriginManager : MonoBehaviour
    {
        public static OriginManager instance;
        [SerializeField] private Transform localObject;
        [SerializeField] private Transform scaledObject;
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
            UpdateVelocity();
            UpdateOrigin();
        }

        private void UpdateVelocity()
        {
            Body mainBody = PhysicsManager.MainBody;

            if (mainBody.bodyData.velocity.magnitude > velocityThreshold)
            {
                foreach (Body body in PhysicsManager.Bodies)
                {
                    if (body == mainBody) { continue; }

                    if (body.physicsMode == Body.PhysicsModes.Low)
                    {
                        body.rigidbody.velocity -= mainBody.rigidbody.velocity;
                    }
                    else
                    {
                        body.bodyData.velocity -= mainBody.bodyData.velocity;
                    }
                }

                if (mainBody.physicsMode == Body.PhysicsModes.Low)
                {
                    velocity += (Vector3d)mainBody.rigidbody.velocity;
                    mainBody.rigidbody.velocity = Vector3.zero;
                }
                else
                {
                    velocity += mainBody.bodyData.velocity;
                    mainBody.bodyData.velocity = Vector3d.zero;
                }
            }
        }

        private void UpdateOrigin()
        {
            Vector3 localPosition = localObject.position;
            if (localPosition.magnitude > threshold)
            {
                localOrigin += (Vector3d)localPosition;
                foreach (Body body in PhysicsManager.Bodies)
                {
                    body.bodyData.position -= (Vector3d)localPosition;
                    body.rigidbody.MovePosition(body.rigidbody.position - localPosition);
                }
            }

            Vector3 scaledPosition = scaledObject.position;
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
