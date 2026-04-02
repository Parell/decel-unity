using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    public class PlanetSurfaceFeatureInstancer : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private MeshFilter targetMeshFilter;
        [SerializeField] private Transform instanceRoot;
        [SerializeField] private GameObject[] featurePrefabs;

        [Header("Distribution")]
        [SerializeField, Min(0)] private int instanceCount = 500;
        [SerializeField] private int randomSeed = 1337;
        [SerializeField] private bool regenerateOnEnable = true;

        [Header("Placement Filters")]
        [SerializeField, Range(-1f, 1f)] private float minWorldHeightNormalized = -1f;
        [SerializeField, Range(-1f, 1f)] private float maxWorldHeightNormalized = 1f;
        [SerializeField, Range(0f, 90f)] private float maxSlopeAngle = 35f;

        [Header("Transform")]
        [SerializeField] private Vector2 uniformScaleRange = new Vector2(0.75f, 1.35f);
        [SerializeField] private Vector2 yOffsetRange = Vector2.zero;
        [SerializeField] private bool alignToSurfaceNormal = true;

        private readonly List<Transform> spawnedFeatures = new List<Transform>();
        private readonly List<GameObject> validPrefabs = new List<GameObject>();

        private System.Random random;

        private void Reset()
        {
            targetMeshFilter = GetComponent<MeshFilter>();
        }

        private void OnEnable()
        {
            if (regenerateOnEnable)
            {
                Regenerate();
            }
        }

        [ContextMenu("Regenerate Features")]
        public void Regenerate()
        {
            if (!TryInitialize(out Mesh mesh, out Transform meshTransform))
            {
                return;
            }

            random = new System.Random(randomSeed);
            EnsurePoolSize(instanceCount);

            Vector3[] vertices = mesh.vertices;
            Vector3[] normals = mesh.normals;
            int[] indices = mesh.triangles;
            int placed = 0;
            int maxAttempts = Mathf.Max(instanceCount * 12, 1);

            for (int attempt = 0; attempt < maxAttempts && placed < instanceCount; attempt++)
            {
                int triangleStart = random.Next(0, indices.Length / 3) * 3;
                int i0 = indices[triangleStart];
                int i1 = indices[triangleStart + 1];
                int i2 = indices[triangleStart + 2];

                Vector3 localPoint = RandomPointOnTriangle(vertices[i0], vertices[i1], vertices[i2]);
                Vector3 localNormal = normals.Length == vertices.Length
                    ? (normals[i0] + normals[i1] + normals[i2]).normalized
                    : localPoint.normalized;

                Vector3 worldPoint = meshTransform.TransformPoint(localPoint);
                Vector3 worldNormal = meshTransform.TransformDirection(localNormal).normalized;

                if (!PassesFilters(worldPoint, worldNormal))
                {
                    continue;
                }

                ApplyTransform(spawnedFeatures[placed], worldPoint, worldNormal);
                placed++;
            }

            for (int i = placed; i < spawnedFeatures.Count; i++)
            {
                spawnedFeatures[i].gameObject.SetActive(false);
            }
        }

        private bool TryInitialize(out Mesh mesh, out Transform meshTransform)
        {
            mesh = null;
            meshTransform = null;

            if (targetMeshFilter == null)
            {
                targetMeshFilter = GetComponent<MeshFilter>();
            }

            if (targetMeshFilter == null)
            {
                return false;
            }

            if (instanceRoot == null)
            {
                instanceRoot = transform;
            }

            validPrefabs.Clear();
            if (featurePrefabs != null)
            {
                for (int i = 0; i < featurePrefabs.Length; i++)
                {
                    if (featurePrefabs[i] != null)
                    {
                        validPrefabs.Add(featurePrefabs[i]);
                    }
                }
            }

            if (validPrefabs.Count == 0)
            {
                return false;
            }

            mesh = targetMeshFilter.sharedMesh;
            meshTransform = targetMeshFilter.transform;
            return mesh != null && mesh.vertexCount > 0 && mesh.triangles.Length >= 3;
        }

        private void EnsurePoolSize(int count)
        {
            while (spawnedFeatures.Count < count)
            {
                GameObject prefab = validPrefabs[random.Next(0, validPrefabs.Count)];
                GameObject instance = Instantiate(prefab, instanceRoot);
                spawnedFeatures.Add(instance.transform);
            }

            while (spawnedFeatures.Count > count)
            {
                int last = spawnedFeatures.Count - 1;
                Transform instance = spawnedFeatures[last];
                spawnedFeatures.RemoveAt(last);
                if (instance == null)
                {
                    continue;
                }

                if (Application.isPlaying)
                {
                    Destroy(instance.gameObject);
                }
                else
                {
                    DestroyImmediate(instance.gameObject);
                }
            }
        }

        private bool PassesFilters(Vector3 worldPoint, Vector3 worldNormal)
        {
            Vector3 planetUp = (worldPoint - transform.position).normalized;
            float heightNormalized = Vector3.Dot(planetUp, Vector3.up);
            if (heightNormalized < minWorldHeightNormalized || heightNormalized > maxWorldHeightNormalized)
            {
                return false;
            }

            return Vector3.Angle(worldNormal, planetUp) <= maxSlopeAngle;
        }

        private void ApplyTransform(Transform feature, Vector3 worldPoint, Vector3 worldNormal)
        {
            feature.gameObject.SetActive(true);
            feature.position = worldPoint + (worldNormal * RandomRange(yOffsetRange));

            Quaternion baseRotation = alignToSurfaceNormal
                ? Quaternion.FromToRotation(Vector3.up, worldNormal)
                : Quaternion.identity;
            feature.rotation = Quaternion.AngleAxis(RandomRange(new Vector2(0f, 360f)), worldNormal) * baseRotation;

            feature.localScale = Vector3.one * Mathf.Max(0.0001f, RandomRange(uniformScaleRange));
        }

        private Vector3 RandomPointOnTriangle(Vector3 a, Vector3 b, Vector3 c)
        {
            float r1 = Mathf.Sqrt((float)random.NextDouble());
            float r2 = (float)random.NextDouble();
            return ((1f - r1) * a) + ((r1 * (1f - r2)) * b) + ((r1 * r2) * c);
        }

        private float RandomRange(Vector2 range)
        {
            float min = Mathf.Min(range.x, range.y);
            float max = Mathf.Max(range.x, range.y);
            return Mathf.Lerp(min, max, (float)random.NextDouble());
        }
    }
}
