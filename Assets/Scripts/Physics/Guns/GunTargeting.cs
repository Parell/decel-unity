using UnityEngine;

namespace Decel.Demo
{
    public class GunTargeting : MonoBehaviour
    {
        public Gun[] guns;
        [SerializeField] private GunAim[] gunAims;
        public Body target = null;
        public Body body;
        public Vector3 interceptVector;

        private void Update()
        {
            // needs line of sight
            // var relitivePosition = (Vector3)(target.bodyData.position - body.bodyData.position);
            // var relitiveVelocity = (Vector3)(body.bodyData.velocity - target.bodyData.velocity);
            // var relitiveAcceleration = (Vector3)(target.bodyData.collisionForce - body.bodyData.collisionForce);

            // var timeToHit = ClosestTimeToCPA(relitivePosition, relitiveVelocity, relitiveAcceleration, 5);
            // //Debug.Log(timeToHit);
            // interceptVector = PredictPosition(relitivePosition, relitiveVelocity, relitiveAcceleration, timeToHit);

            //var timeToHit = SolveTime(relitivePosition.magnitude, 1, relitiveVelocity.magnitude);
            //var lead = (Vector3)target.bodyData.position + (-relitiveVelocity * timeToHit) + (0.5f * relitiveAcceleration * Mathf.Pow(timeToHit, 2));
            //interceptVector = lead - (Vector3)body.bodyData.position;

            // if (gunAims.Length == 0) { return; }

            // for (int i = 0; i < gunAims.Length; i++)
            // {
            //     if (target == null)
            //     {
            //         gunAims[i].IsIdle = target == null;
            //     }
            //     else
            //     {
            //         gunAims[i].AimPosition = -interceptVector;
            //     }

            //     // if (Input.GetMouseButtonDown(0))
            //     // {
            //     //     gunAims[i].IsIdle = !gunAims[i].IsIdle;
            //     // }
            // }

            if (Input.GetMouseButton(0) || Input.GetKey(KeyCode.Space))
            {
                foreach (var gun in guns)
                {
                    // if (target != null)
                    // {
                    //     //gun.UseGimballedAiming = true;
                    //     gun.GimbalTarget = target.transform.position;
                    // }
                    // else
                    // {
                    //     gun.UseGimballedAiming = false;
                    // }

                    gun.FireSingleShot();
                }
            }
        }

        public float SolveTime(float distance, float acceleration, float vel)
        {
            float a = 0.5f * acceleration;
            float b = vel;
            float c = -Mathf.Abs(distance);
            float x = (-b + Mathf.Sqrt((b * b) - (4f * a * c))) / (2f * a);

            return x;
        }

        public static Vector3 ComputeGunLead(Vector3 targetPos, Vector3 targetVel, Vector3 ownPos, Vector3 ownVel, float muzzleVelocity)
        {
            // Extremely low muzzle velocities are unlikely to ever hit. This also prevents a
            // possible division by zero if the muzzle velocity is zero for whatever reason.
            if (muzzleVelocity < 1f)
                return targetPos;

            // Figure out ETA for bullets to reach target.
            Vector3 predictedTargetPos = targetPos + targetVel;
            Vector3 predictedOwnPos = ownPos + ownVel;

            float range = Vector3.Distance(predictedOwnPos, predictedTargetPos);
            float timeToHit = range / muzzleVelocity;

            // Project velocity of target using the TimeToHit.
            Vector3 leadMarker = (targetVel - ownVel) * timeToHit + targetPos;

            return leadMarker;
        }

        public float ClosestTimeToCPA(Vector3 relPosition, Vector3 relVelocity, Vector3 relAcceleration, float maxTime)
        {
            float A = Vector3.Dot(relAcceleration, relAcceleration) / 2f;
            float B = Vector3.Dot(relVelocity, relAcceleration) * 3f / 2f;
            float C = Vector3.Dot(relVelocity, relVelocity) + Vector3.Dot(relPosition, relAcceleration);
            float D = Vector3.Dot(relPosition, relVelocity);
            if (A == 0) // Not actually a cubic. Relative acceleration is zero, so return the much simpler linear timeToCPA.
            {
                return Mathf.Clamp(-Vector3.Dot(relPosition, relVelocity) / relVelocity.sqrMagnitude, 0f, maxTime);
            }
            float D0 = (B * B) - (3f * A * C);
            float D1 = (2 * B * B * B) - (9f * A * B * C) + (27f * A * A * D);
            float E = (D1 * D1) - (4f * D0 * D0 * D0); // = -27*A^2*discriminant
                                                       // float discriminant = 18f * A * B * C * D - 4f * Mathf.Pow(B, 3f) * D + Mathf.Pow(B, 2f) * Mathf.Pow(C, 2f) - 4f * A * Mathf.Pow(C, 3f) - 27f * Mathf.Pow(A, 2f) * Mathf.Pow(D, 2f);
            if (E > 0)
            { // Single solution (E is positive)
                float F = (D1 + (Mathf.Sign(D1) * Mathf.Sqrt(E))) / 2f;
                float G = Mathf.Sign(F) * Mathf.Pow(Mathf.Abs(F), 1f / 3f);
                float time = -1f / 3f / A * (B + G + (D0 / G));
                return Mathf.Clamp(time, 0f, maxTime);
            }
            else if (E < 0)
            { // Triple solution (E is negative)
                float F_real = D1 / 2f;
                float F_imag = Mathf.Sign(D1) * Mathf.Sqrt(-E) / 2f;
                float F_abs = Mathf.Sqrt((F_real * F_real) + (F_imag * F_imag));
                float F_ang = Mathf.Atan2(F_imag, F_real);
                float G_abs = Mathf.Pow(F_abs, 1f / 3f);
                float G_ang = F_ang / 3f;
                float time = -1f;
                for (int i = 0; i < 3; ++i)
                {
                    float G = G_abs * Mathf.Cos(G_ang + (2f * i * Mathf.PI / 3f));
                    float t = -1f / 3f / A * (B + G + (D0 * G / G_abs / G_abs));
                    if (t > 0f && Mathf.Sign(Vector3.Dot(relVelocity, relVelocity) + Vector3.Dot(relPosition, relAcceleration) + (3f * t * Vector3.Dot(relVelocity, relAcceleration)) + (3f / 2f * t * t * Vector3.Dot(relAcceleration, relAcceleration))) > 0)
                    { // It's a minimum and in the future.
                        if (time < 0f || t < time) // Update the closest time.
                            time = t;
                    }
                }
                return Mathf.Clamp(time, 0f, maxTime);
            }
            else
            { // Repeated root
                if (Mathf.Abs((B * B) - (2f * A * C)) < 1e-7)
                { // A triple-root.
                    return Mathf.Clamp(-B / 3f / A, 0f, maxTime);
                }
                else
                { // Double root and simple root.
                    return Mathf.Clamp(Mathf.Max(((9f * A * D) - (B * C)) / 2 / ((B * B) - (3f * A * C)), ((4f * A * B * C) - (9f * A * A * D) - (B * B * B)) / A / ((B * B) - (3f * A * C))), 0f, maxTime);
                }
            }
        }

        public Vector3 PredictPosition(Vector3 position, Vector3 velocity, Vector3 acceleration, float time)
        {
            return position + (velocity * time) + (0.5f * acceleration * Mathf.Pow(time, 2f));
        }
    }
}
