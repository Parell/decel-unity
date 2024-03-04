using UnityEngine;
using System.Collections.Generic;

namespace Decel
{
    public class Bullet : MonoBehaviour
    {
        [Header("Prefabs")]
        [SerializeField] private ParticleSystem ImpactFXPrefab = null;
        [SerializeField] private ParticleSystem ExplodeFXPrefab = null;

        [SerializeField] private List<TrailRenderer> ChildTrails = new List<TrailRenderer>();

        [Header("Motion")]
        public LayerMask RayHitLayers = -1;
        public float timeToLive = 5f;
        public float GravityModifier = 0f;
        public float BulletLength = 1f;

        [Header("Thick Bullets")]
        public bool IsThick = false;
        public LayerMask ThickHitLayers = 0;
        public float BulletDiameter = 1f;

        [Header("Explosions")]
        public bool ExplodeOnImpact = false;
        public bool ExplodeOnTimeout = false;

#if UNITY_EDITOR
        [Header("Debug")]
        public bool ShowDebugVisuals = false;
#endif

        public Body body;

        private HashSet<Rigidbody> ignoredRigidbodies = new HashSet<Rigidbody>();
        private HashSet<Collider> ignoredColliders = new HashSet<Collider>();

        private static RaycastHit[] raycastHits = new RaycastHit[32];

        public float secondsSinceFired { get; private set; } = 0f;
        public bool IsFired { get; private set; } = false;

        private void FixedUpdate()
        {
            UpdateBullet(Time.fixedDeltaTime);
        }

        public void Fire(Vector3 position, Quaternion rotation, Vector3 inheritedVelocity, float muzzleVelocity, float deviation)
        {
            body.bodyData.position = (Vector3d)position;

            // Calculate a random deviation.
            Vector3 deviationAngle = Vector3.zero;
            deviationAngle.x = Random.Range(-deviation, deviation);
            deviationAngle.y = Random.Range(-deviation, deviation);
            Quaternion deviationRotation = Quaternion.Euler(deviationAngle);

            // Rotate the bullet to the direction requested, plus some random deviation.
            body.rigidbody.rotation = rotation * deviationRotation;

            body.bodyData.velocity = (Vector3d)((transform.forward * muzzleVelocity) + inheritedVelocity);

            IsFired = true;
        }

        public (bool hitSomething, RaycastHit hitInfo) RunHitDetection(Vector3 position, Vector3 velocity, float deltaTime)
        {
            return IsThick
                ? RunThickHitDetection(position, velocity, deltaTime)
                : RunRayHitDetection(position, velocity, deltaTime);
        }

        public void AddIgnoredRigidbody(Rigidbody rigidbody)
        {
            if (rigidbody != null)
            {
                ignoredRigidbodies.Add(rigidbody);
            }
        }

        public void AddIgnoredRigidbodies(IEnumerable<Rigidbody> rigidbodies)
        {
            foreach (var rigidbody in rigidbodies)
            {
                ignoredRigidbodies.Add(rigidbody);
            }
        }

        public void AddIgnoredCollider(Collider collider)
        {
            if (collider != null)
            {
                ignoredColliders.Add(collider);
            }
        }

        public void AddIgnoredColliders(IEnumerable<Collider> colliders)
        {
            foreach (var collider in colliders)
            {
                ignoredColliders.Add(collider);
            }
        }

        public void ExplodeBullet(Vector3 explodePosition, Quaternion explodeRotation)
        {
            if (ExplodeFXPrefab != null)
            {
                Instantiate(ExplodeFXPrefab, explodePosition, explodeRotation).Play();
            }

            HandleExplosionDamage(explodePosition);

            CleanUpTrails();
            Destroy(gameObject);
        }

        public void DestroyBulletFromImpact(Vector3 impactedPoint, Quaternion impactRotation)
        {
            if (ImpactFXPrefab != null)
            {
                Instantiate(ImpactFXPrefab, impactedPoint, impactRotation).Play();
            }

            CleanUpTrails();
            Destroy(gameObject);
        }

        public void DestroyBulletSilently()
        {
            CleanUpTrails();
            Destroy(gameObject);
        }

        private void UpdateBullet(float deltaTime)
        {
            secondsSinceFired += deltaTime;

            if (secondsSinceFired > timeToLive)
            {
                if (ExplodeOnTimeout)
                {
                    PhysicsManager.Instance.RemoveBody(body);
                    ExplodeBullet(transform.position, transform.rotation);
                }
                else
                {
                    PhysicsManager.Instance.RemoveBody(body);
                    DestroyBulletSilently();
                }
            }
            else
            {
                var (hitSomething, hitInfo) = RunHitDetection((Vector3)body.bodyData.position, (Vector3)body.bodyData.velocity, deltaTime);

                if (hitSomething)
                {
                    PhysicsManager.Instance.RemoveBody(body);

                    HandleImpactDamage(hitInfo);
                    HandleExplosionDamage(hitInfo.point);

                    if (ExplodeOnImpact)
                    {
                        ExplodeBullet(hitInfo.point, transform.rotation);
                    }
                    else
                    {
                        DestroyBulletFromImpact(hitInfo.point, transform.rotation);
                    }
                }
            }
        }

        private void HandleImpactDamage(RaycastHit hitInfo)
        {
        }

        private void HandleExplosionDamage(Vector3 explodePos)
        {
        }

        private bool IsHitAllowed(RaycastHit hit)
        {
            bool isHitAllowed = true;

            var hitRigidbody = hit.rigidbody;
            if (hitRigidbody != null && ignoredRigidbodies.Contains(hitRigidbody))
            {
                isHitAllowed = false;
            }
            else if (ignoredColliders.Contains(hit.collider))
            {
                isHitAllowed = false;
            }

            return isHitAllowed;
        }

        private (bool hitSomething, RaycastHit hitInfo) RunThickHitDetection(Vector3 position, Vector3 velocity, float deltaTime)
        {
            // For thick bullets, first do collision detection only on things considered targets.
            int hitCount = Physics.SphereCastNonAlloc(
                origin: position,
                direction: velocity.normalized,
                radius: BulletDiameter * .5f,
                maxDistance: BulletLength + velocity.magnitude * deltaTime,
                results: raycastHits,
                layerMask: ThickHitLayers);

            var (bulletHitSomething, closestHit) = GetClosestValidHit(raycastHits, hitCount);
            if (!bulletHitSomething)
            {
                // If the bullet didn't hit anything, then do normal raycast style hit detection
                // against other objects that we don't care about having generous hit detection.
                // This typically prevents unusual looking hit detection against large objects like
                // terrain or buildings.
                hitCount = Physics.RaycastNonAlloc(
                    origin: position,
                    direction: velocity.normalized,
                    maxDistance: BulletLength + velocity.magnitude * deltaTime,
                    layerMask: RayHitLayers,
                    results: raycastHits);

                (bulletHitSomething, closestHit) = GetClosestValidHit(raycastHits, hitCount);
            }

            return (bulletHitSomething, closestHit);
        }

        private (bool hitSomething, RaycastHit hitInfo) RunRayHitDetection(Vector3 position, Vector3 velocity, float deltaTime)
        {
            int hitCount = Physics.RaycastNonAlloc(
                origin: position,
                direction: velocity,
                maxDistance: BulletLength + velocity.magnitude * deltaTime,
                layerMask: ThickHitLayers | RayHitLayers,
                results: raycastHits);

            return GetClosestValidHit(raycastHits, hitCount);
        }

        private (bool hitSomething, RaycastHit closestHit) GetClosestValidHit(RaycastHit[] listOfHits, int hitCount)
        {
            if (hitCount == 0)
            {
                return (false, new RaycastHit());
            }

            RaycastHit closestHit = new RaycastHit();
            float closestDistance = float.MaxValue;
            bool hitSomething = false;

            if (IsHitAllowed(listOfHits[0]))
            {
                closestHit = listOfHits[0];
                closestDistance = listOfHits[0].distance;
                hitSomething = true;
            }

            for (int i = 0; i < hitCount; ++i)
            {
                if (IsHitAllowed(listOfHits[i]))
                {
                    if (listOfHits[i].distance < closestDistance)
                    {
                        closestDistance = listOfHits[i].distance;
                        closestHit = listOfHits[i];
                        hitSomething = true;
                    }
                }
            }

            return (hitSomething, closestHit);
        }

        private void CleanUpTrails()
        {
            foreach (var trail in ChildTrails)
            {
                trail.emitting = false;
                trail.autodestruct = true;
                trail.transform.SetParent(null);
            }
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (!ShowDebugVisuals) { return; }

            Gizmos.matrix = transform.localToWorldMatrix;

            Gizmos.DrawLine(Vector3.right, Vector3.left);
            Gizmos.DrawLine(Vector3.up, Vector3.down);
            Gizmos.DrawLine(Vector3.zero, transform.forward * BulletLength);

            var bulletHead = new Vector3(0f, 0f, BulletLength);
            Gizmos.DrawLine(bulletHead + Vector3.right, bulletHead + Vector3.right);
            Gizmos.DrawLine(bulletHead + Vector3.up, bulletHead + Vector3.down);

            Gizmos.matrix = Matrix4x4.identity;

            var velocity = body.rigidbody.velocity * Time.fixedDeltaTime;

            if (IsThick)
            {

                Gizmos.color = Color.red;
                Gizmos.DrawLine(transform.position - velocity, transform.position);
                Gizmos.DrawWireSphere(transform.position, BulletDiameter * .5f);

                Gizmos.color = Color.yellow;
                Gizmos.DrawLine(transform.position + velocity, transform.position);
                Gizmos.DrawWireSphere(transform.position + velocity, BulletDiameter * .5f);
            }
            else
            {
                Gizmos.color = Color.red;
                Gizmos.DrawLine(transform.position - velocity, transform.position);

                Gizmos.color = Color.yellow;
                Gizmos.DrawLine(transform.position + velocity, transform.position);
            }
        }
#endif
    }
}
