using UnityEngine;

namespace Decel
{
    public enum BodyType
    {
        Celestial, Vessel, Missile, Bullet, Temporary
    }

    [ExecuteAlways, RequireComponent(typeof(Rigidbody))]
    public class Body : MonoBehaviour
    {
        public BodyType type = BodyType.Temporary;
        public int faction = 0;
        public int targetingCount;
        public int missilesTargetingCount;
        [Space]
        public BodyData bodyData = new BodyData();
        [HideInInspector] public Rigidbody rb;

        private const int ScaledLayer = 3;
        public Transform scaledTransform;

        private void OnEnable()
        {
            if (rb == null) { rb = GetComponent<Rigidbody>(); }

            if (scaledTransform == null)
            {
                var root = GameObject.Find("Scaled");
                if (root == null)
                {
                    root = new GameObject("Scaled");
                    root.layer = ScaledLayer;
                }

                scaledTransform = new GameObject(gameObject.name).transform;
                scaledTransform.SetParent(root.transform, false);
                scaledTransform.localScale = Vector3.one;
                scaledTransform.gameObject.layer = ScaledLayer;
                scaledTransform.SetPositionAndRotation(transform.position * Constant.INVERSE_SCALE, transform.rotation);
            }

            if (scaledTransform.gameObject.layer != ScaledLayer)
            {
                scaledTransform.gameObject.layer = ScaledLayer;
            }

            if (!string.Equals(scaledTransform.gameObject.name, gameObject.name, System.StringComparison.Ordinal))
            {
                scaledTransform.gameObject.name = gameObject.name;
            }

            if (scaledTransform && !scaledTransform.gameObject.activeSelf)
            {
                scaledTransform.gameObject.SetActive(true);
            }
        }

        private void OnDisable()
        {
            targetingCount = 0;
            missilesTargetingCount = 0;

            if (scaledTransform && scaledTransform.gameObject.activeSelf)
            {
                scaledTransform.gameObject.SetActive(false);
            }
        }

#if UNITY_EDITOR
        private bool inEditor => Application.isEditor && !Application.isPlaying;
        private Vector3 lastTransformPostion;
        private Vector3d lastBodyDataPostion;
        private Vector3 lastScaledTransfromPostion;
        private Quaternion lastTransformRotation;
        private Quaternion lastScaledTransfromRotation;

        private void Update()
        {
            if (!inEditor) { return; }

            // if (keplerian.parentBody != null)
            // {
            //     keplerian.CartesianToKeplerian(bodyData);
            // }

            if (transform.position != lastTransformPostion)
            {
                lastTransformPostion = transform.position;
                bodyData.position = (Vector3d)transform.position;
                if (scaledTransform == null) { return; }
                scaledTransform.position = transform.position * Constant.INVERSE_SCALE;
            }
            else if (scaledTransform != null && scaledTransform.position != lastScaledTransfromPostion)
            {
                lastScaledTransfromPostion = scaledTransform.position;
                bodyData.position = (Vector3d)scaledTransform.position * Constant.SCALE;
                transform.position = scaledTransform.position * Constant.SCALE;
                scaledTransform.rotation = transform.rotation;
            }
            else if (bodyData.position != lastBodyDataPostion)
            {
                lastBodyDataPostion = bodyData.position;
                transform.position = (Vector3)bodyData.position;
                if (scaledTransform == null) { return; }
                scaledTransform.position = transform.position * Constant.INVERSE_SCALE;
            }

            if (transform.rotation != lastTransformRotation)
            {
                lastTransformRotation = transform.rotation;
                if (scaledTransform == null) { return; }
                scaledTransform.rotation = transform.rotation;
            }
            else if (scaledTransform != null && scaledTransform.rotation != lastScaledTransfromRotation)
            {
                lastScaledTransfromRotation = scaledTransform.rotation;
                transform.rotation = scaledTransform.rotation;
            }

            if (scaledTransform != null)
            {
                if (!string.Equals(scaledTransform.gameObject.name, gameObject.name, System.StringComparison.Ordinal))
                {
                    scaledTransform.gameObject.name = gameObject.name;
                }
            }
        }
#endif

        public void AddTorque(Vector3 worldTorque)
        {
            if (rb == null) { return; }

            if (bodyData.forceKinematic)
            {
                Debug.LogWarning($"{name} ignored AddTorque while forceKinematic is enabled.");
                return;
            }

            if (rb.isKinematic)
            {
                Quaternion inertiaRotation = rb.rotation * rb.inertiaTensorRotation;
                Vector3 principalTorque = Quaternion.Inverse(inertiaRotation) * worldTorque;
                Vector3 principalAngularVelocity = Quaternion.Inverse(inertiaRotation) * bodyData.angularVelocity;
                Vector3 principalAngularMomentum = new Vector3(
                    principalAngularVelocity.x * rb.inertiaTensor.x,
                    principalAngularVelocity.y * rb.inertiaTensor.y,
                    principalAngularVelocity.z * rb.inertiaTensor.z);
                Vector3 principalAngularAcceleration = principalTorque - Vector3.Cross(principalAngularVelocity, principalAngularMomentum);
                principalAngularAcceleration = new Vector3(
                    principalAngularAcceleration.x / Mathf.Max(1e-6f, rb.inertiaTensor.x),
                    principalAngularAcceleration.y / Mathf.Max(1e-6f, rb.inertiaTensor.y),
                    principalAngularAcceleration.z / Mathf.Max(1e-6f, rb.inertiaTensor.z));

                principalAngularVelocity += principalAngularAcceleration * Time.fixedDeltaTime * PhysicsManager.timeScale;
                bodyData.angularVelocity = inertiaRotation * principalAngularVelocity;
                bodyData.angularVelocity = Vector3.ClampMagnitude(bodyData.angularVelocity, rb.maxAngularVelocity);
                rb.angularVelocity = bodyData.angularVelocity;
            }
            else
            {
                rb.AddTorque(worldTorque);
            }
        }

        public void AddForce(Vector3 worldForce)
        {
            var acceleration = (Vector3)((Vector3d)worldForce / rb.mass);

            if (this == PhysicsManager.mainBody)
            {
                foreach (var body in PhysicsManager.bodies)
                {
                    if (body == PhysicsManager.mainBody) { continue; }

                    if (body.rb.isKinematic)
                    {
                        body.bodyData.velocity -= (Vector3d)acceleration * Time.fixedDeltaTime * PhysicsManager.timeScale;
                    }
                    else
                    {
                        body.rb.AddForce(-acceleration, ForceMode.Acceleration);
                    }
                }
            }
            else
            {
                if (rb.isKinematic)
                {
                    bodyData.velocity += (Vector3d)acceleration * Time.fixedDeltaTime * PhysicsManager.timeScale;
                }
                else
                {
                    rb.AddForce(acceleration, ForceMode.Acceleration);
                }
            }
        }

        public void Collisions(bool state)
        {
            if (bodyData.forceKinematic)
            {
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                rb.isKinematic = true;
                return;
            }

            rb.mass = (float)bodyData.mass;
            rb.angularVelocity = bodyData.angularVelocity;
            rb.velocity = (Vector3)bodyData.velocity;
            rb.position = (Vector3)bodyData.position;

            if (state)
            {
                rb.isKinematic = false;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                rb.detectCollisions = true;
            }
            else
            {
                rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
                rb.isKinematic = true;
                rb.detectCollisions = false;
            }
        }
    }
}
