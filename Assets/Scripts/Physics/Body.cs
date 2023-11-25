using Mirror;
using UnityEngine;

namespace Decel
{
    public enum PhysicsModes { High, Low };
    [ExecuteAlways, RequireComponent(typeof(Rigidbody)), DefaultExecutionOrder(-30)]
    public class Body : NetworkBehaviour
    {
        private enum EditorModes { Transform, Scaled, Data, Keplerian }
        [SerializeField] private EditorModes editorMode;
        public BodyData bodyData;
        public PhysicsModes physicsMode;
        public bool celestialBody;
        public Transform scaledTransform;
        public Rigidbody rb;

        private void OnDrawGizmos()
        {
            if (Application.isPlaying == false)
            {
                if (bodyData.mascons.Length > 0 || bodyData.mascons != null)
                {
                    Gizmos.color = Color.white;
                    foreach (Mascon mascon in bodyData.mascons)
                    {
                        Gizmos.DrawSphere(transform.position + mascon.position, mascon.radius);
                    }
                }
            }
        }

        public override void OnStartLocalPlayer()
        {
            base.OnStartLocalPlayer();
            PhysicsManager.MainBody = NetworkClient.localPlayer.GetComponent<Body>();
        }

        private void Awake()
        {
            if (Application.isPlaying == true)
            {
                rb = GetComponent<Rigidbody>();
                PhysicsMode(PhysicsModes.Low);
            }
        }

        private void OnEnable()
        {
            if (Application.isPlaying == false)
            {
                if (scaledTransform != null && scaledTransform.gameObject.activeSelf == false)
                {
                    scaledTransform.gameObject.SetActive(true);
                }
                bodyData.mass = PhysicsManager.MasconsTotalMass(bodyData);
            }
        }

        private void OnDisable()
        {
            if (Application.isPlaying == false)
            {
                if (scaledTransform != null && scaledTransform.gameObject.activeSelf == true)
                {
                    scaledTransform.gameObject.SetActive(false);
                }
            }
        }

        private void OnDestroy()
        {
            if (Application.isPlaying == false)
            {
                if (scaledTransform != null)
                {
                    DeleteScaled();
                }
            }
        }

        private void Update()
        {
            if (Application.isPlaying == false)
            {
                EditorUpdate();
                if (editorMode == EditorModes.Transform)
                {
                    bodyData.position = (Vector3d)transform.position;
                    if (scaledTransform == null) { return; }
                    scaledTransform.position = transform.position * Constant.SCALE;
                }
                else if (editorMode == EditorModes.Scaled)
                {
                    if (scaledTransform == null) { return; }
                    bodyData.position = (Vector3d)scaledTransform.position / Constant.SCALE;
                    transform.position = scaledTransform.position / Constant.SCALE;
                }
                else if (editorMode == EditorModes.Data)
                {
                    transform.position = (Vector3)bodyData.position;
                    if (scaledTransform == null) { return; }
                    scaledTransform.position = transform.position * Constant.SCALE;
                }
                else if (editorMode == EditorModes.Keplerian)
                {
                }
                //bodyData.Keplerian.CartesianToKeplerian(referenceBody, bodyData.position, bodyData.velocity);
            }
            else
            {
                if (Input.GetKeyDown(KeyCode.Space))
                {
                    PhysicsMode(physicsMode == PhysicsModes.High ? physicsMode = PhysicsModes.Low : PhysicsModes.High);
                }
            }
        }

        private void EditorUpdate()
        {
            if (Application.isPlaying) { return; }

            if (editorMode == EditorModes.Transform)
            {
                bodyData.position = (Vector3d)transform.position;
                if (scaledTransform == null) { return; }
                scaledTransform.position = transform.position * Constant.SCALE;
            }
            else if (editorMode == EditorModes.Scaled)
            {
                if (scaledTransform == null) { return; }
                bodyData.position = (Vector3d)scaledTransform.position / Constant.SCALE;
                transform.position = scaledTransform.position / Constant.SCALE;
            }
            else if (editorMode == EditorModes.Data)
            {
                transform.position = (Vector3)bodyData.position;
                if (scaledTransform == null) { return; }
                scaledTransform.position = transform.position * Constant.SCALE;
            }
            else if (editorMode == EditorModes.Keplerian)
            {
            }
            //bodyData.Keplerian.CartesianToKeplerian(referenceBody, bodyData.position, bodyData.velocity);
        }

        [ContextMenu("Create Scaled")]
        public void CreateScaled()
        {
            DeleteScaled();
            scaledTransform = new GameObject(name).transform;
            scaledTransform.gameObject.SetActive(gameObject.activeSelf);
            scaledTransform.parent = GameObject.Find("ScaledSpace").transform;
            scaledTransform.gameObject.layer = 3;
            scaledTransform.localScale = Vector3.one;
            scaledTransform.localPosition = (Vector3)(bodyData.position * Constant.SCALE);
            scaledTransform.localRotation = transform.localRotation;
        }

        [ContextMenu("Delete Scaled")]
        public void DeleteScaled()
        {
            if (scaledTransform != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(scaledTransform.gameObject);
                }
                else
                {
                    DestroyImmediate(scaledTransform.gameObject);
                }
                scaledTransform = null;
            }
        }

        public void AddForce(Vector3 force, float deltaTime)
        {
            if (physicsMode == PhysicsModes.Low && celestialBody == false)
            {
                Vector3 direction = transform.TransformVector(force).normalized;
                rb.velocity += direction * (force.magnitude / rb.mass * deltaTime);
            }
            else
            {
                Vector3d direction = (Vector3d)transform.TransformVector(force).normalized;
                bodyData.velocity += (direction * (force.magnitude / bodyData.mass * deltaTime));
            }
        }

        public void PhysicsMode(PhysicsModes desiredPhysicsMode)
        {
            if (celestialBody)
            {
                physicsMode = PhysicsModes.High;
                rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
                rb.isKinematic = true;
                return;
            }

            if (desiredPhysicsMode == PhysicsModes.Low)
            {
                physicsMode = PhysicsModes.Low;
                rb.mass = (float)bodyData.mass;
                rb.velocity = (Vector3)bodyData.velocity;
                rb.position = (Vector3)bodyData.position;
                rb.isKinematic = false;
                rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
            }
            else
            {
                physicsMode = PhysicsModes.High;
                bodyData.mass = rb.mass;
                bodyData.velocity = (Vector3d)rb.velocity;
                bodyData.position = (Vector3d)rb.position;
                rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
                rb.isKinematic = true;
            }
        }

        public Vector3d RelitiveVelocity(Body referenceBody, bool realVelocity = false)
        {
            if (realVelocity == true)
            {
                if (referenceBody == null)
                {
                    return bodyData.velocity - OriginManager.VelocityOrigin;
                }
                else
                {
                    return bodyData.velocity - referenceBody.bodyData.velocity - OriginManager.VelocityOrigin;
                }
            }
            else
            {
                if (referenceBody == null)
                {
                    return bodyData.velocity;
                }
                else
                {
                    return bodyData.velocity - referenceBody.bodyData.velocity;
                }
            }
        }
    }
}