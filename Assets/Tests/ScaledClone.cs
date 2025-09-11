using UnityEngine;

namespace Decel
{
    public class ScaledClone : MonoBehaviour
    {
        // scaled mesh update has to be called from script, so when the fragments break it loots for the scaled clone and when thrusters change it does the same.


        // if there is meshes that are active then make a scaled mesh out of them, must be active.

        [SerializeField] private bool onStart;
        // On collision, find the closest node to hit point by searching the tree of nodes, find how much damage the body does to the nodes health by m*v, stress on a node decided by hp/weight, 
        // weight is calculated by finding the local acceleration of the closest sample point (top, mid, bottom) (gravity + thrust + centripetal) * mass, the hp/weight ratio threshold per node type (steal, aluminum, stone), if threshold is exceeded take damage every few frames till part breaks, 
        // if hp = 0 then break all node connections, on the large mesh remove that nodes mesh and rejoin mesh, make a new game object with the removed node mesh that broke off and do a frame of collision resolution.
        // Structures are 1000's of nodes/mesh blocks, find node connections by scaling up the boxes and checking box intercection and returning node boxes and node that it intercects.
        // collision damage based on the closest node 

        // [System.Serializable]
        // public class VisualData
        // {
        //     public string name;
        //     public bool updateActive;
        //     public Transform[] intactMeshes;
        //     public Transform[] fracturedMeshes;
        // }

        // [SerializeField] private VisualData[] visualData;

        // [ContextMenu("Create Scaled Visual")]
        // public void CreateScaledVisual()
        // {
        //     var meshFilters = visualsTransform.GetComponentsInChildren<MeshFilter>(false);
        //     if (meshFilters.Length == 0) { return; }
        //     if (!scaledTransform)
        //     {
        //         scaledTransform = new GameObject(name).transform;
        //         scaledTransform.gameObject.SetActive(gameObject.activeSelf);
        //         scaledTransform.parent = GameObject.Find("Scaled").transform;
        //         scaledTransform.gameObject.layer = 3;
        //         scaledTransform.localScale = Vector3.one;
        //         scaledTransform.localPosition = (Vector3)bodyData.position * Constant.INVERSE_SCALE;
        //         scaledTransform.localRotation = transform.localRotation;
        //     }
        //     CreateScaledMesh(meshFilters);
        //     var scaledGameObject = scaledTransform.gameObject;
        //     var scaledMeshFilter = scaledGameObject.GetComponent<MeshFilter>();
        //     var scaledMeshRenderer = scaledGameObject.GetComponent<MeshRenderer>();
        //     if (!scaledMeshFilter && !scaledMeshRenderer)
        //     {
        //         scaledMeshFilter = scaledGameObject.AddComponent<MeshFilter>();
        //         scaledMeshRenderer = scaledGameObject.AddComponent<MeshRenderer>();

        //         scaledMeshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        //         scaledMeshRenderer.receiveShadows = false;
        //         scaledMeshRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        //         scaledMeshRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        //         scaledMeshRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        //     }

        //     scaledMeshFilter.sharedMesh = scaledMesh;
        //     scaledMeshRenderer.sharedMaterials = scaledMaterials;
        // }

        // private void OnDestroy()
        // {
        //     if (inEditor)
        //     {
        //         DestroyImmediate(scaledMesh);
        //         if (scaledTransform)
        //         {
        //             DestroyImmediate(scaledTransform.GetComponent<MeshRenderer>().sharedMaterial);
        //             DestroyImmediate(scaledTransform.gameObject);
        //         }
        //     }
        //     else
        //     {
        //         Destroy(scaledMesh);
        //         if (scaledTransform)
        //         {
        //             Destroy(scaledTransform.GetComponent<MeshRenderer>().sharedMaterial);
        //             Destroy(scaledTransform.gameObject);
        //         }
        //     }

        //     scaledMesh = null;
        //     scaledTransform = null;
        // }

        //         private void CreateScaledMesh(MeshFilter[] meshFilters)
        //         {
        //             for (int i = 0; i < scaledMaterials.Length; i++)
        //             {
        //                 if (inEditor)
        //                 {
        //                     DestroyImmediate(scaledMaterials[i]);
        //                 }
        //                 else
        //                 {
        //                     Destroy(scaledMaterials[i]);
        //                 }
        //             }

        //             int Mesh16BitBufferVertexLimit = 65535;

        //             int positionInParentHierarchy = visualsTransform.GetSiblingIndex();
        //             Quaternion oldRotation = visualsTransform.rotation;
        //             Vector3 oldPosition = visualsTransform.position;
        //             Vector3 oldScale = visualsTransform.localScale;
        //             Transform parent = visualsTransform.parent;

        //             visualsTransform.rotation = Quaternion.identity;
        //             visualsTransform.position = Vector3.zero;
        //             visualsTransform.localScale = Vector3.one * Constant.INVERSE_SCALE;
        //             visualsTransform.parent = null;

        //             MeshRenderer[] meshRenderers = new MeshRenderer[meshFilters.Length];

        //             List<Material> uniqueMaterialsList = new List<Material>();
        //             for (int i = 0; i < meshFilters.Length; i++)
        //             {
        //                 meshRenderers[i] = meshFilters[i].GetComponent<MeshRenderer>();
        //                 if (meshRenderers[i] != null)
        //                 {
        //                     Material[] materials = meshRenderers[i].sharedMaterials;
        //                     for (int j = 0; j < materials.Length; j++)
        //                     {
        //                         if (!uniqueMaterialsList.Contains(materials[j]))
        //                         {
        //                             uniqueMaterialsList.Add(materials[j]);
        //                         }
        //                     }
        //                 }
        //             }

        //             List<CombineInstance> finalMeshCombineInstancesList = new List<CombineInstance>();

        //             long verticesLength = 0;

        //             for (int i = 0; i < uniqueMaterialsList.Count; i++)
        //             {
        //                 List<CombineInstance> submeshCombineInstancesList = new List<CombineInstance>();

        //                 for (int j = 0; j < meshFilters.Length; j++)
        //                 {
        //                     if (meshRenderers[j] != null)
        //                     {
        //                         Material[] submeshMaterials = meshRenderers[j].sharedMaterials;

        //                         for (int k = 0; k < submeshMaterials.Length; k++)
        //                         {
        //                             if (uniqueMaterialsList[i] == submeshMaterials[k])
        //                             {
        //                                 CombineInstance combineInstance = new CombineInstance();
        //                                 combineInstance.subMeshIndex = k;
        //                                 combineInstance.mesh = meshFilters[j].sharedMesh;
        //                                 combineInstance.transform = meshFilters[j].transform.localToWorldMatrix;
        //                                 submeshCombineInstancesList.Add(combineInstance);
        //                                 verticesLength += combineInstance.mesh.vertices.Length;
        //                             }
        //                         }
        //                     }
        //                 }

        //                 Mesh submesh = new Mesh();

        //                 if (verticesLength > Mesh16BitBufferVertexLimit)
        //                 {
        //                     submesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        //                 }

        //                 submesh.CombineMeshes(submeshCombineInstancesList.ToArray(), true);

        //                 CombineInstance finalCombineInstance = new CombineInstance();
        //                 finalCombineInstance.subMeshIndex = 0;
        //                 finalCombineInstance.mesh = submesh;
        //                 finalCombineInstance.transform = Matrix4x4.identity;
        //                 finalMeshCombineInstancesList.Add(finalCombineInstance);
        //             }

        //             List<Material> filteredMaterialsList = new List<Material>();
        //             for (int i = 0; i < uniqueMaterialsList.Count; i++)
        //             {
        //                 if (uniqueMaterialsList[i].shader.name == "Custom/Surface")
        //                 {
        //                     var newMaterial = new Material(uniqueMaterialsList[i]);
        //                     newMaterial.name = uniqueMaterialsList[i].name + "Scaled";
        //                     newMaterial.SetFloat("_Scale", 1);
        //                     filteredMaterialsList.Add(newMaterial);
        //                     continue;
        //                 }
        //                 filteredMaterialsList.Add(uniqueMaterialsList[i]);
        //             }

        //             scaledMaterials = filteredMaterialsList.ToArray();

        //             Mesh combinedMesh = new Mesh();
        //             combinedMesh.hideFlags = HideFlags.DontSave;
        //             combinedMesh.name = "Mesh" + gameObject.GetInstanceID();

        //             if (verticesLength > Mesh16BitBufferVertexLimit)
        //             {
        //                 combinedMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        //             }

        //             combinedMesh.CombineMeshes(finalMeshCombineInstancesList.ToArray(), false);
        // #if UNITY_EDITOR
        //             UnityEditor.UnwrapParam unwrapParam = new UnityEditor.UnwrapParam();
        //             UnityEditor.UnwrapParam.SetDefaults(out unwrapParam);
        //             UnityEditor.Unwrapping.GenerateSecondaryUVSet(combinedMesh, unwrapParam);
        // #endif
        //             scaledMesh = combinedMesh;

        //             visualsTransform.rotation = oldRotation;
        //             visualsTransform.position = oldPosition;
        //             visualsTransform.localScale = oldScale;
        //             visualsTransform.parent = parent;
        //             visualsTransform.SetSiblingIndex(positionInParentHierarchy);
        //         }
    }
}