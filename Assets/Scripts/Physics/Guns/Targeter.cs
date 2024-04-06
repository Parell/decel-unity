using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Decel
{
    public class Targeter : MonoBehaviour
    {
        [System.Serializable]
        public class GunType
        {
            public Gun gun;
            public GunAim gunAim;
            public bool autoAim;
        }

        [SerializeField] private GunType[] linearGuns;
        [SerializeField] private GunType[] pDGuns;
        [SerializeField] private Body linearTarget;
        public Vector3 predictedPosition;
        [SerializeField] private int maxMissileAmmo = 10;
        [SerializeField] private Transform missileLauncher;
        [SerializeField] private GameObject missilePrefab;

        public int missileAmmo { get; private set; }

        private Transform cameraTransform;
        private Body body;
        private Mover mover;

        private void Start()
        {
            cameraTransform = Camera.main.transform;
            body = GetComponent<Body>();
            mover = GetComponent<Mover>();
            missileAmmo = maxMissileAmmo;
        }

        // Point defence cannons target designation
        // Make targeter modular with statics and seperate functionality

        // Missile targeting list here?
        // pdc overrun glich if to close ignore?
        // pdc target velocities that allign and are about to hit 

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Space))
            {
                LaunchMissile();
            }

            if (Input.GetKey(KeyCode.Mouse0))
            {
                mover.targetRotation = Quaternion.LookRotation((predictedPosition - body.rigidbody.position).normalized, cameraTransform.up);
                FireLinearGun();

                if (PhysicsManager.timeScaleIndex != 1)
                {
                    PhysicsManager.timeScaleIndex = 1;
                    PhysicsManager.timeScale = PhysicsManager.timeScales[1];
                }
            }
        }

        private void FixedUpdate()
        {
            predictedPosition = PredictBullet(0, linearGuns, linearTarget);

            for (int i = 0; i < pDGuns.Length; i++)
            {
                var data = new List<(Vector3 missilePosition, Body missile)>();

                for (int j = 0; j < PhysicsManager.bodies.Count; j++)
                {
                    if (PhysicsManager.bodies[j].TryGetComponent(out Missile missile))
                    {
                        if (missile.launcherBody == body) { continue; }

                        data.Add((PhysicsManager.bodies[j].rigidbody.position, missile.body));
                    }
                }

                data = data.OrderBy(k => (body.rigidbody.position - k.missilePosition).sqrMagnitude).ToList();

                Body pDTarget = null;
                if (data.Count > 0)
                {
                    pDTarget = data[0].missile;
                }

                if (!pDTarget) { return; }

                pDGuns[i].gunAim.aimPosition = PredictBullet(i, pDGuns, pDTarget);
                if (pDGuns[i].gunAim.isAimed)
                {
                    pDGuns[i].gun.FireSingleShot();
                }
            }
        }

        public void FireLinearGun()
        {
            if (!linearTarget) { return; }

            for (int i = 0; i < linearGuns.Length; i++)
            {
                linearGuns[i].gunAim.aimPosition = PredictBullet(i, linearGuns, linearTarget);
                if (linearGuns[i].gunAim.isAimed)
                {
                    linearGuns[i].gun.FireSingleShot();
                }
            }
        }

        public void LaunchMissile()
        {
            var missileBody = Instantiate(missilePrefab).GetComponent<Body>();

            PhysicsManager.Instance.AddBody(missileBody);
            missileBody.bodyData.position = (Vector3d)transform.TransformPoint(missileLauncher.localPosition);
            missileBody.transform.rotation = missileLauncher.rotation;
            missileBody.bodyData.velocity = body.bodyData.velocity;
            missileBody.Collisions(true);

            var missileScript = missileBody.GetComponent<Missile>();
            missileScript.launcherBody = body;
            missileScript.FindClosestTarget();
            missileAmmo--;
        }

        private Vector3 PredictBullet(int index, GunType[] gunArray, Body target)
        {
            var position = gunArray[index].gun.transform.position;
            var velocity = gunArray[index].gun.rigidbody.GetPointVelocity(position);

            var predictedPosition = position + velocity + 0.5f * (Vector3)body.bodyData.acceleration;
            var predictedTargetPosition = target.rigidbody.position + target.rigidbody.velocity + 0.5f * (Vector3)target.bodyData.acceleration;

            var timeToHit = (predictedTargetPosition - predictedPosition).magnitude / gunArray[index].gun.muzzleVelocity;

            var relitiveVelocity = target.rigidbody.velocity - velocity;
            var relitiveAcceleration = (Vector3)(target.bodyData.acceleration - body.bodyData.acceleration);

            return target.rigidbody.position + relitiveVelocity * timeToHit + 0.5f * relitiveAcceleration * timeToHit * timeToHit;
        }
    }
}
