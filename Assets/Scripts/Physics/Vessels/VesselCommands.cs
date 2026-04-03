using UnityEngine;

namespace Decel
{
    public static class VesselCommands
    {
        // private const float MinAcceleration = 0.1f;
        // private const float SpeedEpsilon = 0.01f;
        // private const float DirectionEpsilonSqr = 0.0001f;

        // public static bool Engage(Vessel vessel, Body body, Mover mover, Body target, Mover targetMover, Transform transform, Vector2 closingSpeeds, Vector2 retreatDistances, out Vector3 desiredVelocity, out Vector3 desiredDirection)
        // {
        //     Vector3 fallbackForward = transform != null ? transform.forward : Vector3.forward;
        //     desiredVelocity = Vector3.zero;
        //     desiredDirection = fallbackForward;

        //     if (target == null || target.rb == null)
        //     {
        //         vessel.vesselState = Vessel.VesselState.Idle;
        //         return false;
        //     }

        //     Vector3 selfPosition = body.rb.position;
        //     Vector3 selfVelocity = body.rb.velocity;
        //     Vector3 targetPosition = target.rb.position;
        //     Vector3 targetVelocity = target.rb.velocity;
        //     Vector3 relativePosition = targetPosition - selfPosition;
        //     Vector3 relativeVelocity = targetVelocity - selfVelocity;
        //     Vector3 relativeAcceleration = (Vector3)(target.bodyData.acceleration - body.bodyData.acceleration);

        //     float targetDistance = relativePosition.magnitude;
        //     float maxAcceleration = mover.maxAcceleration;
        //     float targetAcceleration = targetMover != null ? targetMover.maxAcceleration : 0f;
        //     float accelerationAdvantage = maxAcceleration - targetAcceleration;
        //     float timeAhead = Mathf.Max(
        //         Time.fixedDeltaTime,
        //         PhysicsManager.ClosestTimeToApproach(relativePosition, relativeVelocity, relativeAcceleration - (maxAcceleration * fallbackForward), 120f));
        //     Vector3 predictedTargetPosition = targetPosition + (targetVelocity * timeAhead) + (0.5f * relativeAcceleration * timeAhead * timeAhead);
        //     Vector3 relativeDirection = SafeDirection(relativePosition, fallbackForward);
        //     float predictedClosingSpeed = -Vector3.Dot(relativeVelocity + (relativeAcceleration * timeAhead), relativeDirection);
        //     bool currentlyRetreating = vessel.vesselState == Vessel.VesselState.Retreat;
        //     float closingSpeedThreshold = currentlyRetreating ? closingSpeeds.y : closingSpeeds.x;
        //     float distanceThreshold = currentlyRetreating ? retreatDistances.y : retreatDistances.x;

        //     if ((accelerationAdvantage > 0f && predictedClosingSpeed > closingSpeedThreshold) || targetDistance < distanceThreshold)
        //     {
        //         vessel.vesselState = Vessel.VesselState.Retreat;
        //         desiredDirection = -relativeDirection;
        //         float retreatSpeed = Mathf.Max(0f, predictedClosingSpeed + (maxAcceleration * timeAhead));
        //         desiredVelocity = desiredDirection * retreatSpeed;
        //     }
        //     else
        //     {
        //         vessel.vesselState = Vessel.VesselState.Engage;
        //         desiredDirection = predictedTargetPosition - selfPosition;

        //         float approachSpeed = Mathf.Max(50f, targetDistance / timeAhead);
        //         desiredVelocity = targetVelocity + (desiredDirection * approachSpeed);
        //     }

        //     return true;
        // }
    }
}








// public void Intercept(Body targetBody, Vector3 offset, float interceptSpeed)
// {
//     if (targetBody == null || targetBody.rb == null || body == null || body.rb == null)
//     {
//         ResetMotionController(clearManualThrottle: true);
//         return;
//     }

//     var relativePosition = targetBody.rb.position + offset - body.rb.position;
//     var relativeVelocity = targetBody.rb.velocity - body.rb.velocity;
//     float dt = Time.fixedDeltaTime;
//     var targetAcceleration = (targetBody.rb.velocity - targetPreviousVelocity) / dt;
//     targetPreviousVelocity = targetBody.rb.velocity;
//     var relativeAcceleration = targetAcceleration - (transform.forward * maxAcceleration);

//     var timeToHit = PhysicsManager.ClosestTimeToApproach(relativePosition, relativeVelocity, relativeAcceleration, 30f);
//     Vector3 predictedOffset = PhysicsManager.PredictPosition(relativePosition, relativeVelocity, relativeAcceleration, timeToHit);
//     Vector3 interceptDirection = predictedOffset.normalized;

//     float desiredClosingSpeed = Mathf.Max(1f, interceptSpeed);
//     Vector3 desiredVelocity = targetBody.rb.velocity + (interceptDirection * desiredClosingSpeed);

//     float closingSpeed = -Vector3.Dot(relativeVelocity, relativePosition.normalized);
//     bool alignedWithIntercept = Vector3.Dot(body.rb.velocity.normalized, interceptDirection) > 0.95f;
//     //bool inClosingBand = Mathf.Abs(closingSpeed - desiredClosingSpeed) <= InterceptSpeedTolerance;
//     if (alignedWithIntercept && closingSpeed > 1000f)
//     {
//         ResetMotionController(clearManualThrottle: true);
//         targetRotation = Quaternion.LookRotation(SafeDirection(interceptDirection, transform.forward), transform.up);
//         return;
//     }

//     DriveDesiredVelocity(desiredVelocity, interceptDirection);
// }

// public void Loiter(Body targetBody)
// {
//     if (targetBody == null || targetBody.rb == null || body == null || body.rb == null)
//     {
//         ResetMotionController(clearManualThrottle: true);
//         return;
//     }

//     float dt = Mathf.Max(Time.fixedDeltaTime, 0.02f);
//     Vector3 relativeVelocity = targetBody.rb.velocity - body.rb.velocity;
//     Vector3 targetAcceleration = (Vector3)targetBody.bodyData.acceleration;
//     Vector3 desiredAccelWorld = targetAcceleration + (relativeVelocity / dt);
//     float relativeSpeed = relativeVelocity.magnitude;

//     if (loiterMainBurnActive)
//     {
//         loiterMainBurnActive = relativeSpeed > LoiterBurnReleaseSpeedError;
//     }
//     else if (relativeSpeed > LoiterBurnEngageSpeedError)
//     {
//         loiterMainBurnActive = true;
//     }

//     // Large orbital speed errors are cheaper to clean up by pointing into the burn and using the main engine.
//     Vector3 accelAxis = loiterMainBurnActive && relativeVelocity.sqrMagnitude > 1e-6f
//         ? relativeVelocity
//         : (targetAcceleration.sqrMagnitude > 1e-4f ? targetAcceleration : desiredAccelWorld);

//     if (accelAxis.sqrMagnitude > 1e-6f)
//     {
//         accelAxis.Normalize();
//         float alongAccel = Vector3.Dot(desiredAccelWorld, accelAxis);
//         if (alongAccel < 0f)
//         {
//             accelAxis = -accelAxis;
//             alongAccel = -alongAccel;
//         }

//         Vector3 normalPlaneAccelWorld = desiredAccelWorld - (accelAxis * Vector3.Dot(desiredAccelWorld, accelAxis));
//         Vector3 desiredVelocity = body.rb.velocity + ((normalPlaneAccelWorld + (accelAxis * alongAccel)) * dt);
//         DriveDesiredVelocity(desiredVelocity, accelAxis);
//     }
//     else
//     {
//         ResetMotionController(clearManualThrottle: true);
//         targetRotation = transform.rotation;
//     }

//     targetPreviousVelocity = targetBody.rb.velocity;
// }