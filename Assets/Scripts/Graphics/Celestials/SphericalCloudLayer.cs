using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Decel
{
    [ExecuteAlways]
    public class SphericalCloudLayer : MonoBehaviour
    {
        [Serializable]
        private struct CloudCard
        {
            public Vector3 direction;
            public float altitude;
            public float size;
            public float roll;
            public float driftScale;
        }

        [Header("References")]
        [SerializeField] private Celestial celestial;
        [SerializeField] private Body body;
        [SerializeField] private Material cloudMaterial;

        [Header("Distribution")]
        [SerializeField, Min(1)] private int cardCount = 256;
        [SerializeField, Min(0f)] private float sphereRadius = 1000f;
        [SerializeField, Min(0f)] private float baseAltitude = 100f;
        [SerializeField, Min(0f)] private float layerThickness = 350f;
        [SerializeField] private Vector2 cardSizeRange = new Vector2(120f, 420f);
        [SerializeField, Range(0f, 1f)] private float coverage = 0.55f;
        [SerializeField, Range(0f, 1f)] private float positionJitter = 0.15f;
        [SerializeField, Min(0.01f)] private float coverageNoiseScale = 3f;
        [SerializeField] private int seed = 1337;

        [Header("Motion")]
        [SerializeField] private Vector3 weatherAxis = Vector3.up;
        [SerializeField] private float driftDegreesPerSecond = 1.5f;

        [Header("Rendering")]
        [SerializeField] private int worldLayer = 0;
        [SerializeField] private bool renderScaledLayer = true;
        [SerializeField] private int scaledLayer = 3;
        [SerializeField] private bool castShadows;
        [SerializeField] private bool receiveShadows;
        [SerializeField] private bool drawInEditMode = true;

        [Header("Billboard LOD")]
        [SerializeField] private bool useBillboardLod = true;
        [SerializeField, Min(0f)] private float lod1Distance = 2500f;
        [SerializeField, Min(0f)] private float lod2Distance = 7500f;
        [SerializeField, Min(0f)] private float billboardMaxDistance = 30000f;
        [SerializeField, Range(0f, 1f)] private float lod1Density = 0.65f;
        [SerializeField, Range(0f, 1f)] private float lod2Density = 0.3f;
        [SerializeField, Min(0.01f)] private float lod1SizeMultiplier = 1.1f;
        [SerializeField, Min(0.01f)] private float lod2SizeMultiplier = 1.25f;

        [Header("Build")]
        [SerializeField] private bool autoRebuildOnValidate = true;
        [SerializeField, HideInInspector] private CloudCard[] cards = Array.Empty<CloudCard>();

        private const int MaxInstancesPerBatch = 1023;
        private const float GoldenAngle = 2.399963f;

        private static Mesh quadMesh;
        private readonly Matrix4x4[] batchMatrices = new Matrix4x4[MaxInstancesPerBatch];
        private Matrix4x4[] matrices = Array.Empty<Matrix4x4>();
        private float[] sortKeys = Array.Empty<float>();
        private int[] sortOrder = Array.Empty<int>();

        private FastNoiseLite coverageNoise;
        private int coverageNoiseSeed = int.MinValue;
        private float driftAngle;
        private bool warnedMissingMaterial;

        private void OnEnable()
        {
            CacheReferences();
            EnsureCoverageNoise();
            EnsureCards();
        }

        private void OnValidate()
        {
            ClampSettings();
            CacheReferences();
            EnsureCoverageNoise();
            if (autoRebuildOnValidate)
            {
                RebuildClouds();
            }
        }

        private void Update()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            driftAngle = Mathf.Repeat(driftAngle + driftDegreesPerSecond * Time.deltaTime, 360f);
        }

        private void LateUpdate()
        {
            if (!drawInEditMode && !Application.isPlaying)
            {
                return;
            }

            if (cloudMaterial == null)
            {
                if (!warnedMissingMaterial)
                {
                    warnedMissingMaterial = true;
                    Debug.LogWarning($"{name}: SphericalCloudLayer needs a cloud material assigned.");
                }

                return;
            }

            warnedMissingMaterial = false;

            EnsureCards();
            if (cards == null || cards.Length == 0)
            {
                return;
            }

            DrawLayer(isScaledSpace: false);
            if (renderScaledLayer)
            {
                DrawLayer(isScaledSpace: true);
            }
        }

        [ContextMenu("Rebuild Clouds")]
        public void RebuildClouds()
        {
            ClampSettings();
            CacheReferences();
            EnsureCoverageNoise();

            var random = new System.Random(seed);
            var generated = new CloudCard[cardCount];

            int count = 0;
            int candidateCount = Mathf.Max(cardCount * 8, 256);
            float threshold = Mathf.Lerp(0.9f, -0.9f, coverage);
            float randomPhase = NextFloat(random, 0f, Mathf.PI * 2f);

            for (int i = 0; i < candidateCount && count < cardCount; i++)
            {
                float t = (i + 0.5f) / candidateCount;
                float y = 1f - (2f * t);
                float radial = Mathf.Sqrt(Mathf.Max(0f, 1f - (y * y)));
                float phi = (i * GoldenAngle) + randomPhase;

                Vector3 direction = new Vector3(Mathf.Cos(phi) * radial, y, Mathf.Sin(phi) * radial);
                direction = ApplyDirectionJitter(direction, random);

                float noiseValue = coverageNoise.GetNoise(
                    direction.x * coverageNoiseScale,
                    direction.y * coverageNoiseScale,
                    direction.z * coverageNoiseScale);

                if (noiseValue < threshold)
                {
                    continue;
                }

                generated[count++] = CreateCard(direction, random);
            }

            while (count < cardCount)
            {
                generated[count++] = CreateCard(RandomUnitVector(random), random);
            }

            cards = generated;
            EnsureBuffers(cards.Length);
        }

        private void DrawLayer(bool isScaledSpace)
        {
            if (!TryResolveLayerData(isScaledSpace, out Vector3 center, out float radius, out int layer, out Camera camera))
            {
                return;
            }

            EnsureBuffers(cards.Length);

            float scaleMultiplier = isScaledSpace ? Constant.INVERSE_SCALE : 1f;
            float lod1DistanceSquared = SquareDistance(lod1Distance * scaleMultiplier);
            float lod2DistanceSquared = SquareDistance(lod2Distance * scaleMultiplier);
            float maxDistanceSquared = SquareDistance(billboardMaxDistance * scaleMultiplier);
            Vector3 axis = weatherAxis.sqrMagnitude > 1e-6f ? weatherAxis.normalized : Vector3.up;
            float currentAngle = Application.isPlaying
                ? driftAngle
                : Mathf.Repeat(Time.realtimeSinceStartup * driftDegreesPerSecond, 360f);

            Vector3 cameraPosition = camera.transform.position;
            int visibleCount = 0;

            for (int i = 0; i < cards.Length; i++)
            {
                CloudCard card = cards[i];

                Quaternion driftRotation = Quaternion.AngleAxis(currentAngle * card.driftScale, axis);
                Vector3 direction = driftRotation * card.direction;
                if (direction.sqrMagnitude < 1e-6f)
                {
                    continue;
                }

                float altitude = (baseAltitude + card.altitude) * scaleMultiplier;
                float size = Mathf.Max(0.01f, card.size * scaleMultiplier);
                Vector3 position = center + (direction * (radius + altitude));

                Vector3 toCamera = cameraPosition - position;
                float sqrDistance = toCamera.sqrMagnitude;
                if (sqrDistance < 1e-6f)
                {
                    continue;
                }

                int lod = GetBillboardLod(sqrDistance, lod1DistanceSquared, lod2DistanceSquared);
                if (useBillboardLod)
                {
                    if (maxDistanceSquared > 0f && sqrDistance > maxDistanceSquared)
                    {
                        continue;
                    }

                    float density = lod == 0 ? 1f : (lod == 1 ? lod1Density : lod2Density);
                    if (density <= 0f || StableCardValue(i) > density)
                    {
                        continue;
                    }
                }

                float lodSizeMultiplier = useBillboardLod
                    ? (lod == 0 ? 1f : (lod == 1 ? lod1SizeMultiplier : lod2SizeMultiplier))
                    : 1f;

                Quaternion facing = Quaternion.LookRotation(toCamera, direction) * Quaternion.Euler(0f, 0f, card.roll);

                matrices[visibleCount] = Matrix4x4.TRS(position, facing, Vector3.one * (size * lodSizeMultiplier));
                sortKeys[visibleCount] = -sqrDistance;
                sortOrder[visibleCount] = visibleCount;
                visibleCount++;
            }

            if (visibleCount == 0)
            {
                return;
            }

            Array.Sort(sortKeys, sortOrder, 0, visibleCount);

            ShadowCastingMode shadowMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            Mesh mesh = GetQuadMesh();

            for (int offset = 0; offset < visibleCount; offset += MaxInstancesPerBatch)
            {
                int batchCount = Mathf.Min(MaxInstancesPerBatch, visibleCount - offset);
                for (int i = 0; i < batchCount; i++)
                {
                    batchMatrices[i] = matrices[sortOrder[offset + i]];
                }

                global::UnityEngine.Graphics.DrawMeshInstanced(
                    mesh,
                    submeshIndex: 0,
                    cloudMaterial,
                    batchMatrices,
                    batchCount,
                    properties: null,
                    castShadows: shadowMode,
                    receiveShadows: receiveShadows,
                    layer: layer,
                    camera: camera,
                    lightProbeUsage: LightProbeUsage.Off,
                    lightProbeProxyVolume: null);
            }
        }

        private bool TryResolveLayerData(bool isScaledSpace, out Vector3 center, out float radius, out int layer, out Camera camera)
        {
            float sourceRadius = celestial != null ? celestial.radius : sphereRadius;
            if (sourceRadius < 0f)
            {
                sourceRadius = 0f;
            }

            if (isScaledSpace)
            {
                if (body == null || body.scaledTransform == null)
                {
                    center = default;
                    radius = 0f;
                    layer = 0;
                    camera = null;
                    return false;
                }

                center = body.scaledTransform.position;
                radius = sourceRadius * Constant.INVERSE_SCALE;
                layer = scaledLayer;
            }
            else
            {
                center = transform.position;
                radius = sourceRadius;
                layer = worldLayer;
            }

            camera = FindCameraForLayer(layer);
            return camera != null;
        }

        private Camera FindCameraForLayer(int layer)
        {
            Camera[] cameras = Camera.allCameras;
            if (cameras == null || cameras.Length == 0)
            {
                return null;
            }

            int mask = 1 << layer;
            Camera best = null;

            for (int i = 0; i < cameras.Length; i++)
            {
                Camera cam = cameras[i];
                if (cam == null || !cam.enabled)
                {
                    continue;
                }

                if ((cam.cullingMask & mask) == 0)
                {
                    continue;
                }

                if (cam.CompareTag("MainCamera"))
                {
                    return cam;
                }

                if (best == null || cam.depth > best.depth)
                {
                    best = cam;
                }
            }

            return best;
        }

        private CloudCard CreateCard(Vector3 direction, System.Random random)
        {
            CloudCard card;
            card.direction = direction;
            card.altitude = NextFloat(random, 0f, layerThickness);
            card.size = NextFloat(random, cardSizeRange.x, cardSizeRange.y);
            card.roll = NextFloat(random, 0f, 360f);
            card.driftScale = NextFloat(random, 0.85f, 1.15f);
            return card;
        }

        private Vector3 ApplyDirectionJitter(Vector3 direction, System.Random random)
        {
            if (positionJitter <= 0f)
            {
                return direction.normalized;
            }

            Vector3 jitter = RandomUnitVector(random) * positionJitter;
            Vector3 combined = direction + jitter;
            if (combined.sqrMagnitude < 1e-6f)
            {
                return direction.normalized;
            }

            return combined.normalized;
        }

        private static Vector3 RandomUnitVector(System.Random random)
        {
            float z = NextFloat(random, -1f, 1f);
            float angle = NextFloat(random, 0f, Mathf.PI * 2f);
            float radial = Mathf.Sqrt(Mathf.Max(0f, 1f - (z * z)));
            return new Vector3(Mathf.Cos(angle) * radial, z, Mathf.Sin(angle) * radial);
        }

        private static float NextFloat(System.Random random, float min, float max)
        {
            return (float)(min + ((max - min) * random.NextDouble()));
        }

        private void ClampSettings()
        {
            cardCount = Mathf.Max(1, cardCount);
            sphereRadius = Mathf.Max(0f, sphereRadius);
            baseAltitude = Mathf.Max(0f, baseAltitude);
            layerThickness = Mathf.Max(0f, layerThickness);
            coverageNoiseScale = Mathf.Max(0.01f, coverageNoiseScale);
            cardSizeRange.x = Mathf.Max(0.01f, cardSizeRange.x);
            cardSizeRange.y = Mathf.Max(cardSizeRange.x, cardSizeRange.y);
            lod1Distance = Mathf.Max(0f, lod1Distance);
            lod2Distance = Mathf.Max(lod1Distance, lod2Distance);
            billboardMaxDistance = Mathf.Max(0f, billboardMaxDistance);
            lod1Density = Mathf.Clamp01(lod1Density);
            lod2Density = Mathf.Clamp01(lod2Density);
            lod1SizeMultiplier = Mathf.Max(0.01f, lod1SizeMultiplier);
            lod2SizeMultiplier = Mathf.Max(0.01f, lod2SizeMultiplier);
        }

        private int GetBillboardLod(float sqrDistance, float lod1DistanceSquared, float lod2DistanceSquared)
        {
            if (!useBillboardLod || sqrDistance < lod1DistanceSquared)
            {
                return 0;
            }

            return sqrDistance < lod2DistanceSquared ? 1 : 2;
        }

        private static float SquareDistance(float distance)
        {
            return distance * distance;
        }

        private static float StableCardValue(int index)
        {
            unchecked
            {
                uint value = (uint)index + 0x9E3779B9u;
                value ^= value >> 16;
                value *= 0x85EBCA6Bu;
                value ^= value >> 13;
                value *= 0xC2B2AE35u;
                value ^= value >> 16;
                return value / (float)uint.MaxValue;
            }
        }

        private void CacheReferences()
        {
            if (celestial == null)
            {
                celestial = GetComponent<Celestial>();
            }

            if (body == null)
            {
                body = GetComponent<Body>();
            }
        }

        private void EnsureCoverageNoise()
        {
            if (coverageNoise != null && coverageNoiseSeed == seed)
            {
                return;
            }

            coverageNoise = new FastNoiseLite(seed);
            coverageNoiseSeed = seed;
            coverageNoise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            coverageNoise.SetFractalType(FastNoiseLite.FractalType.FBm);
            coverageNoise.SetFractalOctaves(3);
            coverageNoise.SetFractalLacunarity(2f);
            coverageNoise.SetFractalGain(0.5f);
            coverageNoise.SetFrequency(1f);
        }

        private void EnsureCards()
        {
            if (cards == null || cards.Length != cardCount)
            {
                RebuildClouds();
            }
        }

        private void EnsureBuffers(int count)
        {
            if (matrices.Length < count)
            {
                matrices = new Matrix4x4[count];
                sortKeys = new float[count];
                sortOrder = new int[count];
            }
        }

        private static Mesh GetQuadMesh()
        {
            if (quadMesh != null)
            {
                return quadMesh;
            }

            quadMesh = new Mesh
            {
                name = "CloudQuad",
                hideFlags = HideFlags.HideAndDontSave
            };

            quadMesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f)
            };

            quadMesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };

            quadMesh.normals = new[]
            {
                Vector3.forward,
                Vector3.forward,
                Vector3.forward,
                Vector3.forward
            };

            quadMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            quadMesh.UploadMeshData(markNoLongerReadable: true);

            return quadMesh;
        }
    }
}
