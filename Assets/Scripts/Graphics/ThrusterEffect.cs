using System;
using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    public class ThrusterEffect : MonoBehaviour
    {
        public enum VisualMode
        {
            Plume,
            Blast
        }

        [Serializable]
        public class Roots
        {
            public GameObject segmentPrefab;

            public Material[] segmentMaterials;

            public float offset;

            public Vector2 length;

            public Vector2 minRadius;

            public Vector2 maxRadius;

            public Vector3 minError;

            public Vector3 maxError;

            public float errorSpeed;

            public int noiseSamples = 10;
        }

        private struct RootData
        {
            public Roots p;

            public Transform root;

            public Transform[] segments;

            public float[] generatedNoise;

            public int noiseIndex;

            public Vector3 noise;
        }

        [Range(-1f, 1f)]
        public float throttle;

        [SerializeField]
        private Roots[] roots;

        [SerializeField]
        private VisualMode visualMode;

        [SerializeField]
        [Min(0.01f)]
        private float pulsePeriod = 0.5f;

        [SerializeField]
        [Range(0f, 1f)]
        private float pulseDutyCycle = 0.5f;

        [SerializeField]
        [Min(0f)]
        private float blastScale = 8f;

        public float maxThrust;

        public float uMin;

        public float uMax = 1f;

        public Vector3 position;

        public Vector3 direction;

        public bool mainEngine;

        private Light lightSource;

        private AudioSource audioSource;

        private GameObject blastPrefab;

        private Transform blastRoot;

        private Transform blastVisual;

        private readonly List<RootData> rootData = new List<RootData>();

        public float PulsePeriod
        {
            get
            {
                return pulsePeriod;
            }
        }

        public float PulseDutyCycle
        {
            get
            {
                return pulseDutyCycle;
            }
        }

        public bool UsesPulse
        {
            get
            {
                if (!mainEngine)
                {
                    return visualMode == VisualMode.Blast;
                }

                return true;
            }
        }

        private void Start()
        {
            lightSource = GetComponent<Light>();
            audioSource = GetComponent<AudioSource>();
            if (blastPrefab == null)
            {
                blastPrefab = Resources.Load<GameObject>("Effects/Thrusters/Plume 1");
            }

            BuildVisuals();
        }

        private void BuildVisuals()
        {
            foreach (RootData rootDatum in rootData)
            {
                if (rootDatum.root != null)
                {
                    DestroySafe(rootDatum.root.gameObject);
                }
            }

            rootData.Clear();

            if (blastRoot != null)
            {
                DestroySafe(blastRoot.gameObject);
                blastRoot = null;
                blastVisual = null;
            }

            if (visualMode == VisualMode.Blast)
            {
                BuildBlast();
                NotifyScaledVariantDirty();
                return;
            }

            if (roots == null)
            {
                return;
            }

            for (int i = 0; i < roots.Length; i++)
            {
                Roots rootConfig = roots[i];
                if (rootConfig == null || rootConfig.segmentPrefab == null)
                {
                    continue;
                }

                GameObject rootGO = new GameObject($"Plume_{i}");
                rootGO.transform.SetParent(transform, false);
                rootGO.transform.localPosition = Vector3.zero;
                rootGO.transform.localRotation = Quaternion.identity;
                rootGO.AddComponent<ScaledDynamicRoot>();

                Transform[] segments = new Transform[rootConfig.segmentMaterials.Length];
                for (int j = 0; j < rootConfig.segmentMaterials.Length; j++)
                {
                    GameObject segmentGO = Instantiate(rootConfig.segmentPrefab, rootGO.transform);
                    segmentGO.name = $"Segment_{j}";
                    segmentGO.transform.localPosition = Vector3.zero;
                    segmentGO.transform.localRotation = Quaternion.identity;
                    segmentGO.transform.localScale = Vector3.one;

                    Renderer renderer = segmentGO.GetComponentInChildren<Renderer>();
                    if (renderer != null && rootConfig.segmentMaterials != null && j < rootConfig.segmentMaterials.Length && rootConfig.segmentMaterials[j] != null)
                    {
                        renderer.material = rootConfig.segmentMaterials[j];
                    }

                    segments[j] = segmentGO.transform;
                }

                RootData rd = new RootData
                {
                    p = rootConfig,
                    root = rootGO.transform,
                    segments = segments,
                    generatedNoise = new float[Mathf.Max(2, rootConfig.noiseSamples)],
                    noiseIndex = 0,
                    noise = Vector3.zero
                };

                BuildNoise(ref rd);
                rootData.Add(rd);
            }

            NotifyScaledVariantDirty();
        }

        private void BuildBlast()
        {
            if (blastPrefab == null)
            {
                return;
            }

            GameObject rootGO = new GameObject("Blast");
            rootGO.transform.SetParent(transform, false);
            rootGO.transform.localPosition = Vector3.zero;
            rootGO.transform.localRotation = Quaternion.identity;
            rootGO.transform.localScale = Vector3.one;
            rootGO.AddComponent<ScaledDynamicRoot>();

            GameObject visualGO = Instantiate(blastPrefab, rootGO.transform);
            visualGO.name = "Visual";
            visualGO.transform.localPosition = Vector3.zero;
            visualGO.transform.localRotation = Quaternion.identity;
            visualGO.transform.localScale = Vector3.one;

            blastRoot = rootGO.transform;
            blastVisual = visualGO.transform;
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null)
            {
                return;
            }

            if (!Application.isPlaying)
            {
                UnityEngine.Object.DestroyImmediate(obj);
            }
            else
            {
                UnityEngine.Object.Destroy(obj);
            }
        }

        private void NotifyScaledVariantDirty()
        {
            Body componentInParent = GetComponentInParent<Body>();
            if (componentInParent == null)
            {
                return;
            }

            if (componentInParent.TryGetComponent(out Scaled scaled))
            {
                scaled.MarkHierarchyDirty();
            }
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
            bool usesPulse = UsesPulse;
            bool flag = num > 0f && (!usesPulse || IsPulseOn());
            if (visualMode == VisualMode.Blast)
            {
                if (blastRoot != null && blastRoot.gameObject.activeSelf != flag)
                {
                    blastRoot.gameObject.SetActive(flag);
                }

                if (flag && blastVisual != null)
                {
                    float num2 = Mathf.Clamp01(num);
                    blastRoot.position = transform.position;
                    blastRoot.rotation = transform.rotation;
                    blastVisual.localScale = Vector3.one * Mathf.Max(0f, num2) * blastScale;
                }

                return;
            }

            for (int i = 0; i < rootData.Count; i++)
            {
                GameObject gameObject = rootData[i].root.gameObject;
                if (gameObject.activeSelf != flag)
                {
                    gameObject.SetActive(flag);
                }
            }

            if (!flag)
            {
                return;
            }

            Vector3 val = transform.position;
            Vector3 forward = transform.forward;
            if (!IsFinite(forward) || forward.sqrMagnitude <= Mathf.Epsilon)
            {
                forward = Vector3.forward;
            }

            Vector3 zero = default(Vector3);
            for (int j = 0; j < rootData.Count; j++)
            {
                RootData value = rootData[j];
                Vector3 val2 = Vector3.Lerp(value.p.minError, value.p.maxError, num);
                if (!IsFinite(val2))
                {
                    val2 = Vector3.zero;
                }

                if (value.noise == value.generatedNoise[value.noiseIndex] * val2)
                {
                    value.noiseIndex++;
                    if (value.noiseIndex > value.generatedNoise.Length - 1)
                    {
                        value.noiseIndex = 0;
                    }
                }

                value.noise = Vector3.MoveTowards(value.noise, value.generatedNoise[value.noiseIndex] * val2, value.p.errorSpeed * value.generatedNoise.Length * PhysicsManager.deltaTime);
                if (!IsFinite(value.noise))
                {
                    value.noise = Vector3.zero;
                }

                Vector2 val3 = Vector2.Lerp(value.p.minRadius, value.p.maxRadius, num);
                float num3 = Mathf.Lerp(value.p.length.x, value.p.length.y, num);
                if (!IsFinite(val3))
                {
                    val3 = Vector2.zero;
                }

                if (!IsFinite(num3))
                {
                    num3 = 0f;
                }

                val3.x += value.noise.x;
                val3.y += value.noise.y;
                int num4 = value.segments.Length;
                float num5 = (val3.x - val3.y) / Mathf.Max(1, num4);
                value.root.position = val;
                value.root.rotation = Quaternion.LookRotation(forward, transform.up) * Quaternion.Euler(90f, 0f, 0f);
                float num6 = num3 / Mathf.Max(1, num4);
                for (int k = 0; k < num4; k++)
                {
                    float num7 = val3.x - k * num5;
                    float num8 = num6;
                    value.segments[k].position = val + forward * (k * num6 + value.p.offset);
                    value.segments[k].rotation = Quaternion.LookRotation(forward, transform.up) * Quaternion.Euler(90f, 0f, 0f);
                    zero = new Vector3(num7, num8 + value.noise.z, num7);
                    if (!IsFinite(zero))
                    {
                        zero = Vector3.zero;
                    }

                    value.segments[k].localScale = zero;
                }

                rootData[j] = value;
            }
        }

        public float GetPulsePhase()
        {
            float num = Mathf.Max(0.01f, pulsePeriod);
            double num2 = (PhysicsManager.Instance != null ? PhysicsManager.currentTime : Time.time) % num;
            if (num2 < 0.0)
            {
                num2 += num;
            }

            return (float)num2;
        }

        public bool IsPulseOn()
        {
            float num = Mathf.Max(0.01f, pulsePeriod);
            float num2 = Mathf.Clamp01(pulseDutyCycle);
            if (num2 <= 0f)
            {
                return false;
            }

            if (num2 >= 1f)
            {
                return true;
            }

            return GetPulsePhase() < num * num2;
        }

        private static bool IsFinite(float v)
        {
            if (!float.IsNaN(v))
            {
                return !float.IsInfinity(v);
            }

            return false;
        }

        private static bool IsFinite(Vector2 v)
        {
            if (IsFinite(v.x))
            {
                return IsFinite(v.y);
            }

            return false;
        }

        private static bool IsFinite(Vector3 v)
        {
            if (IsFinite(v.x) && IsFinite(v.y))
            {
                return IsFinite(v.z);
            }

            return false;
        }
    }
}
