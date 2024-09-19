using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    public class CustomTrailRenderer : MonoBehaviour
    {
        [SerializeField] private LineRenderer lineRenderer;
        public List<Vector3> storedBulletPath = new List<Vector3>();

        private Body mainBody;
        public Vector3 initalVelocity;
        [SerializeField] private bool readyToDestroy;
        [SerializeField] private Vector3 deltaVelocity;
        [SerializeField] private Vector3 lastAverageVelocity;
        [SerializeField] private Vector3 averageVelocity;

        public void Reset()
        {
            deltaVelocity = Vector3.zero;
            storedBulletPath.Clear();
            //lastAverageVelocity = PhysicsManager.bodies[0].rb.velocity - mainBody.rb.velocity;
        }

        private void FixedUpdate()
        {
            if (mainBody != PhysicsManager.mainBody)
            {
                mainBody = PhysicsManager.mainBody;
            }

            lastAverageVelocity = averageVelocity;

            averageVelocity = PhysicsManager.bodies[0].rigidData.velocity - mainBody.rigidData.velocity;

            deltaVelocity += averageVelocity - lastAverageVelocity;

            for (int i = 0; i < storedBulletPath.Count; i++)
            {
                storedBulletPath[i] += deltaVelocity * Time.fixedDeltaTime;
            }

            lineRenderer.positionCount = storedBulletPath.Count;
            lineRenderer.SetPositions(storedBulletPath.ToArray());

            // if (!trailRenderer.emitting && !readyToDestroy)
            // {
            //     Destroy(gameObject, trailRenderer.time);
            //     readyToDestroy = true;
            // }
        }
    }
}
