using UnityEngine;
using System.Collections.Generic;

namespace Decel
{
    public class Barrel
    {
        public float recoilLength = 0.3f;
        public float recoverSpeed = 1f;

        private Transform barrel;
        private Vector3 startLocalPosition;
        private float recoil;

        public Barrel(Transform barrel, float recoilLength, float recoverSpeed)
        {
            this.barrel = barrel;
            this.recoilLength = recoilLength;
            this.recoverSpeed = recoverSpeed;
            startLocalPosition = barrel.localPosition;
        }

        public void FireRecoil()
        {
            recoil = recoilLength;
        }

        public void ResetBarrelOverTime(float deltaTime)
        {
            recoil = Mathf.MoveTowards(recoil, 0f, recoverSpeed * deltaTime);

            if (recoil > 0f)
            {
                barrel.transform.localPosition = startLocalPosition + (Vector3.back * recoil);
            }
        }
    }

    public class Gun : MonoBehaviour
    {
        [Header("Ballistics")]
        public float fireDelay = 0.2f;
        public float muzzleVelocity = 200f;
        public float deviation = 0.1f;

        [Header("Fire Points")]
        public bool isSequentialFiring;
        [SerializeField] private List<Transform> firePoints;

        [Header("Barrel Visuals")]
        public float recoilLength = 0.3f;
        public float recoilRecoverSpeed = 1f;
        [SerializeField] private List<Transform> recoilingBarrels;

        [Header("Firing")]
        public Projectile bulletPrefab;
        [SerializeField] private ParticleSystem muzzleFlashPrefab;
        public bool isFiring;
        public bool ignoreOwnRigidbody = true;

        [Header("Ammo")]
        public bool useAmmo;
        public int maxAmmo = 300;

        private List<Barrel> barrelVisuals = new List<Barrel>();
        private List<Rigidbody> ignoredRigidbodies = new List<Rigidbody>();
        private List<Collider> ignoredColliders = new List<Collider>();
        private bool warnedMissingBulletPrefab;
        private bool warnedMissingBulletBody;
        private bool warnedMissingPhysicsManager;
        private bool warnedMissingFirePoint;
        private bool warnedMissingMuzzleFlashCleanup;

        private float lastShotTime;
        private int firePointIndex;

        public Body body { get; private set; }
        public Vector3 inheritedVelocity { get; set; }

        public bool readyToFire => lastShotTime >= fireDelay && hasAmmo;
        public bool hasAmmo => !useAmmo || (useAmmo && ammoCount > 0);
        public int ammoCount { get; private set; }

        private void Awake()
        {
            body = GetComponentInParent<Body>();
            ReloadAmmo();

            if (firePoints.Count == 0)
            {
                Debug.LogWarning(name + ": needs to assign a fire point to fire. Using the gun transform instead.");
                firePoints.Add(transform);
            }
            else
            {
                foreach (var firePoint in firePoints)
                {
                    ValidateFirePoint(firePoint);
                }
            }

            if (recoilingBarrels.Count > 0)
            {
                foreach (var barrel in recoilingBarrels)
                {
                    RegisterRecoilingBarrel(barrel);
                }
            }
        }

        private void ValidateFirePoint(Transform firePoint)
        {
            if (firePoint == null)
            {
                Debug.LogWarning(name + ": found a null fire point reference.");
            }
        }

        private void SpawnMuzzleFlash(Transform firePoint)
        {
            if (firePoint == null)
            {
                return;
            }

            if (muzzleFlashPrefab == null)
            {
                return;
            }

            if (!warnedMissingMuzzleFlashCleanup && !muzzleFlashPrefab.TryGetComponent<DeallocateParticleSystem>(out _))
            {
                warnedMissingMuzzleFlashCleanup = true;
                Debug.LogWarning(name + ": muzzleFlashPrefab " + muzzleFlashPrefab.name + " does not have DeallocateParticleSystem and will not return to the pool.");
            }

            var muzzleFlashObject = PoolManager.Allocate(null, muzzleFlashPrefab.gameObject, firePoint.position, firePoint.rotation);
            if (muzzleFlashObject == null)
            {
                return;
            }

            var muzzleFlashBody = muzzleFlashObject.GetComponent<Body>();
            if (muzzleFlashBody != null)
            {
                muzzleFlashBody.bodyData.velocity = body.bodyData.velocity;
                muzzleFlashBody.rb.velocity = body.rb.velocity;
            }

            var muzzleFlashSystem = muzzleFlashObject.GetComponent<ParticleSystem>();
            if (muzzleFlashSystem == null)
            {
                return;
            }

            muzzleFlashSystem.Clear(true);
            muzzleFlashSystem.Play(true);
        }

        private void RegisterRecoilingBarrel(Transform barrel)
        {
            if (barrel == null) { return; }

            var recoilingBarrel = new Barrel(barrel, recoilLength, recoilRecoverSpeed);
            barrelVisuals.Add(recoilingBarrel);
        }

        private void FixedUpdate()
        {
            if (body == null || body.rb == null)
            {
                return;
            }

            inheritedVelocity = body.rb.velocity;
            float deltaTime = PhysicsManager.deltaTime;

            if (isFiring)
            {
                AttemptFireShot(inheritedVelocity);
            }

            foreach (var barrel in barrelVisuals)
            {
                barrel.ResetBarrelOverTime(deltaTime);
            }

            lastShotTime += deltaTime;
        }

        public void ReloadAmmo()
        {
            ammoCount = maxAmmo;
        }

        public void SetAmmo(int ammo)
        {
            ammoCount = ammo;
        }

        public void AddIgnoredCollider(Collider collider)
        {
            ignoredColliders.Add(collider);
        }

        public void ClearIgnoredColliderList()
        {
            ignoredColliders.Clear();
        }

        public void AddIgnoredRigidbody(Rigidbody rigidbody)
        {
            ignoredRigidbodies.Add(rigidbody);
        }

        public void ClearIgnoredRigidbodies()
        {
            ignoredRigidbodies.Clear();
        }

        public bool FireSingleShot()
        {
            return AttemptFireShot(inheritedVelocity);
        }

        private bool AttemptFireShot(Vector3 inheritedVelocity)
        {
            if (!readyToFire)
            {
                return false;
            }

            bool firedAnyShot = false;
            if (isSequentialFiring)
            {
                if (useAmmo && ammoCount <= 0)
                {
                    return false;
                }

                var firePoint = firePoints[firePointIndex % firePoints.Count];
                firedAnyShot = FireBulletFromFirePoint(firePoint, inheritedVelocity);
                firePointIndex += 1;
            }
            else
            {
                foreach (var firePoint in firePoints)
                {
                    if (useAmmo && ammoCount <= 0)
                    {
                        break;
                    }

                    if (FireBulletFromFirePoint(firePoint, inheritedVelocity))
                    {
                        ammoCount -= 1;
                        firedAnyShot = true;
                    }

                    firePointIndex += 1;
                }
            }

            if (firedAnyShot)
            {
                if (isSequentialFiring)
                {
                    ammoCount -= 1;
                }

                lastShotTime = 0;
            }

            return firedAnyShot;
        }

        private bool FireBulletFromFirePoint(Transform firePoint, Vector3 velocity)
        {
            if (firePoint == null)
            {
                if (!warnedMissingFirePoint)
                {
                    warnedMissingFirePoint = true;
                    Debug.LogWarning(name + ": attempted to fire from a missing fire point.");
                }

                return false;
            }

            if (bulletPrefab == null)
            {
                if (!warnedMissingBulletPrefab)
                {
                    warnedMissingBulletPrefab = true;
                    Debug.LogWarning(name + ": bulletPrefab is not assigned.");
                }

                return false;
            }

            if (PhysicsManager.Instance == null || body == null)
            {
                if (!warnedMissingPhysicsManager)
                {
                    warnedMissingPhysicsManager = true;
                    Debug.LogWarning(name + ": cannot fire bullets because the PhysicsManager or owning Body is missing.");
                }

                return false;
            }

            var allocatedBullet = PoolManager.Allocate(null, bulletPrefab.gameObject, firePoint.position, firePoint.rotation);
            if (allocatedBullet == null)
            {
                return false;
            }

            var bullet = allocatedBullet.GetComponent<Projectile>();
            if (bullet == null)
            {
                PoolManager.Deallocate(allocatedBullet);
                return false;
            }

            bullet.Reset();
            bullet.firedFrom = body;
            var bulletBody = bullet.GetComponent<Body>();
            if (bulletBody == null)
            {
                if (!warnedMissingBulletBody)
                {
                    warnedMissingBulletBody = true;
                    Debug.LogWarning(name + ": bulletPrefab " + bulletPrefab.name + " is missing a Body component.");
                }

                PoolManager.Deallocate(allocatedBullet);
                return false;
            }

            bulletBody.faction = bullet.firedFrom.faction;
            PhysicsManager.Instance.AddBody(bulletBody);

            bullet.AddIgnoredRigidbody(bulletBody.rb);

            if (ignoreOwnRigidbody)
            {
                bullet.AddIgnoredRigidbody(body.rb);
            }

            if (ignoredRigidbodies.Count > 0)
            {
                bullet.AddIgnoredRigidbodies(ignoredRigidbodies);
            }

            if (ignoredColliders.Count > 0)
            {
                bullet.AddIgnoredColliders(ignoredColliders);
            }

            bullet.Fire(
                position: firePoint.position,
                rotation: firePoint.rotation,
                velocity,
                muzzleVelocity,
                deviation);

            //body.AddForce((float)bulletBody.bodyData.mass * muzzleVelocity * -firePoint.forward);

            if (barrelVisuals.Count > 0)
            {
                barrelVisuals[firePointIndex % barrelVisuals.Count].FireRecoil();
            }

            SpawnMuzzleFlash(firePoint);
            return true;
        }
    }
}
