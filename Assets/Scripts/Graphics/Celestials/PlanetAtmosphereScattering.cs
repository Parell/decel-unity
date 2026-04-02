using UnityEngine;
using UnityEngine.Rendering;

namespace Decel
{
    [ExecuteAlways]
    public class PlanetAtmosphereScattering : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Celestial celestial;
        [SerializeField] private MeshFilter sourceMeshFilter;
        [SerializeField] private Shader atmosphereShader;

        [Header("Atmosphere Shape")]
        [SerializeField, Min(0.01f)] private float planetRadius = 1000f;
        [SerializeField, Min(0.02f)] private float atmosphereRadius = 1080f;

        [Header("Scattering Coefficients")]
        [SerializeField] private Vector3 rayleighScattering = new Vector3(5.8e-6f, 1.35e-5f, 3.31e-5f);
        [SerializeField] private Vector3 mieScattering = new Vector3(2.1e-5f, 2.1e-5f, 2.1e-5f);
        [SerializeField] private Vector3 absorptionExtinction = new Vector3(0.00065f, 0.00188f, 0.00008f);
        [SerializeField, Range(0f, 0.999f)] private float miePhaseG = 0.8f;

        [Header("Density")]
        [SerializeField, Min(0.01f)] private float rayleighScaleHeight = 8000f;
        [SerializeField, Min(0.01f)] private float mieScaleHeight = 1200f;

        [Header("Quality")]
        [SerializeField, Range(4, 64)] private int primarySteps = 24;
        [SerializeField, Range(2, 24)] private int lightSteps = 8;

        [Header("Appearance")]
        [SerializeField, Min(0f)] private float sunIntensity = 20f;
        [SerializeField, Min(0f)] private float exposure = 1f;
        [SerializeField, Min(0f)] private float alphaMultiplier = 2f;

        private const string AtmosphereName = "Atmosphere";

        private Transform atmosphereTransform;
        private MeshFilter atmosphereMeshFilter;
        private MeshRenderer atmosphereRenderer;
        private Material atmosphereMaterial;

        private void OnEnable()
        {
            RefreshAtmosphere();
        }

        private void OnValidate()
        {
            primarySteps = Mathf.Max(1, primarySteps);
            lightSteps = Mathf.Max(1, lightSteps);
            atmosphereRadius = Mathf.Max(atmosphereRadius, planetRadius + 0.01f);
            RefreshAtmosphere();
        }

        private void LateUpdate()
        {
            SyncMaterialProperties();
        }

        private void OnDisable()
        {
            if (atmosphereMaterial == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(atmosphereMaterial);
            }
            else
            {
                DestroyImmediate(atmosphereMaterial);
            }

            atmosphereMaterial = null;
        }

        private void RefreshAtmosphere()
        {
            ResolveReferences();
            EnsureAtmosphereObject();
            SyncMaterialProperties();
        }

        private void ResolveReferences()
        {
            if (celestial == null)
            {
                celestial = GetComponent<Celestial>();
            }

            if (sourceMeshFilter == null)
            {
                sourceMeshFilter = GetComponentInChildren<MeshFilter>();
            }

            if (atmosphereShader == null)
            {
                atmosphereShader = Shader.Find("Decel/PlanetAtmosphereScattering");
            }

            if (celestial == null)
            {
                return;
            }

            planetRadius = Mathf.Max(0.01f, celestial.radius);
            atmosphereRadius = Mathf.Max(atmosphereRadius, planetRadius + 0.01f);
        }

        private void EnsureAtmosphereObject()
        {
            if (atmosphereShader == null)
            {
                return;
            }

            if (atmosphereTransform == null)
            {
                atmosphereTransform = transform.Find(AtmosphereName);
                if (atmosphereTransform == null)
                {
                    GameObject atmosphereObject = new GameObject(AtmosphereName);
                    atmosphereTransform = atmosphereObject.transform;
                    atmosphereTransform.SetParent(transform, false);
                }

                atmosphereMeshFilter = GetOrAddComponent<MeshFilter>(atmosphereTransform.gameObject);
                atmosphereRenderer = GetOrAddComponent<MeshRenderer>(atmosphereTransform.gameObject);
            }

            if (sourceMeshFilter != null)
            {
                atmosphereMeshFilter.sharedMesh = sourceMeshFilter.sharedMesh;
            }

            if (atmosphereMaterial == null)
            {
                atmosphereMaterial = new Material(atmosphereShader) { name = "Planet Atmosphere (Runtime)" };
            }

            atmosphereRenderer.sharedMaterial = atmosphereMaterial;
            atmosphereRenderer.shadowCastingMode = ShadowCastingMode.Off;
            atmosphereRenderer.receiveShadows = false;
            atmosphereRenderer.lightProbeUsage = LightProbeUsage.Off;
            atmosphereRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

            float normalizedScale = atmosphereRadius / Mathf.Max(planetRadius, 0.0001f);
            atmosphereTransform.localPosition = Vector3.zero;
            atmosphereTransform.localRotation = Quaternion.identity;
            atmosphereTransform.localScale = Vector3.one * normalizedScale;
        }

        private void SyncMaterialProperties()
        {
            if (atmosphereMaterial == null)
            {
                return;
            }

            Vector3 sunDirection = RenderSettings.sun != null ? -RenderSettings.sun.transform.forward.normalized : Vector3.up;
            atmosphereMaterial.SetVector("_PlanetCenter", transform.position);
            atmosphereMaterial.SetFloat("_PlanetRadius", planetRadius);
            atmosphereMaterial.SetFloat("_AtmosphereRadius", atmosphereRadius);
            atmosphereMaterial.SetVector("_RayleighScattering", rayleighScattering);
            atmosphereMaterial.SetVector("_MieScattering", mieScattering);
            atmosphereMaterial.SetVector("_AbsorptionExtinction", absorptionExtinction);
            atmosphereMaterial.SetFloat("_MieG", miePhaseG);
            atmosphereMaterial.SetFloat("_RayleighScaleHeight", rayleighScaleHeight);
            atmosphereMaterial.SetFloat("_MieScaleHeight", mieScaleHeight);
            atmosphereMaterial.SetInt("_PrimarySteps", primarySteps);
            atmosphereMaterial.SetInt("_LightSteps", lightSteps);
            atmosphereMaterial.SetFloat("_SunIntensity", sunIntensity);
            atmosphereMaterial.SetFloat("_Exposure", exposure);
            atmosphereMaterial.SetFloat("_AlphaMultiplier", alphaMultiplier);
            atmosphereMaterial.SetVector("_SunDirection", sunDirection);
        }

        private static T GetOrAddComponent<T>(GameObject target) where T : Component
        {
            T component = target.GetComponent<T>();
            if (component == null)
            {
                component = target.AddComponent<T>();
            }

            return component;
        }
    }
}
