using UnityEngine;

namespace Decel
{
    public class ShadowCaster : MonoBehaviour
    {
        public Mesh scaledMesh;
        public Material silhouetteMaterial;
        public Transform scaledTransform;
        public int shadowTextureSize = 512;
        public float radius = 1;
        private Body body;

        private void OnEnable()
        {
            body = GetComponent<Body>();
            scaledTransform = body.scaledTransform;

            if (scaledMesh == null)
            {
                scaledMesh = scaledTransform.GetComponent<MeshFilter>().sharedMesh;
            }

            ShadowCasterManager.Instance.AddShadowCaster(this);
        }

        private void OnDisable()
        {
            ShadowCasterManager.Instance.RemoveShadowCaster(this);
        }

        // find size to get camera to capture.
    }
}
