using UnityEngine;

namespace Decel.UI
{
    public class TrajectoryRenderer : MonoBehaviour
    {
        private LineRenderer lineRenderer;
        private Body mainBody;
        public Vector3 velocity;
        public Vector3[] positions;

        private void OnEnable()
        {
            lineRenderer = GetComponent<LineRenderer>();
            mainBody = PhysicsManager.mainBody;
            velocity = (Vector3)mainBody.bodyData.velocity;
        }

        private void FixedUpdate()
        {
            positions = new Vector3[lineRenderer.positionCount];
            lineRenderer.GetPositions(positions);

            velocity -= mainBody.bodyData.thrustAcceleration - (Vector3)mainBody.bodyData.collisionAcceleration + (Vector3)mainBody.bodyData.acceleration * Time.fixedDeltaTime;

            for (int i = 0; i < positions.Length; i++)
            {
                positions[i] += velocity * Time.fixedDeltaTime;
            }

            lineRenderer.SetPositions(positions);
        }
    }
}
