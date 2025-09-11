using UnityEngine;

namespace Decel
{
    public enum BodyType
    {
        Celestial, Vessel, Missile, Bullet, Station, Temporary
    }
    public enum Faction
    {
        None, Navstar, Uran, Europa, RedSuns
    }

    [ExecuteInEditMode, RequireComponent(typeof(Rigidbody))]
    public class Body : MonoBehaviour
    {
        public BodyType type = BodyType.Temporary;
        public Faction faction = Faction.None;
        public BodyData bodyData = new BodyData();
        [HideInInspector] public Transform scaledTransform;
        [HideInInspector] public Rigidbody rb;
        private bool inEditor => Application.isEditor && !Application.isPlaying;
#if UNITY_EDITOR
        public Keplerian keplerian;

        private Vector3 lastTransformPostion;
        private Vector3d lastBodyDataPostion;
        private Vector3 lastScaledTransfromPostion;
        private Quaternion lastTransformRotation;
        private Quaternion lastScaledTransfromRotation;

        private void OnEnable()
        {
            if (scaledTransform && gameObject.activeSelf)
            {
                scaledTransform.gameObject.SetActive(true);
            }
            if (!scaledTransform)
            {
                scaledTransform = new GameObject(gameObject.name).transform;
                scaledTransform.parent = GameObject.Find("Scaled").transform;
                scaledTransform.localScale = Vector3.one;
                scaledTransform.gameObject.layer = 3;
            }
        }

        private void OnDisable()
        {
            if (scaledTransform && !gameObject.activeSelf)
            {
                scaledTransform.gameObject.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (scaledTransform)
            {
                if (inEditor)
                {
                    DestroyImmediate(scaledTransform.gameObject);
                }
                else
                {
                    Destroy(scaledTransform.gameObject);
                }
            }
        }

        private void Update()
        {
            if (keplerian.parentBody != null)
            {
                keplerian.CartesianToKeplerian(bodyData);
            }

            if (!inEditor) { return; }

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
                scaledTransform.gameObject.name = gameObject.name;
            }
        }
#endif

        public void AddForce(Vector3 force, ForceMode forceMode = ForceMode.Acceleration)
        {
            var acceleration = force / (float)bodyData.mass;
            var timeScale = PhysicsManager.timeScale;

            if (this == PhysicsManager.mainBody)
            {
                foreach (var body in PhysicsManager.bodies)
                {
                    if (body == PhysicsManager.mainBody) { continue; }

                    if (body.rb.isKinematic)
                    {
                        body.bodyData.velocity -= (Vector3d)acceleration * Time.fixedDeltaTime * timeScale;
                    }
                    else
                    {
                        body.rb.AddForce(-acceleration, forceMode);
                    }
                }
            }
            else
            {
                if (rb.isKinematic)
                {
                    bodyData.velocity += (Vector3d)acceleration * Time.fixedDeltaTime * timeScale;
                }
                else
                {
                    rb.AddForce(acceleration, forceMode);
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