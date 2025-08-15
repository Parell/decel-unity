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
            public float range;
            public int shotsAtTarget;
        }

        [SerializeField] private GunData[] turretGuns;
        [SerializeField] private GunData[] missileGuns;
        [SerializeField] private GunData linearGun;
        [SerializeField] private LayerMask layerMask;

        private Camera mainCamera;
        private Body body;
        private Mover mover;
        private Vessel vessel;

        private void Start()
        {
            mainCamera = Camera.main;
            body = GetComponent<Body>();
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

        private void UpdateTurrets()
        {
            for (int i = 0; i < turretGuns.Length; i++)
            {
                List<Body> targets = new List<Body>();

                foreach (Body body in PhysicsManager.bodies)
                {
                    if (body == this.body) { continue; }

                    if (body.type == BodyType.Missile || body.type == BodyType.Vessel)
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
                    Vector3 relitivePosition = targets[k].rb.position + targets[k].rb.velocity * Time.fixedDeltaTime - (body.rb.position + body.rb.velocity * Time.fixedDeltaTime);
                    Vector3 relitiveVelocity = targets[k].rb.velocity - body.rb.GetPointVelocity(turretGuns[i].gun.transform.position);
                    timesToImpact[k] = MathExtentions.FastMagnitude(relitivePosition) / (MathExtentions.FastMagnitude(relitiveVelocity) + turretGuns[i].gun.muzzleVelocity);
                    impactPositions[k] = targets[k].rb.position + targets[k].rb.velocity * timesToImpact[k];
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
                    turretGuns[i].gun.FireSingleShot();
                }
            }
        }
    }
}
