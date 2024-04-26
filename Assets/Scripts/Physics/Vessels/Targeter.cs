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
            public Gun gun;
            public GunAim aimer;
            public bool directAim;
            public bool burstShot;
            public Body target;
        }

        [SerializeField] private GunHolder[] pointDefenseGuns;
        [SerializeField] private Gun[] linearGuns;
        [SerializeField] private Gun missileGun;
        [SerializeField] private Body linearTarget;

        private Transform cameraTransform;
        private Mover mover;
        private Vessel vessel;
        private Body body;

        private void Start()
        {
            cameraTransform = Camera.main.transform;
            mover = GetComponent<Mover>();
            vessel = GetComponent<Vessel>();
            body = GetComponent<Body>();
        }

        private void FixedUpdate()
        {
            if (vessel.canFireLinear)
            {
                FireLinear();

                if (PhysicsManager.timeScaleIndex != 1)
                {
                    PhysicsManager.timeScaleIndex = 1;
                    PhysicsManager.timeScale = PhysicsManager.timeScales[1];
                }
            }

            if (vessel.canFireMissile)
            {
                FireMissile();
            }

            FirePointDefence();
        }

        private void FireLinear()
        {
            //SearchForTargets()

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

                    mover.targetRotation = Quaternion.LookRotation((predictedPosition - body.rigidbody.position).normalized, cameraTransform.up);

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
                if (bodies[i].bodyData.type == BodyType.Missile || bodies[i].bodyData.type == BodyType.Vessel)
                {
                    int range = 1000 * 1000;

                    var distance = (bodies[i].rigidbody.position - body.rigidbody.position).sqrMagnitude;

                    if (distance > range) { continue; }

                    targetDataList.Add(bodies[i]);
                }
            }

            for (int j = 0; j < pointDefenseGuns.Length; j++)
            {
                if (targetDataList.Count <= 0) { return; }

                float[] distanceAfterAim = new float[targetDataList.Count];

                for (int k = 0; k < targetDataList.Count; k++)
                {
                    var target = targetDataList[k];

                    // occluded by objects

                    if (Vector3.Dot(target.rigidbody.velocity, body.rigidbody.velocity) > 0) { continue; }

                    var timeToAim = Vector3.Angle(pointDefenseGuns[j].gun.transform.forward, PredictProjectile(pointDefenseGuns[j].gun, target)) / (0.5f * (pointDefenseGuns[j].aimer.ElevationSpeed + pointDefenseGuns[j].aimer.TraverseSpeed));

                    distanceAfterAim[k] = (target.rigidbody.position + target.rigidbody.velocity * timeToAim + 0.5f * (Vector3)target.bodyData.acceleration * timeToAim * timeToAim - pointDefenseGuns[j].gun.transform.position).sqrMagnitude;
                }

                var index = 0;
                var closestDistance = Mathf.Infinity;
                for (int l = 0; l < distanceAfterAim.Length; l++)
                {
                    if (distanceAfterAim[l] < closestDistance)
                    {
                        index = l;
                        closestDistance = distanceAfterAim[l];
                    }
                }

                pointDefenseGuns[j].target = targetDataList[index];
                targetDataList.RemoveAt(index);

                var predictedPosition = PredictProjectile(pointDefenseGuns[j].gun, pointDefenseGuns[j].target);

                pointDefenseGuns[j].aimer.aimPosition = predictedPosition;

                pointDefenseGuns[j].gun.FireSingleShot();

                // shoot directly if laser
                // shoot with prediction
            }
        }

        private Vector3 PredictProjectile(Gun linearLauncher, Body target)
        {
            var position = linearLauncher.transform.position;
            var velocity = linearLauncher.rigidbody.GetPointVelocity(position);

            var predictedPosition = position + velocity + 0.5f * (Vector3)body.bodyData.acceleration;
            var predictedTargetPosition = target.rigidbody.position + target.rigidbody.velocity + 0.5f * (Vector3)target.bodyData.acceleration;

            var timeToHit = (predictedTargetPosition - predictedPosition).magnitude / linearLauncher.muzzleVelocity;

            var relitiveVelocity = target.rigidbody.velocity - velocity;
            var relitiveAcceleration = (Vector3)(target.bodyData.acceleration - body.bodyData.acceleration);

            return target.rigidbody.position + relitiveVelocity * timeToHit + 0.5f * relitiveAcceleration * timeToHit * timeToHit;
        }
    }
}
