using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    public class Weapons : MonoBehaviour
    {
        [System.Serializable]
        private class WeaponData
        {
            public Body target;
            public float range;
            public int shotsAtTarget;
            public Gun gun;
            public Turret turret;
        }

        [SerializeField] private WeaponData[] turretGuns;
        [SerializeField] private Gun[] missileGuns;
        [SerializeField] private Gun[] linearGun;

        private Camera mainCamera;
        private Body body;
        private Mover mover;
        private Vessel vessel;

        private float assignmentWeight;
        private float timeWeight;
        private float typeWeight;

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
                    missileGuns[i].FireSingleShot();
                    // needs a physical ammo type for when missiles are on out side of vessel, deactivates missile visual and instanciates new missile with FireSingleShot.
                }
            }

            UpdateTurrets();
        }

        private readonly List<Body> potentialTargets = new List<Body>();

        private (Body target, Vector3 aimPosition) ReturnTurretTarget(Gun gun)
        {
            var aimPositions = new Vector3[potentialTargets.Count];
            int index = 0;
            float bestScore = float.MinValue;
            for (int i = 0; i < potentialTargets.Count; i++)
            {
                var target = potentialTargets[i];

                float assignmentScore = 1f - Mathf.Clamp01(0 / 10f);

                Vector3 relitiveAcceleration = (Vector3)(body.bodyData.acceleration - target.bodyData.acceleration);

                Vector3 relitivePosition = target.rb.position + target.rb.velocity * Time.fixedDeltaTime - (body.rb.position + body.rb.velocity * Time.fixedDeltaTime);
                Vector3 relitiveVelocity = target.rb.velocity - body.rb.GetPointVelocity(gun.transform.position);

                float timeScore = 0f;
                float timeToCollision = relitivePosition.sqrMagnitude / (relitiveVelocity.sqrMagnitude + (gun.muzzleVelocity * gun.muzzleVelocity));
                if (timeToCollision > 0f) { timeScore = 1f - Mathf.Clamp01(timeToCollision / 10f); }

                aimPositions[i] = Mover.PredictPosition(relitivePosition, relitiveVelocity, relitiveAcceleration, timeToCollision);

                float typeScore = 0f;
                if (target.type == BodyType.Missile) typeScore = 1f;
                else if (target.type == BodyType.Vessel) typeScore = 0f;

                float score = (assignmentScore * assignmentWeight) + (timeScore * timeWeight) + (typeScore * typeWeight);

                if (score > bestScore)
                {
                    bestScore = score;
                    index = i;
                }
            }


            if (potentialTargets[index] != null)
            {
                return (potentialTargets[index], aimPositions[index]);
            }
            else
            {
                return (null, Vector3.zero);
            }
        }

        private void UpdateTurrets()
        {
            potentialTargets.Clear();

            foreach (var candidate in PhysicsManager.bodies)
            {
                if (candidate.faction != body.faction && (candidate.type == BodyType.Vessel || candidate.type == BodyType.Missile))
                {
                    potentialTargets.Add(candidate);
                }
            }

            if (potentialTargets.Count == 0) { return; }

            for (int i = 0; i < turretGuns.Length; i++)
            {
                var data = ReturnTurretTarget(turretGuns[i].gun);

                turretGuns[i].turret.aimPosition = data.aimPosition;
                turretGuns[i].target = data.target;

                if (turretGuns[i].turret.isAimed)
                {
                    turretGuns[i].gun.FireSingleShot();
                }
            }
        }
    }
}
