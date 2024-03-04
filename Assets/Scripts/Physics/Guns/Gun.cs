using UnityEngine;
using System.Collections.Generic;

namespace Decel
{
    public class GunBarrel
    {
        public float RecoilLength = 0.3f;
        public float RecoverSpeed = 1f;

        private Transform barrel = null;
        private Vector3 startLocalPosition = Vector3.zero;
        private float recoil = 0f;

        public GunBarrel(Transform barrel, float recoilLength, float recoverSpeed)
        {
            this.barrel = barrel;
            RecoilLength = recoilLength;
            RecoverSpeed = recoverSpeed;
            startLocalPosition = this.barrel.localPosition;
        }

        public void FireRecoil()
        {
            recoil = RecoilLength;
        }

        public void ResetBarrelOverTime(float deltaTime)
        {
            recoil = Mathf.MoveTowards(recoil, 0f, RecoverSpeed * deltaTime);

            // This means that when a barrel is fully reset it'll never be EXACTLY
            // back at where it started, but this distance should be small enough
            // that hopefully it won't be noticeable.
            if (recoil > 0f)
            {
                barrel.transform.localPosition = startLocalPosition + (Vector3.back * recoil);
            }
        }
    }

    public class Gun : MonoBehaviour
    {
        [Header("Ballistics")]
        public float FireDelay = .2f;
        public float muzzleVelocity = 200f;
        public float Deviation = .1f;
        //public bool AutoInheritVelocity = true;

        [Header("Gimballing")]
        public bool useGimballedAiming = false;
        public bool GimbalOnlyWhenInRange = false;
        [Range(0f, 180f)] public float GimbalRange = 10f;
        public Vector3 gimbalTarget = Vector3.zero;

        [Header("Fire Points")]
        public bool IsSequentialFiring = false;

        [SerializeField] private List<Transform> FirePoints = new List<Transform>();

        [Header("Barrel Visuals")]
        public float RecoilLength = 0.3f;
        public float RecoilRecoverSpeed = 1f;

        [SerializeField] private List<Transform> RecoilingBarrels = new List<Transform>();

        [Header("Firing")]
        public Bullet bulletPrefab = null;
        [SerializeField] private ParticleSystem MuzzleFlashPrefab = null;
        public bool IsFiring = false;
        public bool IgnoreOwnRigidbody = true;

        [Header("Ammo")]
        public bool UseAmmo = false;
        public int MaxAmmo = 300;

        private Dictionary<Transform, ParticleSystem> firePointToMuzzleFlash = new Dictionary<Transform, ParticleSystem>();
        private List<GunBarrel> barrelVisuals = new List<GunBarrel>();

        private List<Rigidbody> ignoredRigidbodies = new List<Rigidbody>();
        private List<Collider> ignoredColliders = new List<Collider>();

        private float lastShotTime = -float.MaxValue;
        private int firePointIndex = 0;

        public new Rigidbody rigidbody { get; private set; } = null;
        //public bool HasRigidbody { get; private set; } = false;

        public Vector3 InheritedVelocity { get; set; } = Vector3.zero;

        public bool ReadyToFire => Time.time - lastShotTime >= FireDelay && HasAmmo;

        public bool HasAmmo => !UseAmmo || (UseAmmo && AmmoCount > 0);
        public int AmmoCount { get; private set; } = 300;

        private void Awake()
        {
            rigidbody = GetComponentInParent<Rigidbody>();
            //HasRigidbody = Rigidbody != null;

            if (FirePoints.Count == 0)
            {
                RegisterFirePoint(transform);
            }
            else
            {
                foreach (var firePoint in FirePoints)
                {
                    RegisterFirePoint(firePoint);
                }
            }

            if (RecoilingBarrels.Count > 0)
            {
                foreach (var barrel in RecoilingBarrels)
                {
                    RegisterRecoilingBarrel(barrel);
                }
            }
        }

        private void RegisterFirePoint(Transform firePoint)
        {
            if (firePoint == null) { return; }

            if (MuzzleFlashPrefab != null)
            {
                var muzzleFlash = Instantiate(MuzzleFlashPrefab, firePoint, false);
                firePointToMuzzleFlash.Add(firePoint, muzzleFlash);
            }
        }

        private void RegisterRecoilingBarrel(Transform barrel)
        {
            if (barrel == null) { return; }

            var recoilingBarrel = new GunBarrel(barrel, RecoilLength, RecoilRecoverSpeed);
            barrelVisuals.Add(recoilingBarrel);
        }

        private void FixedUpdate()
        {
            // if (HasRigidbody && AutoInheritVelocity)
            // {
            InheritedVelocity = rigidbody.velocity;
            // }

            if (IsFiring)
            {
                AttemptFireShot(InheritedVelocity);
            }

            foreach (var barrel in barrelVisuals)
            {
                barrel.ResetBarrelOverTime(Time.deltaTime);
            }
        }

        public void ReloadAmmo()
        {
            AmmoCount = MaxAmmo;
        }

        public void SetAmmo(int ammo)
        {
            AmmoCount = ammo;
        }

        // public (bool hitSomething, RaycastHit hitInfo) GetPredictedImpactPoint(float timeStep)
        // {
        //     var willHitSomething = false;
        //     var firePoint = FirePoints[firePointIndex % FirePoints.Count];

        //     RaycastHit hitInfo = new RaycastHit();

        //     var simPosition = firePoint.position;
        //     var simVelocity = firePoint.forward * MuzzleVelocity + InheritedVelocity;

        //     var simTime = 0f;
        //     var maxSimTime = BulletPrefab.TimeToLive;

        //     while (simTime < maxSimTime && !willHitSomething)
        //     {
        //         (simPosition, simVelocity) = BulletPrefab.CalculateBulletMotion(simPosition, simVelocity, timeStep);
        //         (willHitSomething, hitInfo) = BulletPrefab.RunHitDetection(simPosition, simVelocity, timeStep);

        //         if (willHitSomething)
        //         {
        //             willHitSomething = true;
        //         }

        //         simTime += timeStep;
        //     }

        //     return (willHitSomething, hitInfo);
        // }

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
            return AttemptFireShot(InheritedVelocity);
        }

        private bool AttemptFireShot(Vector3 inheritedVelocity)
        {
            if (!ReadyToFire)
            {
                return false;
            }

            if (IsSequentialFiring)
            {
                // Cycle between all the fire points.
                var firePoint = FirePoints[firePointIndex % FirePoints.Count];
                FireBulletFromFirePoint(firePoint, inheritedVelocity);
                firePointIndex += 1;

                AmmoCount -= 1;
            }
            else
            {
                // Fire from all barrels at once.
                foreach (var firePoint in FirePoints)
                {
                    FireBulletFromFirePoint(firePoint, inheritedVelocity);
                    firePointIndex += 1;

                    AmmoCount -= 1;
                }
            }

            lastShotTime = Time.time;
            return true;
        }

        private void FireBulletFromFirePoint(Transform firePoint, Vector3 velocity)
        {
            var bullet = Instantiate(bulletPrefab, firePoint.transform.position, firePoint.transform.rotation);
            var body = bullet.GetComponent<Body>();
            PhysicsManager.Instance.AddBody(body);

            // && HasRigidbody
            if (IgnoreOwnRigidbody)
            {
                bullet.AddIgnoredRigidbody(rigidbody);
            }

            if (ignoredRigidbodies.Count > 0)
            {
                bullet.AddIgnoredRigidbodies(ignoredRigidbodies);
            }

            if (ignoredColliders.Count > 0)
            {
                bullet.AddIgnoredColliders(ignoredColliders);
            }

            var bulletRotation = firePoint.transform.rotation;

            var isGimballingAllowed = useGimballedAiming;
            if (isGimballingAllowed && GimbalOnlyWhenInRange)
            {
                var angleToTarget = Vector3.Angle(
                    from: gimbalTarget - firePoint.position,
                    to: firePoint.forward);

                isGimballingAllowed = angleToTarget < GimbalRange;
            }

            if (isGimballingAllowed)
            {
                bulletRotation = Quaternion.RotateTowards(
                    from: bulletRotation,
                    to: Quaternion.LookRotation(gimbalTarget - firePoint.position, firePoint.up),
                    maxDegreesDelta: GimbalRange);
            }

            bullet.Fire(
                position: firePoint.transform.position,
                rotation: bulletRotation,
                velocity,
                muzzleVelocity,
                Deviation);

            if (barrelVisuals.Count > 0)
            {
                barrelVisuals[firePointIndex % barrelVisuals.Count].FireRecoil();
            }

            if (firePointToMuzzleFlash.ContainsKey(firePoint))
            {
                firePointToMuzzleFlash[firePoint].Play();
            }
        }
    }
}
