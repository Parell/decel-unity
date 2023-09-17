using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    [ExecuteAlways, RequireComponent(typeof(Rigidbody))]
    public class Body : MonoBehaviour
    {
        private enum EditModes { Transform, ScaledTransform, Data }
        [SerializeField] private EditModes editMode;
        public BodyData bodyData;
        public Body bodyFrame;
        public bool lowPhysics;
        public bool celestialBody;
        public bool createScaledMesh = true;
        public Transform scaledTransform;
        [HideInInspector] public Rigidbody _rigidbody;

        private void OnDrawGizmos()
        {
            if (bodyData.masconData == null) { return; }
            foreach (MasconData masconData in bodyData.masconData)
            {
                Gizmos.color = Color.white;
                Gizmos.DrawSphere(masconData.position + transform.position, (float)masconData.radius);
            }
        }

        private void OnEnable()
        {
            if (Application.isPlaying == false && bodyData == null)
            {
                bodyData = new BodyData(0, 1, Vector3d.zero, Vector3d.zero, new MasconData[0]);
            }

            if (Application.isPlaying == false && scaledTransform != null)
            {
                scaledTransform.gameObject.SetActive(true);
            }
            _rigidbody = GetComponent<Rigidbody>();
            CalculateMasconMass();
        }

        private void OnDisable()
        {
            if (Application.isPlaying == false && scaledTransform != null)
            {
                scaledTransform.gameObject.SetActive(false);
            }
        }

#if UNITY_EDITOR
        private void Update()
        {
            if (Application.isPlaying == false)
            {
                bodyData.GetKeplerian(bodyFrame);

                if (editMode == EditModes.Transform)
                {
                    bodyData.position = (Vector3d)transform.position;
                    if (scaledTransform == null) { return; }
                    scaledTransform.position = transform.position * Constant.SCALE;
                }
                else if (editMode == EditModes.ScaledTransform)
                {
                    if (scaledTransform == null) { return; }
                    bodyData.position = (Vector3d)scaledTransform.position / Constant.SCALE;
                    transform.position = scaledTransform.position / Constant.SCALE;
                }
                else if (editMode == EditModes.Data)
                {
                    transform.position = (Vector3)bodyData.position;
                    if (scaledTransform == null) { return; }
                    scaledTransform.position = transform.position * Constant.SCALE;
                }
            }
        }
#endif

        private void FixedUpdate()
        {
            if (lowPhysics == true)
            {
                _rigidbody.AddForce((Vector3)bodyData.acceleration, ForceMode.Acceleration);

                bodyData.velocity = (Vector3d)_rigidbody.velocity;
                bodyData.position = (Vector3d)_rigidbody.position;
            }
            else
            {
                _rigidbody.MovePosition((Vector3)bodyData.position);
            }

            if (scaledTransform != null)
            {
                Vector3 scaledPosition = (Vector3)((((Vector3d)_rigidbody.position + OriginManager.LocalOrigin) * Constant.SCALE) - OriginManager.ScaledOrigin);
                scaledTransform.transform.SetPositionAndRotation(scaledPosition, transform.rotation);
            }
        }

        public void AddForce(Vector3 force, float deltaTime)
        {
            if (lowPhysics == true)
            {
                Vector3 direction = transform.TransformVector(force).normalized;
                _rigidbody.velocity += direction * (force.magnitude / (float)bodyData.mass * deltaTime);
            }
            else
            {
                Vector3d direction = (Vector3d)transform.TransformVector(force).normalized;
                bodyData.velocity += direction * (force.magnitude / bodyData.mass * deltaTime);
            }
        }

        [ContextMenu("Create Scaled")]
        public void CreateScaled()
        {
            DeleteScaled();

            scaledTransform = new GameObject(name).transform;
            scaledTransform.parent = GameObject.Find("Scaled").transform;
            scaledTransform.gameObject.layer = 3;
            scaledTransform.localScale = Vector3.one;
            scaledTransform.localPosition = (Vector3)(bodyData.position * Constant.SCALE);
            scaledTransform.localRotation = transform.localRotation;
            //scaledTransform.gameObject.AddComponent<LineRenderer>()/*.sharedMaterial = */;

            if (createScaledMesh == true)
            {
                CreateScaledMesh();
            }
        }

        [ContextMenu("Delete Scaled")]
        private void DeleteScaled()
        {
            if (scaledTransform != null)
            {
                DestroyImmediate(scaledTransform.gameObject);
                scaledTransform = null;
            }
        }

        public void LowPhysics(bool state)
        {
            if (celestialBody == true)
            {
                lowPhysics = false;
                _rigidbody.collisionDetectionMode = CollisionDetectionMode.Discrete;
                _rigidbody.isKinematic = true;
                return;
            }

            if (state == true)
            {
                lowPhysics = true;
                _rigidbody.mass = (float)bodyData.mass;

                _rigidbody.velocity = (Vector3)bodyData.velocity;
                _rigidbody.position = (Vector3)bodyData.position;

                _rigidbody.isKinematic = false;
                _rigidbody.collisionDetectionMode = CollisionDetectionMode.Discrete;
            }
            else
            {
                lowPhysics = false;
                bodyData.mass = _rigidbody.mass;

                bodyData.velocity = (Vector3d)_rigidbody.velocity;
                bodyData.position = (Vector3d)_rigidbody.position;

                _rigidbody.collisionDetectionMode = CollisionDetectionMode.Discrete;
                _rigidbody.isKinematic = true;
            }
        }

        public void CalculateMasconMass()
        {
            if (bodyData.masconData.Length > 0)
            {
                bodyData.mass = 0;
                for (int i = 0; i < bodyData.masconData.Length; i++)
                {
                    bodyData.masconData[i].volume = 4d / 3d * Mathd.PI * Mathd.Pow(bodyData.masconData[i].radius, 3);
                    bodyData.mass += bodyData.masconData[i].density * bodyData.masconData[i].volume;
                }
            }
        }

        public void CalculateMass(float surfaceGravity, float radius)
        {
            bodyData.mass = surfaceGravity * (radius * radius) / Constant.G;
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

        public static Bounds FindBounds(Transform bodyTransform)
        {
            Transform parent = bodyTransform.Find("Visuals");

            Bounds bounds = new Bounds(parent.position, Vector3.zero);
            Renderer[] renderers = parent.GetComponentsInChildren<Renderer>();

            foreach (Renderer renderer in renderers)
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

        public Vector3d GetRelitiveVelocity(Body referenceBody, bool originRelitive = false)
        {
            if (originRelitive == true)
            {
                if (referenceBody == null)
                {
                    return bodyData.velocity - OriginManager.Velocity;
                }
                return bodyData.velocity - referenceBody.bodyData.velocity - OriginManager.Velocity;
            }
            else
            {
                if (referenceBody == null)
                {
                    return bodyData.velocity;
                }
                return bodyData.velocity - referenceBody.bodyData.velocity;
            }
        }

        public static Body GetClosestBody(Body currentBody)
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

        public static double GetRaycastDistance(Body currentBody, Body closestBody)
        {
            Vector3 currentPosition = (Vector3)currentBody.bodyData.position;
            Ray ray = new Ray(currentPosition, (Vector3)closestBody.bodyData.position - currentPosition);
            RaycastHit hit;

            if (closestBody.GetComponentInChildren<Collider>().Raycast(ray, out hit, Mathf.Infinity))
            {
                return (double)hit.distance;
            }
            return Mathd.Infinity;
        }

        private void OnDestroy()
        {
            if (Application.isPlaying == false && scaledTransform != null)
            {
                DestroyImmediate(scaledTransform.gameObject);
            }
        }
    }
}
