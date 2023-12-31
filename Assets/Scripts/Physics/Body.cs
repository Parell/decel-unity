using UnityEngine;

namespace Decel
{
    [ExecuteAlways, RequireComponent(typeof(Rigidbody))]
    public class Body : MonoBehaviour
    {
        public BodyData bodyData = new BodyData();
        public bool celestial;
        [HideInInspector] public Transform scaledTransform;
        [HideInInspector] public new Rigidbody rigidbody;
        private bool inEditor;
        private Vector3 lastTransformPostion;
        private Vector3d lastBodyDataPostion;
        private Vector3 lastScaledTransfromPostion;
        public Vector3 force;
        public bool isKinematic => rigidbody.isKinematic;

        private void OnEnable()
        {
            inEditor = Application.isEditor && !Application.isPlaying ? true : false;
            if (inEditor)
            {
                rigidbody = GetComponent<Rigidbody>();
                if (scaledTransform && !scaledTransform.gameObject.activeSelf)
                {
                    scaledTransform.gameObject.SetActive(true);
                }
            }
            else
            {
                Collision(true);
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
                    scaledTransform.position = transform.position * Constant.SCALE;
                }
                else if (scaledTransform != null && scaledTransform.position != lastScaledTransfromPostion)
                {
                    lastScaledTransfromPostion = scaledTransform.position;
                    bodyData.position = (Vector3d)scaledTransform.position / Constant.SCALE;
                    transform.position = scaledTransform.position / Constant.SCALE;
                }
                else if (bodyData.position != lastBodyDataPostion)
                {
                    lastBodyDataPostion = bodyData.position;
                    transform.position = (Vector3)bodyData.position;
                    if (scaledTransform == null) { return; }
                    scaledTransform.position = transform.position * Constant.SCALE;
                }
            }

            if (Input.GetKeyDown(KeyCode.Space))
            {
                Collision(isKinematic ? !isKinematic : true);
            }
        }

        private void FixedUpdate()
        {
            AddForce(force, PhysicsManager.deltaTime);
        }

        private void OnCollisionEnter(Collision collision)
        {
            ResolveCollision(collision);
        }

        private void OnCollisionStay(Collision collision)
        {
            ResolveCollision(collision);
        }

        private void OnCollisionExit(Collision collision)
        {
            var relitiveVelocity = PhysicsManager.mainBody.isKinematic ? PhysicsManager.mainBody.bodyData.velocity : (Vector3d)PhysicsManager.mainBody.rigidbody.velocity;

            if (relitiveVelocity.magnitude > 0)
            {
                for (int i = 0; i < PhysicsManager.bodies.Count; i++)
                {
                    if (i == PhysicsManager.mainBody.bodyData.index) { continue; }
                    if (PhysicsManager.bodies[i].isKinematic)
                    {
                        PhysicsManager.bodies[i].bodyData.velocity -= relitiveVelocity;
                    }
                    else
                    {
                        PhysicsManager.bodies[i].rigidbody.velocity -= (Vector3)relitiveVelocity;
                    }
                }

                PhysicsManager.mainBody.rigidbody.velocity = Vector3.zero;
                PhysicsManager.mainBody.bodyData.velocity = Vector3d.zero;
            }

            var relitivePosition = PhysicsManager.mainBody.rigidbody.position;

            if (relitivePosition.magnitude > 0)
            {
                for (int i = 0; i < PhysicsManager.bodies.Count; i++)
                {
                    if (i == PhysicsManager.mainBody.bodyData.index) { continue; }

                    PhysicsManager.bodies[i].bodyData.position = (Vector3d)(PhysicsManager.bodies[i].rigidbody.position - relitivePosition);
                    PhysicsManager.bodies[i].rigidbody.MovePosition(PhysicsManager.bodies[i].rigidbody.position - relitivePosition);
                }

                PhysicsManager.mainBody.bodyData.position = Vector3d.zero;
                PhysicsManager.mainBody.rigidbody.MovePosition(Vector3.zero);
            }
        }

        private void ResolveCollision(Collision collision)
        {
            if (this != PhysicsManager.mainBody) { return; }

            for (int i = 0; i < PhysicsManager.bodies.Count; i++)
            {
                if (PhysicsManager.bodies[i].isKinematic)
                {
                    PhysicsManager.bodies[i].bodyData.velocity -= (Vector3d)collision.impulse / bodyData.mass;
                }
                else
                {
                    PhysicsManager.bodies[i].rigidbody.velocity -= collision.impulse / rigidbody.mass;
                }
            }
        }

        public void AddForce(Vector3 force, float deltaTime)
        {
            if (isKinematic || celestial)
            {
                if (this == PhysicsManager.mainBody)
                {
                    bodyData.acceleration += (Vector3d)force / bodyData.mass;
                }
                else
                {
                    var direction = (Vector3d)transform.TransformVector(force).normalized;
                    bodyData.velocity += direction * (force.magnitude / bodyData.mass * deltaTime);
                }
            }
            else
            {
                if (this == PhysicsManager.mainBody)
                {
                    bodyData.acceleration += (Vector3d)force / bodyData.mass;
                }
                else
                {
                    var direction = transform.TransformVector(force).normalized;
                    rigidbody.velocity += direction * (force.magnitude / rigidbody.mass * deltaTime);
                }
            }
        }

        // private void OnCollisionStay(Collision collision)
        // {
        //     if (collision.gameObject.TryGetComponent(out Body body) && body.celestial)
        //     {
        //         // Dosen't take into account an acceleration of rotation
        //         // https://dspace.mit.edu/bitstream/handle/1721.1/60691/16-07-fall-2004/contents/lecture-notes/d12.pdf

        //         var contactPoint = collision.GetContact(0).point;
        //         var relitivePosition = body.bodyData.position - (Vector3d)contactPoint;
        //         var velocity = Vector3d.Cross(relitivePosition, (Vector3d)body.bodyData.angularVelocity);

        //         Ray ray = new Ray((Vector3)bodyData.position, (Vector3)relitivePosition);
        //         RaycastHit hit;
        //         collision.collider.Raycast(ray, out hit, (float)relitivePosition.magnitude);

        //         var surfacePoint = body.bodyData.position - (Vector3d)hit.point;
        //         var surfaceVelocity = Vector3d.Cross(surfacePoint, (Vector3d)body.bodyData.angularVelocity);

        //         //Debug.DrawLine(contactPoint, hit.point, Color.white, 2);
        //         //Debug.Log((surfaceVelocity - velocity).magnitude);

        //         if ((surfaceVelocity - velocity).magnitude < 0.05f && bodyData.angularVelocity.magnitude < 0.1f)
        //         {
        //             bodyData.referenceBody = body;
        //             bodyData.canLand = true;
        //         }
        //     }
        // }

        // private void OnCollisionExit(Collision collision)
        // {
        //     bodyData.canLand = false;
        // }

        public void Collision(bool state)
        {
            if (celestial)
            {
                rigidbody.collisionDetectionMode = CollisionDetectionMode.Discrete;
                rigidbody.isKinematic = true;
                return;
            }

            rigidbody.mass = (float)bodyData.mass;
            if (state)
            {
                rigidbody.angularVelocity = bodyData.angularVelocity;
                rigidbody.velocity = (Vector3)bodyData.velocity;
                rigidbody.position = (Vector3)bodyData.position;

                rigidbody.isKinematic = false;
                rigidbody.collisionDetectionMode = CollisionDetectionMode.Discrete;
            }
            else
            {
                bodyData.angularVelocity = rigidbody.angularVelocity;
                bodyData.velocity = (Vector3d)rigidbody.velocity;
                bodyData.position = (Vector3d)rigidbody.position;

                rigidbody.collisionDetectionMode = CollisionDetectionMode.Discrete;
                rigidbody.isKinematic = true;
            }
        }

        public void CreateScaled()
        {
            DeleteScaled();
            scaledTransform = new GameObject(name).transform;
            scaledTransform.gameObject.SetActive(gameObject.activeSelf);
            scaledTransform.parent = GameObject.Find("Scaled").transform;
            scaledTransform.gameObject.layer = 3;
            scaledTransform.localScale = Vector3.one;
            scaledTransform.localPosition = (Vector3)(bodyData.position * Constant.SCALE);
            scaledTransform.localRotation = transform.localRotation;
        }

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

        // public Vector3d RelitiveVelocity(Body referenceBody, bool realVelocity = false, bool rotatingFrame = false)
        // {
        // if (rotatingFrame)
        // {
        //     return Vector3d.Cross((Vector3d)referenceBody.bodyData.angularVelocity, referenceBody.bodyData.position - bodyData.position);
        // }

        // if (realVelocity == true)
        // {
        //     if (referenceBody == null)
        //     {
        //         return bodyData.velocity - OriginManager.VelocityOrigin;
        //     }
        //     else
        //     {
        //         return bodyData.velocity - referenceBody.bodyData.velocity - OriginManager.VelocityOrigin;
        //     }
        // }
        // else
        // {
        //     if (referenceBody == null)
        //     {
        //         return bodyData.velocity;
        //     }
        //     else
        //     {
        //         return bodyData.velocity - referenceBody.bodyData.velocity;
        //     }
        // }
        //     return default;
        // }
    }
}
