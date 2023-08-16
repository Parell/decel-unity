using Buttons;
using UnityEngine;

namespace Decel
{
    [RequireComponent(typeof(Body))]
    public class SimplifiedCelestial : MonoBehaviour
    {
        [SerializeField] private float surfaceGravity = Constant.G0;
        [SerializeField] private float radius = 1f;
        [SerializeField] private Mesh mesh;
        [SerializeField] private GameObject localMesh;
        [SerializeField] private Material material;

        private void OnValidate()
        {
            if (Application.isPlaying == false)
            {
                Body body = GetComponent<Body>();
                if (body.bodyData.manuverData.Length > 0)
                {
                    body.CalculateMasconMass();
                }
                else
                {
                    body.CalculateMass(surfaceGravity, radius);
                }
            }
        }

        [Button("Create Visual", Mode = ButtonMode.DisabledInPlayMode, Spacing = ButtonSpacing.None)]
        private void CreateVisual()
        {
            Body body = GetComponent<Body>();

            DestroyImmediate(localMesh);

            if (localMesh == null)
            {
                {
                    localMesh = new GameObject("Visuals");
                    localMesh.layer = 0;
                    Transform localTransform = localMesh.transform;
                    localTransform.parent = transform;
                    localTransform.localScale = Vector3.one * radius;
                    localTransform.localPosition = Vector3.zero;

                    MeshFilter meshFilter = localMesh.AddComponent<MeshFilter>();
                    MeshRenderer meshRenderer = localMesh.AddComponent<MeshRenderer>();
                    MeshCollider meshCollider = localMesh.AddComponent<MeshCollider>();

                    meshFilter.sharedMesh = mesh;
                    meshRenderer.sharedMaterial = material;
                    meshCollider.sharedMesh = mesh;
                }
                {
                    body.CreateScaled();
                    body.scaledTransform.localScale = Vector3.one * radius * Constant.SCALE;

                    GameObject scaledBody = body.scaledTransform.gameObject;
                    MeshFilter meshFilter = scaledBody.AddComponent<MeshFilter>();
                    MeshRenderer meshRenderer = scaledBody.AddComponent<MeshRenderer>();

                    meshFilter.sharedMesh = mesh;
                    meshRenderer.sharedMaterial = material;
                }
            }
        }

        [Button("Delete Visual", Mode = ButtonMode.DisabledInPlayMode, Spacing = ButtonSpacing.None)]
        private void DeleteVisual()
        {
            Body body = GetComponent<Body>();

            if (localMesh != null)
            {
                DestroyImmediate(localMesh);
                localMesh = null;
            }
            if (body.scaledTransform != null)
            {
                DestroyImmediate(body.scaledTransform.gameObject);
                body.scaledTransform = null;
            }
        }
    }
}
