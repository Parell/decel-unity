using UnityEngine;

namespace Decel
{
    public class CollisionBody : Body
    {
        private Vessel vessel;

        private void OnCollisionEnter(Collision collision)
        {
            if (vessel == null)
            {
                vessel = GetComponent<Vessel>();
            }
            vessel.Damage(Mathf.Clamp((int)MathExtentions.FastMagnitude(collision.relativeVelocity) - 25, 0, 1000));

            ResolveCollision(collision.impulse);
        }

        private void OnCollisionStay(Collision collision)
        {
            if (!rb.isKinematic)
            {
                if (collision.gameObject.TryGetComponent(out Body collisionBody))
                {
                    if (collisionBody.bodyData.forceKinematic)
                    {
                        bodyData.localPosition = collisionBody.transform.InverseTransformPoint(rb.position);
                        bodyData.localBody = collisionBody;
                    }
                }
            }

            ResolveCollision(collision.impulse, true, true);
        }

        private void OnCollisionExit(Collision collision)
        {
            if (!rb.isKinematic)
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
            if (this != PhysicsManager.mainBody || rb.isKinematic) { return; }

            var acceleration = impulse / ((float)bodyData.mass * Time.fixedDeltaTime);

            foreach (var body in PhysicsManager.bodies)
            {
                if (body.rb.isKinematic)
                {
                    body.bodyData.velocity += (Vector3d)acceleration * Time.fixedDeltaTime;
                }
                else
                {
                    body.rb.AddForce(acceleration, ForceMode.Acceleration);
                }
            }

            if (velocityShift)
            {
                if (PhysicsManager.mainBody.bodyData.velocity.sqrMagnitude > 100)
                {
                    PhysicsManager.Instance.ResetVelocity();
                }
            }

            if (positionShift)
            {
                if (PhysicsManager.mainBody.bodyData.position.sqrMagnitude > 1000000)
                {
                    PhysicsManager.Instance.ResetPosition();
                }
            }
        }
    }
}
