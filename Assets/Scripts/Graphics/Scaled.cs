using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Decel
{
    public class Scaled : MonoBehaviour
    {
        [Header("Build")]
        [SerializeField] private bool rebuildOnStart = true;
        [SerializeField] private bool syncScale = true;
        [SerializeField] private bool autoCollectMeshFilters = true;
        [SerializeField] private MeshFilter[] meshFilters;

        [Header("Editor Mesh Asset")]
        [SerializeField] private bool saveMeshAssetInEditor = true;
        [SerializeField] private string meshAssetFolder = "Assets/Resources/Generated";

        // Unique per-component so multiple Scaled components can coexist.
        [SerializeField, HideInInspector] private string componentGuid;
        [SerializeField, HideInInspector] private string savedMeshAssetPath;

        private Mesh scaledMesh;
        private readonly List<Material> uniqueMaterials = new List<Material>(32);
        private const int Mesh16BitLimit = 65535;

        private Body body;

        private Transform ScaledTransform => (body != null && body.scaledTransform != null) ? body.scaledTransform : null;

        private string ChildName => $"ScaledMesh_{componentGuid}";

        private void Awake()
        {
            ResolveReferences();
            EnsureGuidUniqueAmongSiblings();
            if (autoCollectMeshFilters) AutoCollect();
        }

        private void OnValidate()
        {
            ResolveReferences();
            EnsureGuidUniqueAmongSiblings();
            if (autoCollectMeshFilters) AutoCollect();
        }

        private void Start()
        {
            // Stagger so that this dosent happen all on the same frame, use random frame count offset
            if (Application.isPlaying && rebuildOnStart)
                Rebuild();
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying || !syncScale) return;

            var root = ScaledTransform;
            if (root == null) return;

            // Sync ONLY the per-component child.
            var child = GetOrCreateScaledMeshChild(root);
            if (child == null) return;

            // World-space scaled coordinates
            Vector3 scaledWorldPos = transform.position * Constant.INVERSE_SCALE;
            Quaternion scaledWorldRot = transform.rotation;

            child.SetPositionAndRotation(scaledWorldPos, scaledWorldRot);
            child.localScale = transform.localScale;
        }

        private void ResolveReferences()
        {
            if (body == null) body = GetComponentInParent<Body>();
        }

        private void EnsureGuidUniqueAmongSiblings()
        {
            if (string.IsNullOrWhiteSpace(componentGuid))
                componentGuid = Guid.NewGuid().ToString("N");

            // If this component was duplicated, it may share the same GUID as another Scaled on the same GameObject.
            // Regenerate until unique.
            var siblings = GetComponents<Scaled>();
            bool conflict;
            int guard = 0;

            do
            {
                conflict = false;
                for (int i = 0; i < siblings.Length; i++)
                {
                    if (siblings[i] == null || siblings[i] == this) continue;
                    if (string.Equals(siblings[i].componentGuid, componentGuid, StringComparison.OrdinalIgnoreCase))
                    {
                        conflict = true;
                        componentGuid = Guid.NewGuid().ToString("N");
                        break;
                    }
                }
                guard++;
            } while (conflict && guard < 64);
        }

        private Transform GetOrCreateScaledMeshChild(Transform scaledRoot)
        {
            if (scaledRoot == null) return null;

            var child = scaledRoot.Find(ChildName);
            if (child == null)
            {
                var go = new GameObject(ChildName);
                go.layer = 3;
                child = go.transform;
                child.SetParent(scaledRoot, false);
            }

            child.localPosition = Vector3.zero;
            child.localRotation = Quaternion.identity;
            child.localScale = Vector3.one;

            return child;
        }

        private Transform GetScaledMeshChildIfExists(Transform scaledRoot)
        {
            return scaledRoot != null ? scaledRoot.Find(ChildName) : null;
        }

        [ContextMenu("Collect MeshFilters")]
        public void AutoCollect()
        {
            var scaledRoot = ScaledTransform;

            var all = GetComponentsInChildren<MeshFilter>(true);
            var list = new List<MeshFilter>(all.Length);

            for (int i = 0; i < all.Length; i++)
            {
                var mf = all[i];
                if (mf == null || mf.sharedMesh == null) continue;

                // Exclude anything under the scaled transform (including any ScaledMesh_* children)
                if (scaledRoot != null && mf.transform.IsChildOf(scaledRoot)) continue;
                if (scaledRoot != null && mf.transform == scaledRoot) continue;

                list.Add(mf);
            }

            meshFilters = list.ToArray();
        }

        [ContextMenu("Rebuild")]
        public void Rebuild()
        {
            ResolveReferences();
            EnsureGuidUniqueAmongSiblings();

            if (meshFilters == null || meshFilters.Length == 0)
            {
                Debug.LogWarning($"{name}: No meshFilters assigned.");
                return;
            }

            int validCount = 0;
            for (int i = 0; i < meshFilters.Length; i++)
                if (meshFilters[i] != null && meshFilters[i].sharedMesh != null) validCount++;

            if (validCount == 0)
            {
                Debug.LogWarning($"{name}: meshFilters are all null or have no sharedMesh.");
                return;
            }

            var target = ScaledTransform;
            if (target == null)
            {
                Debug.LogError($"{name}: No scaled target found (Body.scaledTransform is null).");
                return;
            }

            // Temporarily normalize this object's transform to build in scaled space.
            int siblingIndex = transform.GetSiblingIndex();
            var oldRot = transform.rotation;
            var oldPos = transform.position;
            var oldScale = transform.localScale;
            var parent = transform.parent;

            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            transform.localScale = Vector3.one * Constant.INVERSE_SCALE;
            transform.parent = null;

            uniqueMaterials.Clear();
            var meshRenderers = new MeshRenderer[meshFilters.Length];
            CollectMaterials(meshRenderers);

            Mesh combinedMesh = CombineMeshes(meshRenderers);
            AssignToScaledChild(combinedMesh, uniqueMaterials.ToArray());

            // Restore
            transform.SetPositionAndRotation(oldPos, oldRot);
            transform.localScale = oldScale;
            transform.parent = parent;
            transform.SetSiblingIndex(siblingIndex);
        }

        [ContextMenu("Clear")]
        public void Clear()
        {
            ResolveReferences();

            var target = ScaledTransform;
            if (target == null) return;

            var child = GetScaledMeshChildIfExists(target);
            if (child != null)
            {
                var mf = child.GetComponent<MeshFilter>();
                var mr = child.GetComponent<MeshRenderer>();

                if (mf != null) DestroyImmediateSafe(mf);
                if (mr != null) DestroyImmediateSafe(mr);

                if (child.childCount == 0 && child.GetComponents<Component>().Length <= 1)
                    DestroyImmediateSafe(child.gameObject);
            }

#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(savedMeshAssetPath))
            {
                AssetDatabase.DeleteAsset(savedMeshAssetPath);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                savedMeshAssetPath = null;
            }
#endif

            if (scaledMesh != null)
            {
#if UNITY_EDITOR
                if (!AssetDatabase.Contains(scaledMesh)) DestroyImmediateSafe(scaledMesh);
#else
                DestroyImmediateSafe(scaledMesh);
#endif
                scaledMesh = null;
            }
        }

        private void CollectMaterials(MeshRenderer[] meshRenderers)
        {
            for (int i = 0; i < meshFilters.Length; i++)
            {
                var mf = meshFilters[i];
                if (mf == null) continue;

                var mr = mf.GetComponent<MeshRenderer>();
                meshRenderers[i] = mr;
                if (mr == null) continue;

                var mats = mr.sharedMaterials;
                if (mats == null) continue;

                for (int m = 0; m < mats.Length; m++)
                {
                    var mat = mats[m];
                    if (mat == null) continue;
                    if (!uniqueMaterials.Contains(mat)) uniqueMaterials.Add(mat);
                }
            }
        }

        private Mesh CombineMeshes(MeshRenderer[] meshRenderers)
        {
            var finalCombine = new List<CombineInstance>(uniqueMaterials.Count);
            var tempSubmeshes = new List<Mesh>(uniqueMaterials.Count);
            long totalVerts = 0;

            for (int matIndex = 0; matIndex < uniqueMaterials.Count; matIndex++)
            {
                var mat = uniqueMaterials[matIndex];
                var submeshCombine = new List<CombineInstance>(meshFilters.Length);

                for (int j = 0; j < meshFilters.Length; j++)
                {
                    if (meshRenderers[j] == null) continue;

                    var mf = meshFilters[j];
                    if (mf == null || mf.sharedMesh == null) continue;

                    var mats = meshRenderers[j].sharedMaterials;
                    if (mats == null) continue;

                    for (int k = 0; k < mats.Length; k++)
                    {
                        if (mats[k] != mat) continue;

                        var ci = new CombineInstance
                        {
                            subMeshIndex = k,
                            mesh = mf.sharedMesh,
                            transform = mf.transform.localToWorldMatrix
                        };

                        submeshCombine.Add(ci);
                        totalVerts += ci.mesh.vertexCount;
                    }
                }

                if (submeshCombine.Count == 0) continue;

                var submesh = new Mesh();
                if (totalVerts > Mesh16BitLimit) submesh.indexFormat = IndexFormat.UInt32;

                submesh.CombineMeshes(submeshCombine.ToArray(), true, true, false);
                tempSubmeshes.Add(submesh);

                finalCombine.Add(new CombineInstance
                {
                    mesh = submesh,
                    subMeshIndex = 0,
                    transform = Matrix4x4.identity
                });
            }

            var combinedMesh = new Mesh
            {
                name = $"ScaledMesh_{componentGuid}",
                hideFlags = HideFlags.DontSave
            };

            combinedMesh.MarkDynamic();
            if (totalVerts > Mesh16BitLimit) combinedMesh.indexFormat = IndexFormat.UInt32;

            combinedMesh.CombineMeshes(finalCombine.ToArray(), false, false, false);
            combinedMesh.RecalculateBounds();

#if UNITY_EDITOR
            UnwrapParam unwrap;
            UnwrapParam.SetDefaults(out unwrap);
            Unwrapping.GenerateSecondaryUVSet(combinedMesh, unwrap);
#endif

            for (int i = 0; i < tempSubmeshes.Count; i++)
                DestroyImmediateSafe(tempSubmeshes[i]);

            return combinedMesh;
        }

        private void AssignToScaledChild(Mesh combinedMesh, Material[] mats)
        {
            var target = ScaledTransform;
            if (target == null) return;

            var child = GetOrCreateScaledMeshChild(target);
            if (child == null) return;

            var mf = child.GetComponent<MeshFilter>();
            var mr = child.GetComponent<MeshRenderer>();

            if (mf == null) mf = child.gameObject.AddComponent<MeshFilter>();
            if (mr == null) mr = child.gameObject.AddComponent<MeshRenderer>();

            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;

#if UNITY_EDITOR
            if (saveMeshAssetInEditor && !Application.isPlaying)
            {
                Mesh saved = SaveOrReplaceMeshAsset(combinedMesh);
                scaledMesh = saved != null ? saved : combinedMesh;
            }
            else
#endif
            {
                if (scaledMesh != null) DestroyImmediateSafe(scaledMesh);
                scaledMesh = combinedMesh;
            }

            mf.sharedMesh = scaledMesh;
            mr.sharedMaterials = mats;
        }

#if UNITY_EDITOR
        private Mesh SaveOrReplaceMeshAsset(Mesh mesh)
        {
            if (mesh == null) return null;

            if (string.IsNullOrWhiteSpace(meshAssetFolder))
                meshAssetFolder = "Assets/Generated/";

            if (!meshAssetFolder.StartsWith("Assets/"))
                meshAssetFolder = "Assets/" + meshAssetFolder.TrimStart('/');

            EnsureFolders(meshAssetFolder);

            string safeOwner = SanitizeFileName(name);
            string fileName = $"{safeOwner}_{componentGuid}.asset";
            string fullPath = $"{meshAssetFolder}/{fileName}";

            if (AssetDatabase.LoadAssetAtPath<Mesh>(fullPath) != null)
                AssetDatabase.DeleteAsset(fullPath);

            if (!string.IsNullOrEmpty(savedMeshAssetPath) && savedMeshAssetPath != fullPath)
            {
                if (AssetDatabase.LoadAssetAtPath<Mesh>(savedMeshAssetPath) != null)
                    AssetDatabase.DeleteAsset(savedMeshAssetPath);
            }

            mesh.hideFlags = HideFlags.None;
            mesh.name = Path.GetFileNameWithoutExtension(fileName);

            AssetDatabase.CreateAsset(mesh, fullPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            savedMeshAssetPath = fullPath;
            return AssetDatabase.LoadAssetAtPath<Mesh>(fullPath);
        }

        private static void EnsureFolders(string assetFolderPath)
        {
            string[] parts = assetFolderPath.Split('/');
            if (parts.Length == 0 || parts[0] != "Assets") return;

            string current = "Assets";
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        private static string SanitizeFileName(string s)
        {
            if (string.IsNullOrEmpty(s)) return "Scaled";
            foreach (char c in Path.GetInvalidFileNameChars())
                s = s.Replace(c, '_');
            return s;
        }
#endif

        private static void DestroyImmediateSafe(UnityEngine.Object obj)
        {
            if (obj == null) return;

#if UNITY_EDITOR
            if (!Application.isPlaying) DestroyImmediate(obj);
            else Destroy(obj);
#else
            UnityEngine.Object.Destroy(obj);
#endif
        }
    }
}
