using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    public class Targeter : MonoBehaviour
    {
        [System.Serializable]
        private class GunHolder
        {
            public Turret turret;
            public Gun gun;
            public Body target;
        }

        [SerializeField] private GunHolder[] pointDefenseGuns;
        [SerializeField] private GunHolder[] laserDefenseGuns;
        [SerializeField] private GunHolder[] linearGuns;
        [SerializeField] private GunHolder[] missileGuns;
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

        private void Update()
        {
            // if (linearTarget == null)
            // {
            //     predictedGameObject.SetActive(false);
            // }
            // else
            // {
            //     predictedGameObject.SetActive(true);
            //     var predictedPosition = PredictProjectile(linearGuns[0], linearTarget);

            //     predictedGameObject.transform.position = predictedPosition.predictedPosition;
            // }

            FireLinearGuns();

            if (vessel.fireMissile)
            {
                FireMissileGuns();
            }

            FindTargetsAndFirePointDefenceGuns();
        }

        private void FireLinearGuns()
        {
            linearTarget = null;
            List<Body> bodies = PhysicsManager.bodies;

            List<Body> targets = new List<Body>();
            for (int u = 0; u < bodies.Count; u++)
            {
                if (bodies[u] == body) { continue; }

                if (bodies[u].bodyData.type == BodyType.Vessel)
                {
                    targets.Add(bodies[u]);
                }
            }

            Body ReturnClosestToScreenCenter()
            {
                int closestIndex = -1;
                float closestDistance = Mathf.Infinity;
                for (int i = 0; i < targets.Count; i++)
                {
                    var viewportPosition = mainCamera.WorldToViewportPoint(targets[i].rigidData.position);

                    if (!IndicatorManager.TargetVisible(viewportPosition) || viewportPosition.z > PhysicsManager.physicsRange) { continue; }

                    var distance = (new Vector3(viewportPosition.x, viewportPosition.y, 0) - new Vector3(0.5f, 0.5f, 0)).magnitude;

                    if (distance < closestDistance)
                    {
                        closestDistance = distance;
                        closestIndex = i;
                    }
                }

                if (closestIndex == -1)
                {
                    return null;
                }

                return targets[closestIndex];
            }

            linearTarget = ReturnClosestToScreenCenter();

            if (vessel.fireLinear)
            {
                for (int i = 0; i < linearGuns.Length; i++)
                {
                    if (linearGuns[i].target == null)
                    {
                        linearGuns[i].gun.FireSingleShot();
                    }
                    else
                    {
                        var data = PredictProjectile(linearGuns[i].gun, linearGuns[i].target);

                        mover.targetRotation = Quaternion.LookRotation((data.predictedPosition - body.rigidData.position).normalized, mainCamera.transform.up);

                        linearGuns[i].gun.FireSingleShot();
                    }
                }
            }
        }

        private void FireMissileGuns()
        {
            for (int i = 0; i < missileGuns.Length; i++)
            {
                if (missileGuns[i].turret == null)
                {
                    missileGuns[i].gun.FireSingleShot();
                }
                else
                {
                    // Predict target position aim then fire
                }
            }
        }

        private void FindTargetsAndFirePointDefenceGuns()
        {
            var bodies = PhysicsManager.bodies;
            var targetDataList = new List<Body>();

            for (int i = 0; i < bodies.Count; i++)
            {
                if (bodies[i].bodyData.type == BodyType.Missile)
                {
                    int range = 2000 * 2000;
                    var distance = (bodies[i].rigidData.position - body.rigidData.position).sqrMagnitude;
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

                    // predict were the barrel will be when aimed see if its visable
                    //if (Physics.Linecast(pointDefenseGuns[j].gun.transform.position, target.rigidbody.position, layerMask, QueryTriggerInteraction.Ignore)) { continue;  timeAfterAim[k] = Mathf.Infinity}

                    output[k] = PredictProjectile(pointDefenseGuns[j].gun, target);

                    var timeToAim = Vector3.Angle(pointDefenseGuns[j].gun.transform.forward, output[k].predictedPosition) / (0.5f * (pointDefenseGuns[j].turret.elevationSpeed + pointDefenseGuns[j].turret.traverseSpeed));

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

                pointDefenseGuns[j].turret.aimPosition = output[index].predictedPosition;
                if (pointDefenseGuns[j].turret.isAimed)
                {
                    pointDefenseGuns[j].gun.FireSingleShot();
                }
            }
        }

        private (Vector3 predictedPosition, float timeToHit) PredictProjectile(Gun gun, Body target)
        {
            var position = gun.transform.position;
            var velocity = gun.rb.GetPointVelocity(position);

            var predictedPosition = position + velocity + 0.5f * (Vector3)body.bodyData.acceleration;
            var predictedTargetPosition = target.rigidData.position + target.rigidData.velocity + 0.5f * (Vector3)target.bodyData.acceleration;

            var relitivePosition = predictedTargetPosition - predictedPosition;
            var relitiveVelocity = target.rigidData.velocity - velocity;
            var relitiveAcceleration = (Vector3)(target.bodyData.acceleration - body.bodyData.acceleration);

            var timeToHit = relitivePosition.magnitude / gun.muzzleVelocity;
            //var timeToHit = TimeToHit(relitivePosition, relitiveVelocity, gun.muzzleVelocity);

            return (target.rigidData.position + relitiveVelocity * timeToHit + 0.5f * relitiveAcceleration * timeToHit * timeToHit, timeToHit);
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
