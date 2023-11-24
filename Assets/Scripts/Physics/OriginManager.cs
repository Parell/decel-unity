using System.Collections;
using UnityEngine;

namespace Decel
{
    public class OriginManager : MonoBehaviour
    {
        public static OriginManager Instance { get; private set; }
        [SerializeField] private float threshold = 5000f;
        [SerializeField] private float velocityThreshold = 500f;
        [SerializeField] private Vector3d localOrigin;
        [SerializeField] private Vector3d scaledOrigin;
        [SerializeField] private Vector3d velocityOrigin;
        private float sqrThreshold;
        private float sqrVelocityThreshold;

        private void Start()
        {
            Instance = this;
            sqrThreshold = threshold * threshold;
            sqrVelocityThreshold = velocityThreshold * velocityThreshold;
        }

        private void FixedUpdate()
        {
            var positionCourotine = UpdatePositionOrigin();
            StartCoroutine(positionCourotine);

            //UpdateVelocityOrigin();
        }

        private IEnumerator UpdatePositionOrigin()
        {
            var mainBody = PhysicsManager.MainBody;
            var referencePosition = mainBody.rb.position;

            if (referencePosition.sqrMagnitude >= sqrThreshold)
            {
                yield return new WaitForFixedUpdate();
                Debug.Log("Origin shift");
                //     var bodies = PhysicsManager.Bodies;

                //     for (int i = 0; i < PhysicsManager.BodiesLength; i++)
                //     {
                //         if (i == mainBody.bodyData.index) { continue; }

                //         bodies[i].rb.MovePosition(bodies[i].rb.position - referencePosition);
                //         bodies[i].bodyData.position = (Vector3d)(bodies[i].rb.position - referencePosition);
                //     }

                //     localOrigin += (Vector3d)referencePosition;
                //     mainBody.rb.MovePosition(Vector3.zero);
                //     mainBody.bodyData.position = Vector3d.zero;

                //     yield return new WaitForEndOfFrame(); ;
                // }

                // Vector3 scaledPosition = mainBody.scaledTransform.position;
                // if (scaledPosition.sqrMagnitude >= threshold * threshold)
                // {
                //     scaledOrigin += (Vector3d)scaledPosition;
                //     //MoveLineRenderers(scaledPosition);
            }
        }

        // Dosen't work during large changes in velocity turn off if main body is colliding enter and wait for a second
        // private void UpdateVelocityOrigin()
        // {
        //     var mainBody = PhysicsManager.MainBody;
        //     var referenceVelocity = mainBody.physicsMode == PhysicsModes.Low ? mainBody.rb.velocity : mainBody.bodyData.velocity;

        //     if (referenceVelocity.sqrMagnitude >= sqrVelocityThreshold)
        //     {
        //         var bodies = PhysicsManager.Bodies;

        //         for (int i = 0; i < PhysicsManager.BodiesLength; i++)
        //         {
        //             if (i == mainBody.bodyData.index) { continue; }
        //             if (bodies[i].physicsMode == PhysicsModes.Low)
        //             {
        //                 bodies[i].rb.velocity -= (Vector3)referenceVelocity;
        //             }
        //             else
        //             {
        //                 bodies[i].bodyData.velocity -= referenceVelocity;
        //             }
        //         }

        //         velocityOrigin += (Vector3d)referenceVelocity;
        //         if (mainBody.physicsMode == PhysicsModes.Low)
        //         {
        //             mainBody.rb.velocity = Vector3.zero;
        //         }
        //         else
        //         {
        //             mainBody.bodyData.velocity = Vector3.zero;
        //         }
        //     }
        // }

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
            get { return Instance.localOrigin; }
        }

        public static Vector3d ScaledOrigin
        {
            get { return Instance.scaledOrigin; }
        }

        public static Vector3d VelocityOrigin
        {
            get { return Instance.velocityOrigin; }
        }
    }
}