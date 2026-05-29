using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    public class ThrusterEffect : MonoBehaviour
    {
        private struct RootData
        {
            public ThrusterConfig.Layer layer;
            public Transform root;
            public Transform[] segments;
            public float[] generatedNoise;
            public int noiseIndex;
            public Vector3 noise;
        }

        [Range(-1f, 1f)] public float throttle;
        [SerializeField] private ThrusterConfig visualConfig;
        public float maxThrust;
        public float uMin;
        public float uMax = 1f;
        public Vector3 position;
        public Vector3 direction;
        public bool mainEngine;
        private readonly List<RootData> rootData = new List<RootData>();

        public float PulsePeriod
        {
            get { return visualConfig != null ? visualConfig.PulsePeriod : 0.5f; }
        }

        public float PulseDutyCycle
        {
            get { return visualConfig != null ? visualConfig.PulseDutyCycle : 1f; }
        }

        public bool UsesPulse
        {
            get { return mainEngine || PulseDutyCycle < 1f; }
        }

        private void Start()
        {
            BuildVisuals();
        }

        private void BuildVisuals()
        {
            for (int i = 0; i < rootData.Count; i++)
            {
                RootData rootDatum = rootData[i];
                if (rootDatum.root != null) { DestroySafe(rootDatum.root.gameObject); }
            }

            rootData.Clear();

            if (visualConfig == null || visualConfig.Layers == null) { return; }

            for (int i = 0; i < visualConfig.Layers.Length; i++)
            {
                ThrusterConfig.Layer layer = visualConfig.Layers[i];
                if (layer == null || layer.segmentPrefab == null || layer.colors == null || layer.colors.Length == 0) { continue; }

                int segmentCount = layer.colors.Length;
                GameObject rootGO = new GameObject($"Layer_{i}");
                rootGO.transform.SetParent(transform, false);
                rootGO.transform.localPosition = Vector3.zero;
                rootGO.transform.localRotation = Quaternion.identity;
                rootGO.AddComponent<ScaledDynamicRoot>();

                Transform[] segments = new Transform[segmentCount];
                MaterialPropertyBlock propBlock = new MaterialPropertyBlock();
                for (int j = 0; j < segmentCount; j++)
                {
                    GameObject segmentGO = Instantiate(layer.segmentPrefab, rootGO.transform);
                    segmentGO.name = $"Segment_{j}";
                    segmentGO.transform.localPosition = Vector3.zero;
                    segmentGO.transform.localRotation = Quaternion.identity;
                    segmentGO.transform.localScale = Vector3.one;

                    Renderer renderer = segmentGO.GetComponentInChildren<Renderer>();
                    if (renderer != null)
                    {
                        if (layer.thrusterMaterial != null) { renderer.sharedMaterial = layer.thrusterMaterial; }

                        renderer.GetPropertyBlock(propBlock);
                        propBlock.SetColor("_EmissionColor", layer.colors[j]);
                        renderer.SetPropertyBlock(propBlock);
                    }

                    segments[j] = segmentGO.transform;
                }

                RootData rd = new RootData
                {
                    layer = layer,
                    root = rootGO.transform,
                    segments = segments,
                    generatedNoise = new float[Mathf.Max(2, layer.noiseSamples)],
                    noiseIndex = 0,
                    noise = Vector3.zero
                };

                BuildNoise(ref rd);
                rootData.Add(rd);
            }

            if (rootData.Count > 0) { NotifyScaledVariantDirty(); }
        }

        private static void DestroySafe(Object obj)
        {
            if (obj == null) { return; }

            if (!Application.isPlaying)
            {
                DestroyImmediate(obj);
            }
            else
            {
                Destroy(obj);
            }
        }

        private void NotifyScaledVariantDirty()
        {
            Body componentInParent = GetComponentInParent<Body>();
            if (componentInParent == null) { return; }

            if (componentInParent.TryGetComponent(out Scaled scaled)) { scaled.MarkHierarchyDirty(); }
        }

        private void BuildNoise(ref RootData rd)
        {
            FastNoiseLite fastNoiseLite = new FastNoiseLite();
            fastNoiseLite.SetNoiseType(FastNoiseLite.NoiseType.Perlin);

            float num = Mathf.PI * 2f / rd.generatedNoise.Length;
            for (int i = 0; i < rd.generatedNoise.Length; i++)
            {
                float x = 10f * Mathf.Cos(num * (i + 1));
                float y = 10f * Mathf.Sin(num * (i + 1));
                rd.generatedNoise[i] = fastNoiseLite.GetNoise(x, y);
            }
        }

        private void Update()
        {
            float num = IsFinite(throttle) ? throttle : -1f;
            bool flag = num > 0f && (!UsesPulse || IsPulseOn());

            for (int i = 0; i < rootData.Count; i++)
            {
                GameObject gameObject = rootData[i].root.gameObject;
                if (gameObject.activeSelf != flag) { gameObject.SetActive(flag); }
            }

            if (!flag) { return; }

            Vector3 val = transform.position;
            Vector3 forward = transform.forward;
            if (!IsFinite(forward) || forward.sqrMagnitude <= Mathf.Epsilon) { forward = Vector3.forward; }

            for (int j = 0; j < rootData.Count; j++)
            {
                RootData value = rootData[j];
                Vector3 val2 = Vector3.Lerp(value.layer.minError, value.layer.maxError, num);
                if (!IsFinite(val2)) { val2 = Vector3.zero; }

                if (value.noise == value.generatedNoise[value.noiseIndex] * val2)
                {
                    value.noiseIndex++;
                    if (value.noiseIndex > value.generatedNoise.Length - 1) { value.noiseIndex = 0; }
                }

                value.noise = Vector3.MoveTowards(value.noise, value.generatedNoise[value.noiseIndex] * val2, value.layer.errorSpeed * value.generatedNoise.Length * PhysicsManager.deltaTime);
                if (!IsFinite(value.noise)) { value.noise = Vector3.zero; }

                Vector2 val3 = Vector2.Lerp(value.layer.minRadius, value.layer.maxRadius, num);
                float num2 = Mathf.Lerp(value.layer.length.x, value.layer.length.y, num);
                if (!IsFinite(val3)) { val3 = Vector2.zero; }

                if (!IsFinite(num2)) { num2 = 0f; }

                val3.x += value.noise.x;
                val3.y += value.noise.y;
                int num3 = value.segments.Length;
                float num4 = (val3.x - val3.y) / Mathf.Max(1, num3);
                value.root.position = val;
                value.root.rotation = Quaternion.LookRotation(forward, transform.up) * Quaternion.Euler(90f, 0f, 0f);
                float num5 = num2 / Mathf.Max(1, num3);
                for (int k = 0; k < num3; k++)
                {
                    float num6 = val3.x - k * num4;
                    float num7 = num5;
                    value.segments[k].position = val + forward * (k * num5 + value.layer.offset);
                    value.segments[k].rotation = Quaternion.LookRotation(forward, transform.up) * Quaternion.Euler(90f, 0f, 0f);
                    Vector3 zero = new Vector3(num6, num7 + value.noise.z, num6);

                    if (!IsFinite(zero)) { zero = Vector3.zero; }

                    value.segments[k].localScale = zero;
                }

                rootData[j] = value;
            }
        }

        public float GetPulsePhase()
        {
            float num = Mathf.Max(0.01f, PulsePeriod);
            double num2 = (PhysicsManager.Instance != null ? PhysicsManager.currentTime : Time.time) % num;
            if (num2 < 0.0) { num2 += num; }

            return (float)num2;
        }

        public bool IsPulseOn()
        {
            float num = Mathf.Max(0.01f, PulsePeriod);
            float num2 = Mathf.Clamp01(PulseDutyCycle);
            if (num2 <= 0f) { return false; }

            if (num2 >= 1f) { return true; }

            return GetPulsePhase() < num * num2;
        }

        private static bool IsFinite(float v)
        {
            if (!float.IsNaN(v)) { return !float.IsInfinity(v); }
            return false;
        }

        private static bool IsFinite(Vector2 v)
        {
            if (IsFinite(v.x)) { return IsFinite(v.y); }
            return false;
        }

        private static bool IsFinite(Vector3 v)
        {
            if (IsFinite(v.x) && IsFinite(v.y)) { return IsFinite(v.z); }
            return false;
        }
    }
}
