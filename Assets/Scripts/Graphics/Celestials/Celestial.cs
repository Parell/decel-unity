using System.Collections.Generic;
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
        private bool inEditor => Application.isEditor && !Application.isPlaying;
        private Body body;

        private void OnValidate()
        {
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

        [ContextMenu("Create Surface")]
        private void CreateSurface()
        {
            DeleteSurface();
            if (surface == null)
            {
                surface = new GameObject("Surface");
                surface.layer = 0;
                var localTransform = surface.transform;
                localTransform.parent = transform;
                localTransform.localScale = Vector3.one * radius;
                localTransform.localPosition = Vector3.zero;

                var meshFilter = surface.AddComponent<MeshFilter>();
                var meshRenderer = surface.AddComponent<MeshRenderer>();
                var meshCollider = surface.AddComponent<MeshCollider>();

                meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                meshRenderer.receiveShadows = false;
                meshRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                meshRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                meshRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;

                meshFilter.sharedMesh = localMesh;
                meshRenderer.sharedMaterial = material;
                meshCollider.sharedMesh = localMesh;
            }
        }

        private void OnEnable()
        {
            Rebuild();
        }

        [ContextMenu("Delete Surface")]
        private void DeleteSurface()
        {
            if (surface != null)
            {
                DestroyImmediate(surface);
            }
        }

        [SerializeField] private MeshFilter[] meshFilters;
        public Mesh scaledMesh;

        private List<Material> uniqueMaterials = new List<Material>();
        private const int Mesh16BitLimit = 65535;

        private void OnDestroy()
        {
            if (scaledMesh != null)
            {
                DestroyImmediate(scaledMesh);
                scaledMesh = null;
            }
        }

        [ContextMenu("Rebuild")]
        public void Rebuild()
        {
            if (meshFilters == null || meshFilters.Length == 0) return;

            int siblingIndex = transform.GetSiblingIndex();
            var oldRot = transform.rotation;
            var oldPos = transform.position;
            var oldScale = transform.localScale;
            var parent = transform.parent;

            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            transform.localScale = Vector3.one * Constant.INVERSE_SCALE;
            transform.parent = null;

            uniqueMaterials.Clear();
            MeshRenderer[] meshRenderers = new MeshRenderer[meshFilters.Length];
            CollectMaterials(meshRenderers);

            Mesh combinedMesh = CombineMeshes(meshRenderers);

            AssignToScaledBody(combinedMesh, uniqueMaterials.ToArray());

            transform.SetPositionAndRotation(oldPos, oldRot);
            transform.localScale = oldScale;
            transform.parent = parent;
            transform.SetSiblingIndex(siblingIndex);
        }

        [ContextMenu("Clear")]
        public void Clear()
        {
            var mf = body.scaledTransform.GetComponent<MeshFilter>();
            var mr = body.scaledTransform.GetComponent<MeshRenderer>();

            if (mf != null) { DestroyImmediate(mf); }
            if (mr != null) { DestroyImmediate(mr); }

            if (scaledMesh != null)
            {
                DestroyImmediate(scaledMesh);
                scaledMesh = null;
            }
        }

        private void CollectMaterials(MeshRenderer[] meshRenderers)
        {
            for (int i = 0; i < meshFilters.Length; i++)
            {
                meshRenderers[i] = meshFilters[i].GetComponent<MeshRenderer>();
                if (meshRenderers[i] == null) continue;

                foreach (var mat in meshRenderers[i].sharedMaterials)
                {
                    if (!uniqueMaterials.Contains(mat))
                        uniqueMaterials.Add(mat);
                }
            }
        }

        private Mesh CombineMeshes(MeshRenderer[] meshRenderers)
        {
            List<CombineInstance> finalCombine = new List<CombineInstance>();
            long totalVerts = 0;

            foreach (var mat in uniqueMaterials)
            {
                List<CombineInstance> submeshCombine = new List<CombineInstance>();
                for (int j = 0; j < meshFilters.Length; j++)
                {
                    if (meshRenderers[j] == null) continue;

                    var mats = meshRenderers[j].sharedMaterials;
                    for (int k = 0; k < mats.Length; k++)
                    {
                        if (mats[k] != mat) continue;

                        var ci = new CombineInstance
                        {
                            subMeshIndex = k,
                            mesh = meshFilters[j].sharedMesh,
                            transform = meshFilters[j].transform.localToWorldMatrix
                        };
                        submeshCombine.Add(ci);
                        totalVerts += ci.mesh.vertexCount;
                    }
                }

                if (submeshCombine.Count == 0) continue;

                Mesh submesh = new Mesh();
                if (totalVerts > Mesh16BitLimit)
                    submesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

                submesh.CombineMeshes(submeshCombine.ToArray(), true);

                finalCombine.Add(new CombineInstance
                {
                    mesh = submesh,
                    subMeshIndex = 0,
                    transform = Matrix4x4.identity
                });
            }

            Mesh combinedMesh = new Mesh { name = "ScaledMesh" + GetInstanceID() };
            combinedMesh.MarkDynamic();
            combinedMesh.hideFlags = HideFlags.DontSave;

            if (totalVerts > Mesh16BitLimit)
                combinedMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

            combinedMesh.CombineMeshes(finalCombine.ToArray(), false);

#if UNITY_EDITOR
            UnityEditor.UnwrapParam unwrap;
            UnityEditor.UnwrapParam.SetDefaults(out unwrap);
            UnityEditor.Unwrapping.GenerateSecondaryUVSet(combinedMesh, unwrap);
#endif

            return combinedMesh;
        }

        private void AssignToScaledBody(Mesh combinedMesh, Material[] mats)
        {
            var mf = body.scaledTransform.GetComponent<MeshFilter>();
            var mr = body.scaledTransform.GetComponent<MeshRenderer>();

            if (mf == null) { mf = body.scaledTransform.gameObject.AddComponent<MeshFilter>(); }
            if (mr == null) { mr = body.scaledTransform.gameObject.AddComponent<MeshRenderer>(); }

            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;

            if (scaledMesh != null) { DestroyImmediate(scaledMesh); }
            scaledMesh = combinedMesh;

            mf.sharedMesh = scaledMesh;
            mr.sharedMaterials = mats;
        }
    }
}
