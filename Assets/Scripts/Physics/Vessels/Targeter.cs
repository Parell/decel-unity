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
            public Laser laser;
            public Turret turret;
            public Body target;
            public float range;
            public int shotsAtTarget;
        }

        [SerializeField] private GunData[] turretGuns;
        [SerializeField] private GunData[] missileGuns;
        [SerializeField] private GunData linearGun;
        [SerializeField] private LayerMask layerMask;
        private Body body;

        private Camera mainCamera;
        private Mover mover;
        private Vessel vessel;

        private void Start()
        {
            body = GetComponent<Body>();

            mainCamera = Camera.main;
            mover = GetComponent<Mover>();
            vessel = GetComponent<Vessel>();
        }

        private void Update()
        {
            if (vessel.fireMissile)
            {
                for (int i = 0; i < missileGuns.Length; i++)
                {
                    if (missileGuns[i].turret == null)
                    {
                        missileGuns[i].gun.FireSingleShot();
                    }
                }
            }

            UpdateTurrets();
        }

        // private void UpdateLinearGun()
        // {
        //     List<Body> targets = new List<Body>();

        //     foreach (Body body in PhysicsManager.bodies)
        //     {
        //         if (body == this.body) { continue; }
        //         if (body.bodyData.type == BodyType.Missile || body.bodyData.type == BodyType.Vessel)
        //         {
        //             if ((body.rb.position - this.body.rb.position).sqrMagnitude < (linearGun.range * linearGun.range))
        //             {
        //                 targets.Add(body);
        //             }
        //         }
        //     }

        //     Vector2 centerOfView = new Vector2(0.5f, 0.5f);
        //     float centerRadius = 0.05f;

        //     int closestIndex = -1;
        //     float maxDistance = 1;
        //     for (int i = 0; i < targets.Count; i++)
        //     {
        //         Vector3 position = mainCamera.WorldToViewportPoint(targets[i].rb.position);

        //         if (position.z < 0 || position.x > 1 || position.x < 0 || position.y > 1 || position.y < 0)
        //         {
        //             continue;
        //         }

        //         float distanceFromCenter = MathExtentions.FastMagnitude(new Vector2(position.x, position.y) - centerOfView);

        //         if (distanceFromCenter < centerRadius)
        //         {
        //             if (distanceFromCenter < maxDistance)
        //             {
        //                 maxDistance = distanceFromCenter;
        //                 closestIndex = i;
        //             }
        //         }
        //     }

        //     if (closestIndex != -1)
        //     {
        //         linearGun.target = targets[closestIndex];

        //         Vector3 relitivePosition = linearGun.target.rb.position + linearGun.target.rb.velocity * Time.fixedDeltaTime - (body.rb.position + body.rb.velocity * Time.fixedDeltaTime);
        //         Vector3 relitiveVelocity = linearGun.target.rb.velocity - body.rb.GetPointVelocity(linearGun.gun.transform.position);
        //         float timeToImpact = MathExtentions.FastMagnitude(relitivePosition) / (MathExtentions.FastMagnitude(relitiveVelocity) + linearGun.gun.muzzleVelocity);
        //         Vector3 impactPositions = linearGun.target.rb.position + linearGun.target.rb.velocity * timeToImpact;

        //         mover.targetRotation = Quaternion.LookRotation(MathExtentions.FastNorimalize(impactPositions - body.rb.position), mainCamera.transform.up);
        //     }
        //     else
        //     {
        //         mover.targetRotation = mainCamera.transform.rotation;
        //     }

        //     if (Quaternion.Angle(mover.targetRotation, body.rb.rotation) < 10)
        //     {
        //         linearGun.gun.FireSingleShot();
        //     }
        // }

        private void UpdateTurrets()
        {
            for (int i = 0; i < turretGuns.Length; i++)
            {
                List<Body> targets = new List<Body>();

                foreach (Body body in PhysicsManager.bodies)
                {
                    if (body == this.body) { continue; }
                    // || body.bodyData.type == BodyType.Vessel
                    if (body.bodyData.type == BodyType.Missile)
                    {
                        if ((body.rb.position - this.body.rb.position).sqrMagnitude < (turretGuns[i].range * turretGuns[i].range))
                        {
                            targets.Add(body);
                        }
                    }
                }

                int targetsCount = targets.Count;

                if (targetsCount <= 0) { continue; }

                float[] timesToImpact = new float[targetsCount];
                Vector3[] impactPositions = new Vector3[targetsCount];

                for (int k = 0; k < targetsCount; k++)
                {
                    if (turretGuns[i].laser)
                    {
                        impactPositions[k] = targets[k].rb.position + targets[k].rb.velocity * Time.fixedDeltaTime;
                    }
                    else
                    {
                        Vector3 relitivePosition = targets[k].rb.position + targets[k].rb.velocity * Time.fixedDeltaTime - (body.rb.position + body.rb.velocity * Time.fixedDeltaTime);
                        Vector3 relitiveVelocity = targets[k].rb.velocity - body.rb.GetPointVelocity(turretGuns[i].gun.transform.position);
                        timesToImpact[k] = MathExtentions.FastMagnitude(relitivePosition) / (MathExtentions.FastMagnitude(relitiveVelocity) + turretGuns[i].gun.muzzleVelocity);
                        impactPositions[k] = targets[k].rb.position + targets[k].rb.velocity * timesToImpact[k];
                    }
                }

                int index = 0;
                float shortest = float.MaxValue;
                for (int h = 0; h < targetsCount; h++)
                {
                    if (timesToImpact[h] < shortest)
                    {
                        index = h;
                        shortest = timesToImpact[h];
                    }
                }

                turretGuns[i].target = targets[index];
                turretGuns[i].turret.aimPosition = impactPositions[index];

                if (turretGuns[i].turret.isAimed)
                {
                    if (turretGuns[i].laser)
                    {
                        turretGuns[i].laser.FireSingleShot();
                    }
                    else
                    {
                        turretGuns[i].gun.FireSingleShot();
                    }
                }
            }
        }
    }
}
