using UnityEngine;

namespace Decel
{
    public class TrailRendererBody : MonoBehaviour
    {
        public TrailRenderer trailRenderer;
        public Vector3 velocity;
        private Body body;
        private Body mainBody;

        private void OnEnable()
        {
            mainBody = PhysicsManager.mainBody;
            velocity = (Vector3)mainBody.bodyData.velocity;
        }

        private void FixedUpdate()
        {
            velocity -= ((Vector3)mainBody.bodyData.acceleration - mainBody.bodyData.collisionAcceleration + mainBody.bodyData.thrustAcceleration) * Time.fixedDeltaTime;

            for (int i = 0; i < trailRenderer.positionCount; i++)
            {
                // add in main bodies velocity? to find position
                trailRenderer.SetPosition(i, trailRenderer.GetPosition(i) + velocity * Time.fixedDeltaTime);
            }
        }
    }
}
