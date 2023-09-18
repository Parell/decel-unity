using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    [ExecuteAlways, DefaultExecutionOrder(0), RequireComponent(typeof(Rigidbody))]
    public class Body : MonoBehaviour
    {
        public enum PhysicsModes { High, Low }
#if UNITY_EDITOR
        private enum EditorModes { Transform, ScaledTransform, Cartesian, Keplerian }
        [SerializeField] private EditorModes _editorMode;
#endif
        public BodyData bodyData;
        public Body referenceBody;
        public bool celestialBody;
        public bool createScaledMesh;
        public PhysicsModes physicsMode;
        [HideInInspector] public new Rigidbody rigidbody;
        public Transform scaledTransform;

        public void Initalize()
        {
        }

        private void FixedUpdate()
        {
            if (physicsMode == PhysicsModes.Low)
            {
                rigidbody.AddForce((Vector3)bodyData.acceleration, ForceMode.Acceleration);
                bodyData.velocity = (Vector3d)rigidbody.velocity;
                bodyData.position = (Vector3d)rigidbody.position;
            }
            else
            {
                rigidbody.MovePosition((Vector3)bodyData.position);
            }

            if (scaledTransform != null)
            {
                Vector3 newPosition = (rigidbody.position + (Vector3)OriginManager.LocalOrigin) * Constant.SCALE - (Vector3)OriginManager.ScaledOrigin;
                scaledTransform.SetPositionAndRotation(newPosition, rigidbody.rotation);
            }
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (Application.isPlaying) { return; }
            if (bodyData.mascons.Length <= 0 || bodyData.mascons == null) { return; }
            foreach (Mascon mascon in bodyData.mascons)
            {
                Gizmos.color = Color.white;
                Gizmos.DrawSphere(mascon.position + transform.position, (float)mascon.radius);
            }
        }

        private void OnEnable()
        {
            if (Application.isPlaying) { return; }
            if (bodyData == null)
            {
                bodyData = new BodyData(index: 0, mass: 1, position: default, velocity: default, noGravity: false, mascons: new Mascon[0]);
            }

            rigidbody = GetComponent<Rigidbody>();
            bodyData.mass = MasconsTotalMass(bodyData);

            if (scaledTransform == null) { return; }
            scaledTransform.gameObject.SetActive(true);
        }

        private void OnDisable()
        {
            if (Application.isPlaying) { return; }
            if (scaledTransform == null) { return; }
            scaledTransform.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (Application.isPlaying) { return; }
            if (scaledTransform == null) { return; }
            DeleteScaled();
        }

        private void Update()
        {
            if (Application.isPlaying) { return; }
            if (_editorMode == EditorModes.Transform)
            {
                bodyData.position = (Vector3d)transform.position;
                if (scaledTransform == null) { return; }
                scaledTransform.position = transform.position * Constant.SCALE;
            }
            else if (_editorMode == EditorModes.ScaledTransform)
            {
                if (scaledTransform == null) { return; }
                bodyData.position = (Vector3d)scaledTransform.position / Constant.SCALE;
                transform.position = scaledTransform.position / Constant.SCALE;
            }
            else if (_editorMode == EditorModes.Cartesian)
            {
                transform.position = (Vector3)bodyData.position;
                if (scaledTransform == null) { return; }
                scaledTransform.position = transform.position * Constant.SCALE;
            }
            else if (_editorMode == EditorModes.Keplerian)
            {
            }
            bodyData.Keplerian.CartesianToKeplerian(referenceBody, bodyData.position, bodyData.velocity);
        }
#endif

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

            if (createScaledMesh)
            {
                CreateScaledMesh();
            }
        }

        [ContextMenu("Delete Scaled")]
        public void DeleteScaled()
        {
            if (scaledTransform == null) { return; }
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

        public void CreateScaledMesh()
        {
            int Mesh16BitBufferVertexLimit = 65535;

            Transform visualsParent = transform.Find("Visuals");

            if (visualsParent == null)
            {
                Debug.Log("No visuals parent found");
                return;
            }
            else
            {
                scaledTransform.gameObject.AddComponent<MeshFilter>();
                scaledTransform.gameObject.AddComponent<MeshRenderer>();

                int positionInParentHierarchy = visualsParent.GetSiblingIndex();
                Quaternion oldRotation = visualsParent.rotation;
                Vector3 oldPosition = visualsParent.position;
                Vector3 oldScale = visualsParent.localScale;
                Transform parent = visualsParent.parent;

                visualsParent.rotation = Quaternion.identity;
                visualsParent.position = Vector3.zero;
                visualsParent.localScale = Vector3.one;
                visualsParent.parent = null;

                MeshFilter[] meshFilters = visualsParent.GetComponentsInChildren<MeshFilter>(false);
                MeshRenderer[] meshRenderers = new MeshRenderer[meshFilters.Length];

                List<Material> uniqueMaterialsList = new List<Material>();
                for (int i = 0; i < meshFilters.Length; i++)
                {
                    meshRenderers[i] = meshFilters[i].GetComponent<MeshRenderer>();
                    if (meshRenderers[i] != null)
                    {
                        Material[] materials = meshRenderers[i].sharedMaterials;
                        for (int j = 0; j < materials.Length; j++)
                        {
                            if (!uniqueMaterialsList.Contains(materials[j]))
                            {
                                uniqueMaterialsList.Add(materials[j]);
                            }
                        }
                    }
                }

                List<CombineInstance> finalMeshCombineInstancesList = new List<CombineInstance>();

                long verticesLength = 0;

                for (int i = 0; i < uniqueMaterialsList.Count; i++)
                {
                    List<CombineInstance> submeshCombineInstancesList = new List<CombineInstance>();

                    for (int j = 0; j < meshFilters.Length; j++)
                    {
                        if (meshRenderers[j] != null)
                        {
                            Material[] submeshMaterials = meshRenderers[j].sharedMaterials;

                            for (int k = 0; k < submeshMaterials.Length; k++)
                            {
                                if (uniqueMaterialsList[i] == submeshMaterials[k])
                                {
                                    CombineInstance combineInstance = new CombineInstance();
                                    combineInstance.subMeshIndex = k;
                                    combineInstance.mesh = meshFilters[j].sharedMesh;
                                    combineInstance.transform = meshFilters[j].transform.localToWorldMatrix;
                                    submeshCombineInstancesList.Add(combineInstance);
                                    verticesLength += combineInstance.mesh.vertices.Length;
                                }
                            }
                        }
                    }

                    Mesh submesh = new Mesh();

                    if (verticesLength > Mesh16BitBufferVertexLimit)
                    {
                        submesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                    }

                    submesh.CombineMeshes(submeshCombineInstancesList.ToArray(), true);

                    CombineInstance finalCombineInstance = new CombineInstance();
                    finalCombineInstance.subMeshIndex = 0;
                    finalCombineInstance.mesh = submesh;
                    finalCombineInstance.transform = Matrix4x4.identity;
                    finalMeshCombineInstancesList.Add(finalCombineInstance);
                }

                scaledTransform.GetComponent<MeshRenderer>().sharedMaterials = uniqueMaterialsList.ToArray();

                Mesh combinedMesh = new Mesh();
                combinedMesh.name = "Mesh_" + gameObject.GetInstanceID();

                if (verticesLength > Mesh16BitBufferVertexLimit)
                {
                    combinedMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                }

                combinedMesh.CombineMeshes(finalMeshCombineInstancesList.ToArray(), false);
#if UNITY_EDITOR
                UnityEditor.UnwrapParam unwrapParam = new UnityEditor.UnwrapParam();
                UnityEditor.UnwrapParam.SetDefaults(out unwrapParam);
                UnityEditor.Unwrapping.GenerateSecondaryUVSet(combinedMesh, unwrapParam);
#endif
                scaledTransform.GetComponent<MeshFilter>().sharedMesh = combinedMesh;

                visualsParent.rotation = oldRotation;
                visualsParent.position = oldPosition;
                visualsParent.localScale = oldScale;
                visualsParent.parent = parent;
                visualsParent.SetSiblingIndex(positionInParentHierarchy);

                scaledTransform.localScale = visualsParent.localScale * Constant.SCALE;
            }
        }

        public void PhysicsMode(PhysicsModes desiredPhysicsMode)
        {
            if (celestialBody)
            {
                physicsMode = PhysicsModes.High;
                rigidbody.collisionDetectionMode = CollisionDetectionMode.Discrete;
                rigidbody.isKinematic = true;
                return;
            }

            if (desiredPhysicsMode == PhysicsModes.Low)
            {
                physicsMode = PhysicsModes.Low;
                rigidbody.mass = (float)bodyData.mass;
                rigidbody.velocity = (Vector3)bodyData.velocity;
                rigidbody.position = (Vector3)bodyData.position;
                rigidbody.isKinematic = false;
                rigidbody.collisionDetectionMode = CollisionDetectionMode.Discrete;
            }
            else
            {
                physicsMode = PhysicsModes.High;
                bodyData.mass = rigidbody.mass;
                bodyData.velocity = (Vector3d)rigidbody.velocity;
                bodyData.position = (Vector3d)rigidbody.position;
                rigidbody.collisionDetectionMode = CollisionDetectionMode.Discrete;
                rigidbody.isKinematic = true;
            }
        }

        public void AddForce(Vector3 force, float deltaTime)
        {
            if (physicsMode == PhysicsModes.Low)
            {
                Vector3 direction = transform.TransformVector(force).normalized;
                rigidbody.velocity += direction * (force.magnitude / (float)bodyData.mass * deltaTime);
            }
            else
            {
                Vector3d direction = (Vector3d)transform.TransformVector(force).normalized;
                bodyData.velocity += direction * (force.magnitude / bodyData.mass * deltaTime);
            }
        }

        public static double MasconsTotalMass(BodyData bodyData)
        {
            if (bodyData.mascons.Length == 0) { return bodyData.mass; }
            double mass = 0;
            for (int i = 0; i < bodyData.mascons.Length; i++)
            {
                bodyData.mascons[i].volume = 4d / 3d * Mathd.PI * Mathd.Pow(bodyData.mascons[i].radius, 3);
                mass += bodyData.mascons[i].density * bodyData.mascons[i].volume;
            }
            return mass;
        }

        public Vector3d RelitiveVelocity(Body referenceBody, bool trueVelocity = false)
        {
            if (trueVelocity == true)
            {
                if (referenceBody == null) { return bodyData.velocity - OriginManager.Velocity; }
                return bodyData.velocity - referenceBody.bodyData.velocity - OriginManager.Velocity;
            }
            else
            {
                if (referenceBody == null) { return bodyData.velocity; }
                return bodyData.velocity - referenceBody.bodyData.velocity;
            }
        }

        public static double MassOfSphere(float surfaceGravity, float radius)
        {
            return surfaceGravity * (radius * radius) / Constant.G;
        }

        public static Bounds LocalBounds(Transform transform)
        {
            Transform parent = transform.Find("Visuals");
            Bounds bounds = new Bounds(parent.position, Vector3.zero);
            Renderer[] renderers = parent.GetComponentsInChildren<Renderer>();
            foreach (Renderer renderer in renderers)
            {
                if (renderer.gameObject.activeSelf == false) { continue; }
                Bounds nextBounds = renderer.bounds;
                Vector3 min = parent.TransformPoint(nextBounds.center - nextBounds.extents);
                Vector3 max = parent.TransformPoint(nextBounds.center + nextBounds.extents);
                bounds.Encapsulate(parent.InverseTransformPoint(min));
                bounds.Encapsulate(parent.InverseTransformPoint(max));
            }
            return bounds;
        }

        public static Body ClosestBody(Body currentBody)
        {
            Body bestTarget = null;
            double closestDistanceSqr = Mathf.Infinity;
            foreach (Body body in PhysicsManager.Bodies)
            {
                if (currentBody == body) { continue; }
                Vector3d currentPosition = currentBody.bodyData.position;
                Vector3d directionToTarget = body.bodyData.position - currentPosition;
                double sqrToTarget = directionToTarget.sqrMagnitude;
                if (sqrToTarget < closestDistanceSqr)
                {
                    closestDistanceSqr = sqrToTarget;
                    bestTarget = body;
                }
            }
            return bestTarget;
        }

        public static double RaycastDistance(Body currentBody, Body closestBody)
        {
            if (closestBody == null) { return Mathd.Infinity; }
            Vector3 currentPosition = (Vector3)currentBody.bodyData.position;
            Ray ray = new Ray(currentPosition, (Vector3)closestBody.bodyData.position - currentPosition);
            RaycastHit hit;
            if (closestBody.GetComponentInChildren<Collider>().Raycast(ray, out hit, Mathf.Infinity))
            {
                return (double)hit.distance;
            }
            return Mathd.Infinity;
        }
    }
}
