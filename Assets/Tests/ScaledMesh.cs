using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    public class ScaledMesh : MonoBehaviour
    {
        [SerializeField] private bool onStart = true;
        [SerializeField] private MeshFilter[] meshFilters;
        public Mesh scaledMesh;

        private Body body;
        private bool inEditor => Application.isEditor && !Application.isPlaying;

        private void Start()
        {
            body = GetComponent<Body>();
            if (onStart && !inEditor)
            {
                CreateScaledMesh();
            }
        }

        [ContextMenu("Create Scaled Mesh")]
        private void CreateScaledMesh()
        {
            if (meshFilters.Length == 0) { return; }

            int Mesh16BitBufferVertexLimit = 65535;

            int positionInParentHierarchy = transform.GetSiblingIndex();
            Quaternion oldRotation = transform.rotation;
            Vector3 oldPosition = transform.position;
            Vector3 oldScale = transform.localScale;
            Transform parent = transform.parent;

            transform.rotation = Quaternion.identity;
            transform.position = Vector3.zero;
            transform.localScale = Vector3.one * Constant.INVERSE_SCALE;
            transform.parent = null;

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

            var combinedMaterials = uniqueMaterialsList.ToArray();

            Mesh combinedMesh = new Mesh();
            combinedMesh.hideFlags = HideFlags.DontSave;
            combinedMesh.name = "Mesh" + gameObject.GetInstanceID();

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
            var scaledMeshFilter = body.scaledTransform.GetComponent<MeshFilter>();
            var scaledMeshRenderer = body.scaledTransform.GetComponent<MeshRenderer>();

            if (!scaledMeshFilter || !scaledMeshRenderer)
            {
                scaledMeshFilter = body.scaledTransform.gameObject.AddComponent<MeshFilter>();
                scaledMeshRenderer = body.scaledTransform.gameObject.AddComponent<MeshRenderer>();
            }

            scaledMeshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            scaledMeshRenderer.receiveShadows = false;
            scaledMeshRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            scaledMeshRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            scaledMeshRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;


            scaledMesh = combinedMesh;
            scaledMeshFilter.sharedMesh = scaledMesh;
            scaledMeshRenderer.sharedMaterials = combinedMaterials;

            transform.rotation = oldRotation;
            transform.position = oldPosition;
            transform.localScale = oldScale;
            transform.parent = parent;
            transform.SetSiblingIndex(positionInParentHierarchy);
        }
    }
}