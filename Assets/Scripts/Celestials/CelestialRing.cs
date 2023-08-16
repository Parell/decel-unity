using Buttons;
using UnityEngine;

namespace Decel
{
    public class CelestialRing : MonoBehaviour
    {
        //[SerializeField] private float radius = 1f;
        //[SerializeField] private Mesh mesh;
        //[SerializeField] private GameObject localMesh;
        //[SerializeField] private Material material;

        [Button("Create Ring", Mode = ButtonMode.DisabledInPlayMode, Spacing = ButtonSpacing.None)]
        private void CreateRing()
        {
            //var body = GetComponent<Body>();

            //DestroyImmediate(localMesh);

            //if (localMesh == null)
            //{
            //    {
            //        localMesh = new GameObject("Visuals");
            //        localMesh.layer = 0;
            //        var localTransform = localMesh.transform;
            //        localTransform.parent = transform;
            //        localTransform.localScale = Vector3.one * radius;
            //        localTransform.localPosition = Vector3.zero;

            //        var meshFilter = localMesh.AddComponent<MeshFilter>();
            //        var meshRenderer = localMesh.AddComponent<MeshRenderer>();
            //        var meshCollider = localMesh.AddComponent<MeshCollider>();

            //        meshFilter.sharedMesh = mesh;
            //        meshRenderer.sharedMaterial = material;
            //        meshCollider.sharedMesh = mesh;
            //    }
            //    {
            //        body.CreateScaled();
            //        body.scaledTransform.localScale = Vector3.one * radius * Constant.SCALE;

            //        var scaledBody = body.scaledTransform.gameObject;
            //        var meshFilter = scaledBody.AddComponent<MeshFilter>();
            //        var meshRenderer = scaledBody.AddComponent<MeshRenderer>();

            //        meshFilter.sharedMesh = mesh;
            //        meshRenderer.sharedMaterial = material;
            //    }
            //}
        }

        [Button("Delete Ring", Mode = ButtonMode.DisabledInPlayMode, Spacing = ButtonSpacing.None)]
        private void DeleteRing()
        {
            Body body = GetComponent<Body>();

            //if (localMesh != null)
            //{
            //    DestroyImmediate(localMesh);
            //    localMesh = null;
            //}
            //if (body.scaledTransform != null)
            //{
            //    DestroyImmediate(body.scaledTransform.gameObject);
            //    body.scaledTransform = null;
            //}
        }
    }
}
