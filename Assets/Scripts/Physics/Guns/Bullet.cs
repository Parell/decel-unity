using UnityEngine;
using System.Collections.Generic;

namespace Decel
{
    public class Bullet : MonoBehaviour
    {
        [Header("Prefabs")]
        [SerializeField] private ParticleSystem impactFXPrefab;
        [SerializeField] private ParticleSystem explodeFXPrefab;
        [SerializeField] private List<TrailRenderer> childTrails = new List<TrailRenderer>();
        [Header("Motion")]
        public LayerMask rayHitLayers = -1;
        public float timeToLive = 5f;
        public float bulletLength = 1f;

        [Header("Thick Bullets")]
        public bool isThick;
        public float bulletDiameter = 1f;

        [Header("Explosions")]
        public bool explodeOnImpact;
        public bool explodeOnTimeout;

#if UNITY_EDITOR
        [Header("Debug")]
        [SerializeField] private bool showDebugVisuals;
#endif

        [SerializeField] private Body body;
        private HashSet<Rigidbody> ignoredRigidbodies = new HashSet<Rigidbody>();
        private HashSet<Collider> ignoredColliders = new HashSet<Collider>();
        private static RaycastHit[] raycastHits = new RaycastHit[32];

        public float secondsSinceFired { get; private set; }
        public bool isFired { get; private set; }

        private void Awake()
        {
            if (body == null)
            {
                Debug.LogError(name + ": Bullet requires an assigned Body");
            }
        }

        private void FixedUpdate()
        {
            UpdateBullet(Time.fixedDeltaTime);
        }

        public void Fire(Vector3 position, Quaternion rotation, Vector3 inheritedVelocity, float muzzleVelocity, float deviation)
        {
            body.bodyData.position = (Vector3d)position;

            Vector3 deviationAngle = Vector3.zero;
            deviationAngle.x = Random.Range(-deviation, deviation);
            deviationAngle.y = Random.Range(-deviation, deviation);
            Quaternion deviationRotation = Quaternion.Euler(deviationAngle);

            body.rigidbody.rotation = rotation * deviationRotation;
            body.bodyData.velocity = (Vector3d)((transform.forward * muzzleVelocity) + inheritedVelocity);

            isFired = true;
        }

        public (bool hitSomething, RaycastHit hitInfo) RunHitDetection(Vector3 position, Vector3 velocity, float deltaTime)
        {
            return isThick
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
            if (explodeFXPrefab != null)
            {
                Instantiate(explodeFXPrefab, explodePosition, explodeRotation).Play();
            }

            HandleExplosionDamage(explodePosition);

            CleanUpTrails();
            Destroy(gameObject);
        }

        public void DestroyBulletFromImpact(Vector3 impactedPoint, Quaternion impactRotation)
        {
            if (impactFXPrefab != null)
            {
                Instantiate(impactFXPrefab, impactedPoint, impactRotation).Play();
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
                if (explodeOnTimeout)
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

                    if (explodeOnImpact)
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
            if (hitInfo.transform.TryGetComponent(out Health health))
            {
                health.TakeDamage(1);
            }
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
                radius: bulletDiameter * .5f,
                maxDistance: bulletLength + velocity.magnitude * deltaTime,
                results: raycastHits,
                layerMask: rayHitLayers);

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
                    maxDistance: bulletLength + velocity.magnitude * deltaTime,
                    layerMask: rayHitLayers,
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
                maxDistance: bulletLength + velocity.magnitude * deltaTime,
                layerMask: rayHitLayers,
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
            foreach (var trail in childTrails)
            {
                trail.transform.SetParent(null);
                trail.emitting = false;
            }
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (!showDebugVisuals) { return; }

            Gizmos.matrix = transform.localToWorldMatrix;

            Gizmos.DrawLine(Vector3.right, Vector3.left);
            Gizmos.DrawLine(Vector3.up, Vector3.down);
            Gizmos.DrawLine(Vector3.zero, transform.forward * bulletLength);

            var bulletHead = new Vector3(0f, 0f, bulletLength);
            Gizmos.DrawLine(bulletHead + Vector3.right, bulletHead + Vector3.right);
            Gizmos.DrawLine(bulletHead + Vector3.up, bulletHead + Vector3.down);

            Gizmos.matrix = Matrix4x4.identity;

            var velocity = Vector3.zero;
            if (Application.isPlaying)
            {
                velocity = body.rigidbody.velocity * Time.fixedDeltaTime;
            }

            if (isThick)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawLine(transform.position - velocity, transform.position);
                Gizmos.DrawWireSphere(transform.position, bulletDiameter * .5f);

                Gizmos.color = Color.yellow;
                Gizmos.DrawLine(transform.position + velocity, transform.position);
                Gizmos.DrawWireSphere(transform.position + velocity, bulletDiameter * .5f);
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
