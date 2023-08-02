using UnityEngine;
using Buttons;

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
            var body = GetComponent<Body>();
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
        var body = GetComponent<Body>();

        DestroyImmediate(localMesh);
        
        if (localMesh == null)
        {
            {
                localMesh = new GameObject("Visuals");
                localMesh.layer = 0;
                var localTransform = localMesh.transform;
                localTransform.parent = transform;
                localTransform.localScale = Vector3.one * radius;
                localTransform.localPosition = Vector3.zero;

                var meshFilter = localMesh.AddComponent<MeshFilter>();
                var meshRenderer = localMesh.AddComponent<MeshRenderer>();
                var meshCollider = localMesh.AddComponent<MeshCollider>();

                meshFilter.sharedMesh = mesh;
                meshRenderer.sharedMaterial = material;
                meshCollider.sharedMesh = mesh;
            }
            {
                body.CreateScaled();
                body.scaledTransform.localScale = Vector3.one * radius * Constant.SCALE;

                var scaledBody = body.scaledTransform.gameObject;
                var meshFilter = scaledBody.AddComponent<MeshFilter>();
                var meshRenderer = scaledBody.AddComponent<MeshRenderer>();

                meshFilter.sharedMesh = mesh;
                meshRenderer.sharedMaterial = material;
            }
        }
    }

    [Button("Delete Visual", Mode = ButtonMode.DisabledInPlayMode, Spacing = ButtonSpacing.None)]
    private void DeleteVisual()
    {
        var body = GetComponent<Body>();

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
