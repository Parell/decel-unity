using UnityEngine;

namespace Decel
{
    [System.Serializable]
    public class FractureOptions
    {
        [Range(1, 1024)]
        public int fragmentCount;
        public bool xAxis;
        public bool yAxis;
        public bool zAxis;
        [Tooltip("Enables detection of \"floating\" fragments when fracturing non-convex meshes. This setting has no effect for convex meshes and should be disabled.")]
        public bool detectFloatingFragments;
        public Material insideMaterial;
        public Vector2 textureScale;
        public Vector2 textureOffset;

        public FractureOptions()
        {
            fragmentCount = 10;
            xAxis = true;
            yAxis = true;
            zAxis = true;
            detectFloatingFragments = false;
            insideMaterial = null;
            textureScale = Vector2.one;
            textureOffset = Vector2.zero;
        }
    }

    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class Prefracture : MonoBehaviour
    {
        public FractureOptions fractureOptions;
        public bool saveFragmentsToDisk;
        public string saveLocation;

        private Transform fragmentRoot;

        private void OnValidate()
        {
            if (transform.parent != null)
            {
                var scale = transform.parent.localScale;
                if ((scale.x != scale.y) || (scale.x != scale.z) || (scale.y != scale.z))
                {
                    Debug.Log($"Warning: Parent transform of fractured object must be uniformly scaled in all axes or fragments will not render correctly.", transform);
                }
            }
        }

        [ExecuteInEditMode, ContextMenu("Prefracture")]
        public void ComputeFracture()
        {
            if (!Application.isEditor || Application.isPlaying) { return; }

            var mesh = GetComponent<MeshFilter>().sharedMesh;

            if (mesh != null)
            {
                if (fragmentRoot == null)
                {
                    fragmentRoot = new GameObject(name + "Fragments").transform;
                    fragmentRoot.SetParent(transform.parent);
                    fragmentRoot.SetPositionAndRotation(transform.position, transform.rotation);
                    fragmentRoot.localScale = Vector3.one;
                }

                var fragmentTemplate = CreateFragmentTemplate();

                Fragmenter.Fracture(gameObject, fractureOptions, fragmentTemplate, fragmentRoot, saveFragmentsToDisk, saveLocation);

                DestroyImmediate(fragmentTemplate);

                gameObject.SetActive(false);
            }
        }

        private GameObject CreateFragmentTemplate()
        {
            GameObject fragmentObject = new GameObject("Fragment");
            fragmentObject.tag = tag;

            fragmentObject.AddComponent<MeshFilter>();
            var meshRenderer = fragmentObject.AddComponent<MeshRenderer>();

            meshRenderer.sharedMaterials = new Material[2] { GetComponent<MeshRenderer>().sharedMaterial, fractureOptions.insideMaterial };

            var thisCollider = GetComponent<Collider>();
            var fragmentCollider = fragmentObject.AddComponent<MeshCollider>();
            fragmentCollider.convex = true;
            fragmentCollider.sharedMaterial = thisCollider.sharedMaterial;

            fragmentObject.AddComponent<Fragment>();

            return fragmentObject;
        }
    }
}