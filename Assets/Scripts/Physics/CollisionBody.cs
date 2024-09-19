using UnityEngine;

namespace Decel
{
    public class CollisionBody : Body
    {
        private void OnCollisionEnter(Collision collision)
        {
            ResolveCollision(collision.impulse);
        }

        private void OnCollisionStay(Collision collision)
        {
            if (!rigidData.isKinematic)
            {
                if (collision.gameObject.TryGetComponent(out Body collisionBody))
                {
                    if (collisionBody.bodyData.forceKinematic)
                    {
                        bodyData.localPosition = collisionBody.transform.InverseTransformPoint(rigidData.position);
                        bodyData.localBody = collisionBody;
                    }
                }
            }

            ResolveCollision(collision.impulse, true, true);
        }

        private void OnCollisionExit(Collision collision)
        {
            if (!rigidData.isKinematic)
            {
                bodyData.localBody = null;
                bodyData.localPosition = Vector3.zero;
            }

            ResolveCollision(collision.impulse, true, true);
        }

        // private void FixedUpdate()
        // {
        //     if (keplerian.parentBody != null)
        //     {
        //         keplerian.CartesianToKeplerian(bodyData);
        //     }
        // }

        private void ResolveCollision(Vector3 impulse, bool velocityShift = false, bool positionShift = false)
        {
            if (this != PhysicsManager.mainBody || rigidData.isKinematic) { return; }

            var acceleration = impulse / ((float)bodyData.mass * Time.fixedDeltaTime);

            foreach (var body in PhysicsManager.bodies)
            {
                if (body.rigidData.isKinematic)
                {
                    body.bodyData.velocity += (Vector3d)acceleration * Time.fixedDeltaTime;
                }
                else
                {
                    body.rigidData.AddForce(acceleration, ForceMode.Acceleration);
                }
            }

            if (velocityShift)
            {
                PhysicsManager.Instance.ResetVelocity();
            }

            if (positionShift)
            {
                PhysicsManager.Instance.ResetPosition();
            }
        }
    }
}
