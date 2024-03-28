using UnityEngine;

namespace Decel
{
    [ExecuteAlways]
    public class Body : MonoBehaviour
    {
        public BodyData bodyData = new BodyData();
#if UNITY_EDITOR
        [SerializeField] private BodyData.Keplerian keplerian;
#endif
        [HideInInspector] public Transform scaledTransform;
        [HideInInspector] public new Rigidbody rigidbody;
#if UNITY_EDITOR
        private Vector3 lastTransformPostion;
        private Vector3d lastBodyDataPostion;
        private Vector3 lastScaledTransfromPostion;
        private Quaternion lastTransformRotation;
        private Quaternion lastScaledTransfromRotation;
#endif

#if UNITY_EDITOR
        private void OnEnable()
        {
            if (scaledTransform && !scaledTransform.gameObject.activeSelf)
            {
                scaledTransform.gameObject.SetActive(true);
            }
        }
#endif

#if UNITY_EDITOR
        private void OnDisable()
        {
            if (scaledTransform && scaledTransform.gameObject.activeSelf)
            {
                scaledTransform.gameObject.SetActive(false);
            }
        }
#endif

#if UNITY_EDITOR
        private void OnDestroy()
        {
            DeleteScaled();
        }
#endif

#if UNITY_EDITOR
        private void Update()
        {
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

            if (keplerian.parentBody != null)
            {
                keplerian.CartesianToKeplerian(bodyData);
            }
        }
#endif

        public void AddForce(Vector3 force)
        {
            var mainBody = PhysicsManager.mainBody;

            if (this == mainBody)
            {
                var acceleration = force / (float)bodyData.mass;
                acceleration = mainBody.transform.TransformVector(acceleration).normalized * acceleration.magnitude;

                var bodies = PhysicsManager.bodies;
                for (int i = 0; i < bodies.Count; i++) // put in physics manager? / simplify
                {
                    if (bodies[i] == mainBody) { continue; }

                    if (bodies[i].rigidbody.isKinematic)
                    {
                        bodies[i].bodyData.velocity -= (Vector3d)acceleration * Time.fixedDeltaTime;
                    }
                    else
                    {
                        bodies[i].rigidbody.AddForce(-acceleration, ForceMode.Acceleration);
                    }
                }

                bodyData.thrustAcceleration = acceleration;
            }
            else
            {
                var acceleration = force / (float)bodyData.mass;
                acceleration = transform.TransformVector(acceleration).normalized * acceleration.magnitude;

                if (rigidbody.isKinematic)
                {
                    // bodyData.velocity += (Vector3d)acceleration * Time.fixedDeltaTime;
                }
                else
                {
                    rigidbody.AddForce(acceleration, ForceMode.Acceleration);
                }

                bodyData.thrustAcceleration = acceleration;
            }
        }

        public void Collisions(bool state)
        {
            if (bodyData.forceKinematic)
            {
                rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                rigidbody.isKinematic = true;
                return;
            }

            rigidbody.mass = (float)bodyData.mass;
            rigidbody.angularVelocity = bodyData.angularVelocity;
            rigidbody.velocity = (Vector3)bodyData.velocity;
            rigidbody.position = (Vector3)bodyData.position;

            if (state)
            {
                rigidbody.isKinematic = false;
                rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }
            else
            {
                rigidbody.collisionDetectionMode = CollisionDetectionMode.Discrete;
                rigidbody.isKinematic = true;
            }
        }

        public static Bounds FindBounds(Transform bodyTransform)
        {
            Transform parent = bodyTransform;

            Bounds bounds = new Bounds(parent.position, Vector3.zero);
            Renderer[] renderers = parent.GetComponentsInChildren<Renderer>();

            foreach (var renderer in renderers)
            {
                if (renderer.gameObject.activeSelf == false)
                {
                    continue;
                }

                Bounds nextBounds = renderer.bounds;
                Vector3 min = parent.TransformPoint(nextBounds.center - nextBounds.extents);
                Vector3 max = parent.TransformPoint(nextBounds.center + nextBounds.extents);
                bounds.Encapsulate(parent.InverseTransformPoint(min));
                bounds.Encapsulate(parent.InverseTransformPoint(max));
            }

            return bounds;
        }

        [ContextMenu("Create Scaled")]
        public void CreateScaled()
        {
            DeleteScaled();
            scaledTransform = new GameObject(name).transform;
            scaledTransform.gameObject.SetActive(gameObject.activeSelf);
            scaledTransform.parent = GameObject.Find("Scaled").transform;
            scaledTransform.gameObject.layer = 3;
            scaledTransform.localScale = Vector3.one;
            scaledTransform.localPosition = (Vector3)bodyData.position * Constant.INVERSE_SCALE;
            scaledTransform.localRotation = transform.localRotation;
        }

        [ContextMenu("Delete Scaled")]
        public void DeleteScaled()
        {
            if (scaledTransform != null)
            {
                if (Application.isEditor && !Application.isPlaying ? true : false)
                {
                    DestroyImmediate(scaledTransform.gameObject);
                }
                else
                {
                    Destroy(scaledTransform.gameObject);
                }
                scaledTransform = null;
            }
        }
    }
}