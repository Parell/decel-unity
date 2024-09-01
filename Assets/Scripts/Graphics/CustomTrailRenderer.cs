using UnityEngine;

namespace Decel
{
    public class CustomTrailRenderer : MonoBehaviour
    {
        [SerializeField] private TrailRenderer trailRenderer;

        private Body mainBody;
        [SerializeField] private bool readyToDestroy;

        [SerializeField] private Vector3 deltaVelocity;
        [SerializeField] private Vector3 lastAverageVelocity;
        [SerializeField] private Vector3 averageVelocity;

        private void OnEnable()
        {
            trailRenderer.Clear();
        }

        private void Update()
        {
            if (mainBody != PhysicsManager.mainBody)
            {
                mainBody = PhysicsManager.mainBody;
            }

            lastAverageVelocity = averageVelocity;

            var velocity1 = PhysicsManager.bodies[0].bodyData.velocity - mainBody.bodyData.velocity;
            var velocity2 = PhysicsManager.bodies[1].bodyData.velocity - mainBody.bodyData.velocity;
            var velocity3 = PhysicsManager.bodies[3].bodyData.velocity - mainBody.bodyData.velocity;

            averageVelocity = (Vector3)(velocity1 + velocity2 + velocity3) * 0.3333333333333333333333f;

            deltaVelocity += averageVelocity - lastAverageVelocity; // divide by deltaTime to get acceleration 

            for (int i = 0; i < trailRenderer.positionCount; i++)
            {
                trailRenderer.SetPosition(i, trailRenderer.GetPosition(i) + deltaVelocity * Time.deltaTime);
            }

            if (!trailRenderer.emitting && !readyToDestroy)
            {
                Destroy(gameObject, trailRenderer.time);
                readyToDestroy = true;
            }
        }
    }
}
