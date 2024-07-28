using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    public class LineRendererTransform : MonoBehaviour
    {
        [SerializeField] private TrailRenderer trailRenderer;

        private Body mainBody;
        [SerializeField] private bool readyToDestroy;

        private Vector3 delta;

        [SerializeField] private Vector3 vLast;
        [SerializeField] private Vector3 v;
        [SerializeField] private Vector3 a;
        [SerializeField] private Vector3 aTrue;

        private void OnEnable()
        {
            trailRenderer.Clear();
        }

        private void FixedUpdate()
        {
            if (mainBody != PhysicsManager.mainBody)
            {
                mainBody = PhysicsManager.mainBody;
            }

            vLast = v;

            var v1 = PhysicsManager.bodies[0].bodyData.velocity - mainBody.bodyData.velocity;
            var v2 = PhysicsManager.bodies[1].bodyData.velocity - mainBody.bodyData.velocity;
            var v3 = PhysicsManager.bodies[2].bodyData.velocity - mainBody.bodyData.velocity;

            v = (Vector3)(v1 + v2 + v3) / 3;
            aTrue = (v - vLast) / Time.fixedDeltaTime;

            delta = aTrue;

            for (int i = 0; i < trailRenderer.positionCount; i++)
            {
                // add in main bodies velocity? to find position
                trailRenderer.SetPosition(i, trailRenderer.GetPosition(i) + delta);
            }

            if (!trailRenderer.emitting && !readyToDestroy)
            {
                Destroy(gameObject, trailRenderer.time);
                readyToDestroy = true;
            }
        }
    }
}
