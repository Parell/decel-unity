using UnityEngine;
using System.Collections.Generic;

namespace Decel
{
    public class Projectile : MonoBehaviour
    {
        [Header("Prefabs")]
        [SerializeField] private ParticleSystem impactFXPrefab;
        [SerializeField] private ParticleSystem explodeFXPrefab;
        [SerializeField] private List<TrailRenderer> childTrails = new List<TrailRenderer>();
        [Header("Motion")]
        [SerializeField] private Body body;
        public LayerMask rayHitLayers = -1;
        public float timeToLive = 5f;
        public float length = 1f;
        [Header("Collisions")]
        public bool isThick;
        public float diameter = 1f;
        [Header("Explosions")]
        public bool explodeOnImpact;
        public bool explodeOnTimeout;
#if UNITY_EDITOR
        [Header("Debug")]
        [SerializeField] private bool showDebugVisuals;
#endif

        private HashSet<Rigidbody> ignoredRigidbodies = new HashSet<Rigidbody>();
        private HashSet<Collider> ignoredColliders = new HashSet<Collider>();
        private static RaycastHit[] raycastHits = new RaycastHit[32];
        public float secondsSinceFired { get; private set; }
        public bool isFired { get; private set; }

        private float initalSecondsSinceFired;

        public void Reset()
        {
            secondsSinceFired = initalSecondsSinceFired;
            ignoredRigidbodies.Clear();
            ignoredColliders.Clear();

            if (TryGetComponent(out Health health))
            {
                health.Rest();
            }
        }

        private void Awake()
        {
            initalSecondsSinceFired = secondsSinceFired;

            if (body == null)
            {
                Debug.LogError(name + ": Bullet requires an assigned Body");
            }
        }

        private void FixedUpdate()
        {
            UpdateProjectile(Time.fixedDeltaTime);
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

        public void DestroyFromExplosion(Vector3 explodePosition, Quaternion explodeRotation)
        {
            if (explodeFXPrefab != null)
            {
                Instantiate(explodeFXPrefab, explodePosition, explodeRotation).Play();
            }

            HandleExplosionDamage(explodePosition);

            DestroySilently();
        }

        public void DestroyFromImpact(Vector3 impactedPoint, Quaternion impactRotation)
        {
            if (impactFXPrefab != null)
            {
                Instantiate(impactFXPrefab, impactedPoint, impactRotation).Play();
            }

            DestroySilently();
        }

        public void DestroySilently()
        {
            CleanUpTrails();
            PhysicsManager.Instance.RemoveBody(body);
            PoolManager.Deallocate(gameObject);
        }

        private void UpdateProjectile(float deltaTime)
        {
            secondsSinceFired += deltaTime;

            if (secondsSinceFired > timeToLive)
            {
                if (explodeOnTimeout)
                {
                    DestroyFromExplosion(transform.position, transform.rotation);
                }
                else
                {
                    DestroySilently();
                }
            }
            else
            {
                //move bullet

                var (hitSomething, hitInfo) = RunHitDetection((Vector3)body.bodyData.position, (Vector3)body.bodyData.velocity, deltaTime);

                if (hitSomething)
                {
                    HandleImpactDamage(hitInfo);
                    HandleExplosionDamage(hitInfo.point);

                    if (explodeOnImpact)
                    {
                        DestroyFromExplosion(hitInfo.point, transform.rotation);
                    }
                    else
                    {
                        DestroyFromImpact(hitInfo.point, transform.rotation);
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

        private (bool hitSomething, RaycastHit hitInfo) RunHitDetection(Vector3 position, Vector3 velocity, float deltaTime)
        {
            return isThick
                ? RunThickHitDetection(position, velocity, deltaTime)
                : RunRayHitDetection(position, velocity, deltaTime);
        }

        private (bool hitSomething, RaycastHit hitInfo) RunThickHitDetection(Vector3 position, Vector3 velocity, float deltaTime)
        {
            // For thick bullets, first do collision detection only on things considered targets.
            int hitCount = Physics.SphereCastNonAlloc(
                origin: position,
                direction: velocity.normalized,
                radius: diameter * .5f,
                maxDistance: length + velocity.magnitude * deltaTime,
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
                    maxDistance: length + velocity.magnitude * deltaTime,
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
                maxDistance: length + velocity.magnitude * deltaTime,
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
            Gizmos.DrawLine(Vector3.zero, transform.forward * length);

            var bulletHead = new Vector3(0f, 0f, length);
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
                Gizmos.DrawWireSphere(transform.position, diameter * .5f);

                Gizmos.color = Color.yellow;
                Gizmos.DrawLine(transform.position + velocity, transform.position);
                Gizmos.DrawWireSphere(transform.position + velocity, diameter * .5f);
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
