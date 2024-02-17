using UnityEngine;

namespace Decel
{
    [ExecuteAlways]
    public class Body : MonoBehaviour
    {
        public BodyData bodyData = new BodyData();
        public bool forceKinematic;
        public bool lowQuality;
        public bool landed;
        // public Vector3 localPosition;
        public Body localBody;
        [SerializeField] private BodyData.Keplerian keplerian;
        [HideInInspector] public Transform scaledTransform;
        [HideInInspector] public new Rigidbody rigidbody;
        private Vector3d previousVelocity;

        private bool inEditor;
        private Vector3 lastTransformPostion;
        private Vector3d lastBodyDataPostion;
        private Vector3 lastScaledTransfromPostion;

        private Vector3d collisionAcceleration;

        private void OnEnable()
        {
            inEditor = Application.isEditor && !Application.isPlaying ? true : false;
            if (inEditor)
            {
                if (scaledTransform && !scaledTransform.gameObject.activeSelf)
                {
                    scaledTransform.gameObject.SetActive(true);
                }
            }
        }

        private void OnDisable()
        {
            if (inEditor)
            {
                if (scaledTransform && scaledTransform.gameObject.activeSelf)
                {
                    scaledTransform.gameObject.SetActive(false);
                }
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
            inEditor = Application.isEditor && !Application.isPlaying ? true : false;
            if (inEditor)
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

                if (localBody)
                {
                    keplerian.CartesianToKeplerian(bodyData, localBody.bodyData);
                }
            }
        }

        private void FixedUpdate()
        {
            bodyData.measureAcceleration = collisionAcceleration / Time.fixedDeltaTime;
        }

        private void OnCollisionEnter(Collision collision)
        {
            ResolveCollision(collision.impulse);
        }

        private void OnCollisionStay(Collision collision)
        {
            ResolveCollision(collision.impulse, true, true);

            if (collision.gameObject.TryGetComponent(out Body body) && body.forceKinematic)
            {
                landed = true;
                // localBody = body;
                // localPosition = localBody.transform.InverseTransformPoint(transform.position);
            }
        }

        private void OnCollisionExit(Collision collision)
        {
            ResolveCollision(collision.impulse, true, true);

            if (!rigidbody.isKinematic)
            {
                landed = false;
                // localPosition = Vector3.zero;
            }
        }

        private void ResolveCollision(Vector3 impulse, bool velocityShift = false, bool positionShift = false)
        {
            if (this != PhysicsManager.mainBody) { return; }

            for (int i = 0; i < PhysicsManager.bodies.Count; i++)
            {
                collisionAcceleration = -(Vector3d)impulse / bodyData.mass;
                PhysicsManager.bodies[i].collisionAcceleration = -(Vector3d)impulse / PhysicsManager.bodyData[i].mass;

                if (PhysicsManager.bodies[i].rigidbody.isKinematic)
                {
                    PhysicsManager.bodyData[i].velocity += collisionAcceleration;
                }
                else
                {
                    PhysicsManager.bodies[i].rigidbody.AddForce((Vector3)collisionAcceleration, ForceMode.VelocityChange);
                }
            }

            if (velocityShift)
            {
                PhysicsManager.Instance.FloatingVelocity();
            }

            if (positionShift)
            {
                PhysicsManager.Instance.FloatingPosition();
            }
        }

        public void AddForce(Vector3 force)
        {
            if (this == PhysicsManager.mainBody)
            {
                var acceleration = -force / (float)bodyData.mass * Time.fixedDeltaTime;
                var finalAcceleration = PhysicsManager.mainBody.transform.TransformVector(acceleration).normalized * acceleration.magnitude;
                for (int i = 0; i < PhysicsManager.bodies.Count; i++)
                {
                    if (PhysicsManager.bodies[i] == PhysicsManager.mainBody) { continue; }

                    if (PhysicsManager.bodies[i].rigidbody.isKinematic)
                    {
                        PhysicsManager.bodyData[i].velocity += (Vector3d)finalAcceleration;
                    }
                    else
                    {
                        PhysicsManager.bodies[i].rigidbody.AddForce(finalAcceleration, ForceMode.VelocityChange);
                    }
                }
            }
            else
            {
                var finalForce = transform.TransformVector(force).normalized * force.magnitude;
                rigidbody.AddForce(finalForce, ForceMode.Force);
            }
        }

        public void Collision(bool state)
        {
            if (forceKinematic)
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

        public Vector3d RelitiveVelocity(BodyData otherBodyData)
        {
            return bodyData.velocity - otherBodyData.velocity;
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
                if (inEditor)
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