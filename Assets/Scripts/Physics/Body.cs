using UnityEngine;

namespace Decel
{
    [RequireComponent(typeof(Rigidbody)), ExecuteAlways]
    public class Body : MonoBehaviour
    {
        public BodyData bodyData = new BodyData();
        public bool celestial;
        public bool landed;
        // public Vector3 localPosition;
        // public Body localBody;
        // [SerializeField] private BodyData.Keplerian keplerian;
        [HideInInspector] public Transform scaledTransform;
        [HideInInspector] public new Rigidbody rigidbody;

        private bool inEditor;
        private Vector3 lastTransformPostion;
        private Vector3d lastBodyDataPostion;
        private Vector3 lastScaledTransfromPostion;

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
                if (scaledTransform)
                {
                    DeleteScaled();
                }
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
                }
                else if (bodyData.position != lastBodyDataPostion)
                {
                    lastBodyDataPostion = bodyData.position;
                    transform.position = (Vector3)bodyData.position;
                    if (scaledTransform == null) { return; }
                    scaledTransform.position = transform.position * Constant.INVERSE_SCALE;
                }

                // if (localBody)
                // {
                //     keplerian.CartesianToKeplerian(bodyData, localBody.bodyData);
                // }
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            ResolveCollision(collision.impulse);
        }

        private void OnCollisionStay(Collision collision)
        {
            ResolveCollision(collision.impulse, true, true);

            // if (collision.gameObject.TryGetComponent(out Body body) && body.celestial)
            // {
            //     bodyData.landed = true;
            //     bodyData.parentBody = body;
            //     bodyData.coordinates = parentBody.transform.InverseTransformPoint(transform.position);
            //   working position saving parentBody.transform.TransformPoint(coordinates);
            // }
        }

        private void OnCollisionExit(Collision collision)
        {
            ResolveCollision(collision.impulse, true, true);
        }

        private void ResolveCollision(Vector3 impulse, bool velocityShift = false, bool positionShift = false)
        {
            if (this != PhysicsManager.mainBody) { return; }

            for (int i = 0; i < PhysicsManager.bodies.Count; i++)
            {
                var acceleration = -(Vector3d)impulse / bodyData.mass;
                Debug.Log(acceleration.magnitude);

                if (PhysicsManager.bodies[i].rigidbody.isKinematic)
                {
                    PhysicsManager.bodyData[i].velocity += acceleration;
                }
                else
                {
                    PhysicsManager.bodies[i].rigidbody.AddForce((Vector3)acceleration, ForceMode.VelocityChange);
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
            /* 100m/s^2 acceleration on interaction with surface, seems correct but still something wrong with 
            collisons with kinimatics*/

            if (this == PhysicsManager.mainBody)
            {
                for (int i = 0; i < PhysicsManager.bodies.Count; i++)
                {
                    if (PhysicsManager.bodies[i] == PhysicsManager.mainBody) { continue; }

                    var acceleration = (Vector3d)PhysicsManager.mainBody.transform.TransformVector((Vector3)(-(Vector3d)force / bodyData.mass * Time.fixedDeltaTime)).normalized * (-(Vector3d)force / bodyData.mass * Time.fixedDeltaTime).magnitude;

                    if (PhysicsManager.bodies[i].rigidbody.isKinematic)
                    {
                        PhysicsManager.bodyData[i].velocity += acceleration;
                    }
                    else
                    {
                        PhysicsManager.bodies[i].rigidbody.AddForce((Vector3)acceleration, ForceMode.VelocityChange);
                    }
                }
            }
            else
            {
                rigidbody.AddForce(force, ForceMode.Force);
            }
        }

        public void Collision(bool state)
        {
            if (celestial)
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