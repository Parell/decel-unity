using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    // contols targets for weapons, and inputs for when to shoot

    public class Targeter : MonoBehaviour
    {
        [System.Serializable]
        private class GunHolder
        {
            public GunAim aimer;
            public Gun gun;
            public bool directAim;
            public bool burstShot;
            public Body target;
        }

        [SerializeField] private GunHolder[] pointDefenseGuns;
        [SerializeField] private Gun[] linearGuns;
        [SerializeField] private Gun missileGun;
        [SerializeField] private Body linearTarget;
        [SerializeField] private LayerMask layerMask;

        private Camera mainCamera;
        private Mover mover;
        private Vessel vessel;
        private Body body;

        private void Start()
        {
            mainCamera = Camera.main;
            mover = GetComponent<Mover>();
            vessel = GetComponent<Vessel>();
            body = GetComponent<Body>();
        }

        private void FixedUpdate()
        {
            var bodies = PhysicsManager.bodies;
            var targets = new List<Body>();

            for (int i = 0; i < bodies.Count; i++)
            {
                if (bodies[i] == body || bodies[i].bodyData.type == BodyType.Bullet || bodies[i].bodyData.type == BodyType.Celestial) { continue; }

                targets.Add(bodies[i]);
            }

            var closestDistance = Mathf.Infinity;
            for (int j = 0; j < targets.Count; j++)
            {
                var viewportPosition = mainCamera.WorldToViewportPoint(targets[j].rigidbody.position);

                if (viewportPosition.z < 0) { continue; }

                var distance = (new Vector3(viewportPosition.x, viewportPosition.y, 0) - new Vector3(0.5f, 0.5f, 0)).magnitude;

                if (distance < closestDistance)
                {
                    linearTarget = targets[j];
                    closestDistance = distance;
                }
            }

            if (vessel.canFireLinear)
            {
                FireLinear();

                // if (PhysicsManager.timeScaleIndex != 1)
                // {
                //     PhysicsManager.timeScaleIndex = 1;
                //     PhysicsManager.timeScale = PhysicsManager.timeScales[1];
                // }
            }

            if (vessel.canFireMissile)
            {
                FireMissile();
            }

            FirePointDefence();
        }

        private void FireLinear()
        {
            if (linearTarget == null)
            {
                for (int i = 0; i < linearGuns.Length; i++)
                {
                    linearGuns[i].FireSingleShot();
                }
            }
            else
            {
                for (int i = 0; i < linearGuns.Length; i++)
                {
                    var predictedPosition = PredictProjectile(linearGuns[i], linearTarget);

                    mover.targetRotation = Quaternion.LookRotation((predictedPosition.predictedPosition - body.rigidbody.position).normalized, mainCamera.transform.up);

                    linearGuns[i].FireSingleShot();
                }
            }
        }

        private void FireMissile()
        {
            missileGun.FireSingleShot();
        }

        private void FirePointDefence()
        {
            var bodies = PhysicsManager.bodies;
            var targetDataList = new List<Body>();

            for (int i = 0; i < bodies.Count; i++)
            {
                if (bodies[i].bodyData.type == BodyType.Missile)
                {
                    int range = 1000 * 1000;
                    var distance = (bodies[i].rigidbody.position - body.rigidbody.position).sqrMagnitude;
                    if (distance > range) { continue; }

                    targetDataList.Add(bodies[i]);
                }
            }

            for (int j = 0; j < pointDefenseGuns.Length; j++)
            {
                pointDefenseGuns[j].target = null;
                if (targetDataList.Count == 0) { return; }

                float[] timeAfterAim = new float[targetDataList.Count];
                var output = new (Vector3 predictedPosition, float timeToHit)[targetDataList.Count];

                for (int k = 0; k < targetDataList.Count; k++)
                {
                    var target = targetDataList[k];

                    //if (Physics.Linecast(pointDefenseGuns[j].gun.transform.position, target.rigidbody.position, layerMask, QueryTriggerInteraction.Ignore)) { continue; }

                    output[k] = PredictProjectile(pointDefenseGuns[j].gun, target);

                    var timeToAim = Vector3.Angle(pointDefenseGuns[j].gun.transform.forward, output[k].predictedPosition) / (0.5f * (pointDefenseGuns[j].aimer.ElevationSpeed + pointDefenseGuns[j].aimer.TraverseSpeed));

                    timeAfterAim[k] = output[k].timeToHit + timeToAim;
                }

                var index = -1;
                var shortestTime = Mathf.Infinity;
                for (int l = 0; l < timeAfterAim.Length; l++)
                {
                    if (timeAfterAim[l] < shortestTime)
                    {
                        index = l;
                        shortestTime = timeAfterAim[l];
                    }
                }
                pointDefenseGuns[j].target = targetDataList[index];

                if (targetDataList.Count > pointDefenseGuns.Length)
                {
                    targetDataList.RemoveAt(index);
                }

                pointDefenseGuns[j].aimer.aimPosition = output[index].predictedPosition;
                if (pointDefenseGuns[j].aimer.isAimed)
                {
                    pointDefenseGuns[j].gun.FireSingleShot();
                }
            }
        }

        private (Vector3 predictedPosition, float timeToHit) PredictProjectile(Gun gun, Body target)
        {
            var position = gun.transform.position;
            var velocity = gun.rigidbody.GetPointVelocity(position);

            var predictedPosition = position + velocity + 0.5f * (Vector3)body.bodyData.acceleration;
            var predictedTargetPosition = target.rigidbody.position + target.rigidbody.velocity + 0.5f * (Vector3)target.bodyData.acceleration;

            var relitivePosition = predictedTargetPosition - predictedPosition;
            var relitiveVelocity = target.rigidbody.velocity - velocity;
            var relitiveAcceleration = (Vector3)(target.bodyData.acceleration - body.bodyData.acceleration);

            //var timeToHit = relitivePosition.magnitude / gun.muzzleVelocity;
            var timeToHit = TimeToHit(relitivePosition, relitiveVelocity, gun.muzzleVelocity);

            return (target.rigidbody.position + relitiveVelocity * timeToHit + 0.5f * relitiveAcceleration * timeToHit * timeToHit, timeToHit);
        }

        public float TimeToHit(Vector3 relPosition, Vector3 relVelocity, float muzzleVelocity)
        {
            float velocitySquared = relVelocity.sqrMagnitude;
            if (velocitySquared < 0.001f)
                return 0f;

            float a = velocitySquared - muzzleVelocity * muzzleVelocity;

            //handle similar velocities
            if (Mathf.Abs(a) < 0.001f)
            {
                float t = -relPosition.sqrMagnitude /
                (
                    2f * Vector3.Dot
                    (
                        relVelocity,
                        relPosition
                    )
                );
                return Mathf.Max(t, 0f); //don't shoot back in time
            }

            float b = 2f * Vector3.Dot(relVelocity, relPosition);
            float c = relPosition.sqrMagnitude;
            float determinant = b * b - 4f * a * c;

            if (determinant > 0f)
            { //determinant > 0; two intercept paths (most common)
                float t1 = (-b + Mathf.Sqrt(determinant)) / (2f * a),
                        t2 = (-b - Mathf.Sqrt(determinant)) / (2f * a);
                if (t1 > 0f)
                {
                    if (t2 > 0f)
                        return Mathf.Min(t1, t2); //both are positive
                    else
                        return t1; //only t1 is positive
                }
                else
                    return Mathf.Max(t2, 0f); //don't shoot back in time
            }
            else if (determinant < 0f) //determinant < 0; no intercept path
                return 0f;
            else //determinant = 0; one intercept path, pretty much never happens
                return Mathf.Max(-b / (2f * a), 0f); //don't shoot back in time
        }
    }
}
