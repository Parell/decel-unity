using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    public class Targeter : MonoBehaviour
    {
        [System.Serializable]
        private struct GunData
        {
            public Gun gun;
            public Turret turret;
            public Body target;
            public bool isLaser;
        }

        [SerializeField] private GunData linearGun;
        [SerializeField] private GunData[] turretedGuns;
        [SerializeField] private GunData[] missileGuns;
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
            if (vessel.fireLinear)
            {
                FireLinearGun();
            }

            if (vessel.fireMissile)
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

            FireTurretedGuns();
        }

        private void FireLinearGun()
        {
            List<Body> bodies = PhysicsManager.bodies;
            List<Body> targets = new List<Body>();

            for (int u = 0; u < bodies.Count; u++)
            {
                if (bodies[u] == body) { continue; }

                if (bodies[u].bodyData.type == BodyType.Vessel || bodies[u].bodyData.type == BodyType.Missile || bodies[u].bodyData.type == BodyType.Celestial)
                {
                    targets.Add(bodies[u]);
                }
            }

            Vector2 centerOfView = new Vector2(0.5f, 0.5f);
            float centerRadius = 0.05f;

            int closestIndex = -1;
            float maxDistance = 1;
            for (int i = 0; i < targets.Count; i++)
            {
                Vector3 position = mainCamera.WorldToViewportPoint(targets[i].rb.position);

                if (position.z < 0 || position.x > 1 || position.x < 0 || position.y > 1 || position.y < 0)
                {
                    continue;
                }

                float distanceFromCenter = (new Vector2(position.x, position.y) - centerOfView).magnitude;

                if (distanceFromCenter < centerRadius)
                {
                    if (distanceFromCenter < maxDistance)
                    {
                        maxDistance = distanceFromCenter;
                        closestIndex = i;
                    }
                }
            }

            if (closestIndex != -1)
            {
                linearGun.target = targets[closestIndex];
                mover.targetRotation = Quaternion.LookRotation((PredictProjectile(linearGun.gun, linearGun.target, body).predictedPosition - body.rb.position).normalized, mainCamera.transform.up);
            }
            else
            {
                mover.targetRotation = mainCamera.transform.rotation;
            }

            if (Quaternion.Angle(mover.targetRotation, body.rb.rotation) < 10)
            {

                linearGun.gun.FireSingleShot();
            }
        }

        private void FireTurretedGuns()
        {
            var bodies = PhysicsManager.bodies;
            var targetDataList = new List<Body>();

            for (int i = 0; i < bodies.Count; i++)
            {
                if (bodies[i].bodyData.type == BodyType.Missile)
                {
                    int range = 2000 * 2000;
                    var distance = (bodies[i].rb.position - body.rb.position).sqrMagnitude;
                    if (distance > range) { continue; }

                    targetDataList.Add(bodies[i]);
                }
            }

            for (int j = 0; j < turretedGuns.Length; j++)
            {
                turretedGuns[j].target = null;
                if (targetDataList.Count == 0) { return; }

                float[] timeAfterAim = new float[targetDataList.Count];
                var output = new (Vector3 predictedPosition, float timeToHit)[targetDataList.Count];

                for (int k = 0; k < targetDataList.Count; k++)
                {
                    var target = targetDataList[k];

                    // predict were the barrel will be when aimed see if its visable
                    //if (Physics.Linecast(pointDefenseGuns[j].gun.transform.position, target.rigidbody.position, layerMask, QueryTriggerInteraction.Ignore)) { continue;  timeAfterAim[k] = Mathf.Infinity}

                    output[k] = PredictProjectile(turretedGuns[j].gun, target, body);

                    var timeToAim = Vector3.Angle(turretedGuns[j].gun.transform.forward, output[k].predictedPosition) / (0.5f * (turretedGuns[j].turret.elevationSpeed + turretedGuns[j].turret.traverseSpeed));

                    timeAfterAim[k] = output[k].timeToHit + timeToAim; //output[k].timeToHit - timeToAim; would mean that slight neg is going to be behind vessel. 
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
                turretedGuns[j].target = targetDataList[index];

                if (targetDataList.Count > turretedGuns.Length)
                {
                    targetDataList.RemoveAt(index);
                }

                turretedGuns[j].turret.aimPosition = output[index].predictedPosition;
                if (turretedGuns[j].turret.isAimed)
                {
                    turretedGuns[j].gun.FireSingleShot();
                }
            }
        }

        public static (Vector3 predictedPosition, float timeToHit) PredictProjectile(Gun gun, Body target, Body body)
        {
            var position = gun.transform.position;
            var velocity = gun.body.rb.GetPointVelocity(position);

            var predictedPosition = position + velocity + 0.5f * (Vector3)body.bodyData.acceleration;
            var predictedTargetPosition = target.rb.position + target.rb.velocity + 0.5f * (Vector3)target.bodyData.acceleration;

            var relitivePosition = predictedTargetPosition - predictedPosition;
            var relitiveVelocity = target.rb.velocity - velocity;
            var relitiveAcceleration = (Vector3)(target.bodyData.acceleration - body.bodyData.acceleration);

            var timeToHit = relitivePosition.magnitude / gun.muzzleVelocity;
            //var timeToHit = TimeToHit(relitivePosition, relitiveVelocity, gun.muzzleVelocity);

            return (target.rb.position + relitiveVelocity * timeToHit + 0.5f * relitiveAcceleration * timeToHit * timeToHit, timeToHit);
        }

        private float TimeToHit(Vector3 relPosition, Vector3 relVelocity, float muzzleVelocity)
        {
            float velocitySquared = relVelocity.sqrMagnitude;
            if (velocitySquared < 0.001f) { return 0; }

            float a = velocitySquared - muzzleVelocity * muzzleVelocity;
            float b = 2f * Vector3.Dot(relVelocity, relPosition);

            if (Mathf.Abs(a) < 0.001f)
            {
                float t = -relPosition.sqrMagnitude / b;
                return Mathf.Max(t, 0f);
            }

            float c = relPosition.sqrMagnitude;
            float determinant = b * b - 4f * a * c;

            // Determinant > 0; two intercept paths (most common)
            if (determinant > 0f)
            {
                float t1 = (-b + Mathf.Sqrt(determinant)) / (2f * a);
                float t2 = (-b - Mathf.Sqrt(determinant)) / (2f * a);
                if (t1 > 0f)
                {
                    // Both are positive
                    if (t2 > 0f) { return Mathf.Min(t1, t2); }
                    // Only t1 is positive
                    else { return t1; }
                }
                else { return Mathf.Max(t2, 0f); }
            }
            // Determinant < 0; no intercept path
            else if (determinant < 0f) { return 0f; }
            // Determinant = 0; one intercept path, pretty much never happens
            else { return Mathf.Max(-b / (2f * a), 0f); }
        }
    }
}
