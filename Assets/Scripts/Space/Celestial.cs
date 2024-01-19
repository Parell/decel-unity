using UnityEngine;

namespace Decel
{
    [RequireComponent(typeof(Body))]
    public class Celestial : MonoBehaviour
    {
        [SerializeField] private float surfaceGravity = Constant.G0;
        [SerializeField] private float radius = 1;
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
                    //meshCollider.cookingOptions = MeshColliderCookingOptions.UseFastMidphase;

                    meshFilter.sharedMesh = mesh;
                    meshRenderer.sharedMaterial = material;
                    meshCollider.sharedMesh = mesh;
                }
                {
                    body.CreateScaled();
                    body.scaledTransform.localScale = Vector3.one * radius * Constant.INVERSE_SCALE;

                    var scaledBody = body.scaledTransform.gameObject;
                    var meshFilter = scaledBody.AddComponent<MeshFilter>();
                    var meshRenderer = scaledBody.AddComponent<MeshRenderer>();

                    meshFilter.sharedMesh = mesh;
                    meshRenderer.sharedMaterial = material;
                }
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

        public double MassOfSphere(float surfaceGravity, float radius)
        {
            return surfaceGravity * (radius * radius) / Constant.G;
        }
    }
}
