using UnityEngine;

namespace Decel
{
    [RequireComponent(typeof(Body))]
    public class Celestial : MonoBehaviour
    {
        [SerializeField] private float surfaceGravity = Constant.G0;
        public float radius = 1;
        [SerializeField] private Mesh mesh;
        [SerializeField] private Material material;
        [SerializeField] private GameObject localMesh;
        private bool inEditor;
        private Body body;

        private void OnValidate()
        {
            inEditor = Application.isEditor && !Application.isPlaying ? true : false;
            if (inEditor)
            {
                body = GetComponent<Body>();
                body.bodyData.mass = MassOfSphere(surfaceGravity, radius);
            }
        }

        [ContextMenu("Create Visual")]
        private void CreateVisual()
        {
            DeleteVisual();

            if (localMesh == null)
            {
                localMesh = new GameObject("Visuals")
                {
                    layer = 0
                };

                var localTransform = localMesh.transform;
                localTransform.parent = transform;
                localTransform.localScale = Vector3.one * radius;
                localTransform.localPosition = Vector3.zero;

                var meshFilter = localMesh.AddComponent<MeshFilter>();
                var meshRenderer = localMesh.AddComponent<MeshRenderer>();
                var meshCollider = localMesh.AddComponent<MeshCollider>();

                meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                meshRenderer.receiveShadows = false;
                meshRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                meshRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                meshRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;

                meshFilter.sharedMesh = mesh;
                meshRenderer.sharedMaterial = material;
                meshCollider.sharedMesh = mesh;

                body.CreateScaled();
                body.scaledTransform.localScale = Vector3.one * radius * Constant.INVERSE_SCALE;

                var scaledBody = body.scaledTransform.gameObject;
                var scaledMeshFilter = scaledBody.AddComponent<MeshFilter>();
                var scaledMeshRenderer = scaledBody.AddComponent<MeshRenderer>();

                scaledMeshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                scaledMeshRenderer.receiveShadows = false;
                scaledMeshRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                scaledMeshRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                scaledMeshRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;

                scaledMeshFilter.sharedMesh = mesh;
                scaledMeshRenderer.sharedMaterial = material;
            }
        }

        [ContextMenu("Delete Visual")]
        private void DeleteVisual()
        {
            if (localMesh != null)
            {
                DestroyImmediate(localMesh);
                localMesh = null;
            }
            if (body.scaledTransform != null)
            {
                body.DeleteScaled();
            }
        }

        private double MassOfSphere(float surfaceGravity, float radius)
        {
            return surfaceGravity * (radius * radius) / Constant.G;
        }

#if UNITY_EDITOR
        // [ContextMenu("Export Mesh")]
        // private void ExportMesh()
        // {
        //     MeshFilter[] meshFilters = transform.GetComponentsInChildren<MeshFilter>();
        //     CombineInstance[] combine = new CombineInstance[meshFilters.Length];
        //     int i = 0;
        //     while (i < meshFilters.Length)
        //     {
        //         combine[i].mesh = meshFilters[i].sharedMesh;
        //         combine[i].transform = meshFilters[i].transform.localToWorldMatrix;

        //         combine[i].transform = transform.worldToLocalMatrix * meshFilters[i].transform.localToWorldMatrix;

        //         i++;
        //     }

        //     Mesh mesh = new Mesh();

        //     mesh.CombineMeshes(combine);

        //     SaveMesh(mesh, gameObject.name, true, true);

        //     var scaledObject = GetComponent<Body>().scaledTransform;

        //     if (scaledObject.GetComponent<MeshFilter>() && scaledObject.GetComponent<MeshRenderer>())
        //     {
        //         scaledObject.GetComponent<MeshFilter>().mesh = (Mesh)AssetDatabase.LoadAssetAtPath("Assets/" + name + ".asset", typeof(Mesh));
        //         scaledObject.GetComponent<MeshRenderer>().material = scaledMaterial;
        //     }
        //     else
        //     {
        //         scaledObject.gameObject.AddComponent<MeshFilter>().mesh = (Mesh)AssetDatabase.LoadAssetAtPath("Assets/" + name + ".asset", typeof(Mesh));
        //         scaledObject.gameObject.AddComponent<MeshRenderer>().material = scaledMaterial;
        //     }
        // }

        // public void SaveMesh(Mesh mesh, string name, bool makeNewInstance, bool optimizeMesh)
        // {
        //     //string fullPath = path + name + ".asset";

        //     Mesh meshToSave = makeNewInstance ? Instantiate(mesh) : mesh;

        //     if (optimizeMesh)
        //         MeshUtility.Optimize(meshToSave);

        //     AssetDatabase.CreateAsset(meshToSave, "Assets/" + name + ".asset");
        //     AssetDatabase.SaveAssets();
        // }
#endif

    }
}
