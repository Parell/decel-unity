using UnityEngine;

namespace Decel
{
    public class Celestial : MonoBehaviour
    {
        // 3000m planet 800m moon
        [SerializeField] private float surfaceGravity = Constant.G0;
        public float radius = 1;
        [SerializeField] private Mesh localMesh;
        [SerializeField] private Material material;
        [SerializeField] private GameObject surface;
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

        private double MassOfSphere(float surfaceGravity, float radius)
        {
            return surfaceGravity * (radius * radius) / Constant.G;
        }

        // [ContextMenu("CreateSurface")]
        // private void CreateSurface()
        // {
        //     DeleteSurface();
        //     if (surface == null)
        //     {
        //         surface = new GameObject("Surface");
        //         surface.layer = 0;
        //         var localTransform = surface.transform;
        //         localTransform.parent = GameObject.Find("Visuals").transform;
        //         localTransform.localScale = Vector3.one * radius;
        //         localTransform.localPosition = Vector3.zero;

        //         var meshFilter = surface.AddComponent<MeshFilter>();
        //         var meshRenderer = surface.AddComponent<MeshRenderer>();
        //         var meshCollider = surface.AddComponent<MeshCollider>();

        //         meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        //         meshRenderer.receiveShadows = false;
        //         meshRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        //         meshRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        //         meshRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;

        //         meshFilter.sharedMesh = localMesh;
        //         meshRenderer.sharedMaterial = material;
        //         meshCollider.sharedMesh = localMesh;

        //         //scaledMeshFilter.sharedMesh = body.scaledMesh;
        //         //scaledMeshRenderer.sharedMaterial = body.scaledMaterials;
        //     }
        //     // #if UNITY_EDITOR
        //     //             body.CreateScaledVisual();
        //     // #endif
        // }

        // [ContextMenu("DeleteSurface")]
        // private void DeleteSurface()
        // {
        //     if (surface != null)
        //     {
        //         DestroyImmediate(surface);
        //     }
        // }

        //         private void OnEnable()
        // {
        //     CreateScaledTransform();
        //     if (scaledTransform)
        //     {
        //         if (inEditor) { scaledTransform.gameObject.SetActive(true); }
        //     }
        // }

        // private void OnDisable()
        // {
        //     if (scaledTransform)
        //     {
        //         if (inEditor) { scaledTransform.gameObject.SetActive(false); }
        //     }
        // }

        // private void OnDestroy()
        // {
        //     if (scaledTransform)
        //     {
        //         if (inEditor) { DestroyImmediate(scaledTransform.gameObject); }
        //         else { Destroy(scaledTransform.gameObject); }
        //     }
        //     scaledTransform = null;
        // }

        // private void CreateScaledTransform()
        // {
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
        // }
    }
}
