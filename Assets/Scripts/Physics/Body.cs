using UnityEngine;

namespace Decel
{
    [ExecuteInEditMode, RequireComponent(typeof(Rigidbody))]
    public class Body : MonoBehaviour
    {
        public BodyData bodyData = new BodyData();
        [HideInInspector] public Transform scaledTransform;
        [HideInInspector] public new Rigidbody rigidbody;
        public bool inAtmosphere;
        public Keplerian keplerian;
        public LineRenderer lineRenderer;

#if UNITY_EDITOR
        private bool inEditor => Application.isEditor && !Application.isPlaying;
        private Vector3 lastTransformPostion;
        private Vector3d lastBodyDataPostion;
        private Vector3 lastScaledTransfromPostion;
        private Quaternion lastTransformRotation;
        private Quaternion lastScaledTransfromRotation;

        private void OnEnable()
        {
            if (inEditor && scaledTransform && !scaledTransform.gameObject.activeSelf)
            {
                scaledTransform.gameObject.SetActive(true);
            }
        }

        private void OnDisable()
        {
            if (inEditor && scaledTransform && scaledTransform.gameObject.activeSelf)
            {
                scaledTransform.gameObject.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (inEditor)
            {
                DeleteScaled();
            }
        }

        private void Update()
        {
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

            if (keplerian.parentBody != null)
            {
                keplerian = Keplerian.CartesianToKeplerian(bodyData, keplerian.parentBody.bodyData);
            }
        }
#endif

        public void AddForce(Vector3 force)
        {
            var acceleration = force / (float)bodyData.mass;
            var timeScale = PhysicsManager.timeScale;

            if (this == PhysicsManager.mainBody)
            {
                foreach (var body in PhysicsManager.bodies)
                {
                    if (body == PhysicsManager.mainBody) { continue; }

                    if (body.rigidbody.isKinematic)
                    {
                        body.bodyData.velocity -= (Vector3d)acceleration * Time.fixedDeltaTime * timeScale;
                    }
                    else
                    {
                        body.rigidbody.AddForce(-acceleration, ForceMode.Acceleration);
                    }
                }
            }
            else
            {
                if (rigidbody.isKinematic)
                {
                    bodyData.velocity += (Vector3d)acceleration * Time.fixedDeltaTime * timeScale;
                }
                else
                {
                    rigidbody.AddForce(acceleration, ForceMode.Acceleration);
                }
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
                rigidbody.detectCollisions = true;
            }
            else
            {
                rigidbody.collisionDetectionMode = CollisionDetectionMode.Discrete;
                rigidbody.isKinematic = true;
                rigidbody.detectCollisions = false;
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