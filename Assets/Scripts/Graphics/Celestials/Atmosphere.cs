using UnityEngine;

namespace Decel
{
    // Small single-scattering atmosphere. The LUT contains integrals of the
    // two dimensionless density profiles, so scattering colours can change
    // without rebuilding it.
    [ExecuteAlways]
    [RequireComponent(typeof(Renderer))]
    public class Atmosphere : MonoBehaviour
    {
        private const int LutWidth = 128;
        private const int LutHeight = 32;

        [SerializeField] private ComputeShader transmittanceCompute;
        [SerializeField] private Material atmosphereMaterial;
        [SerializeField, Min(0f)] private float topAltitude = 100000f;
        [SerializeField, Min(0.01f)] private float rayleighScaleHeight = 8000f;
        [SerializeField, Min(0.01f)] private float mieScaleHeight = 1200f;
        [SerializeField, Range(-0.999f, 0.999f)] private float mieAnisotropy = 0.8f;
        [SerializeField] private Vector3 rayleighScattering = new Vector3(5.8e-6f, 13.5e-6f, 33.1e-6f);
        [SerializeField] private Vector3 mieScattering = new Vector3(3.996e-6f, 3.996e-6f, 3.996e-6f);
        [SerializeField] private Vector3 mieAbsorption = new Vector3(4.4e-6f, 4.4e-6f, 4.4e-6f);
        [SerializeField] private Vector3 sunDirection = new Vector3(0f, 1f, 0f);
        [SerializeField] private Color sunRadiance = new Color(20f, 20f, 20f, 1f);
        [SerializeField, Range(8, 16)] private int viewSamples = 12;
        [SerializeField] private float exposure = 1f;

        private RenderTexture opticalDepthLut;
        private Material runtimeMaterial;
        private bool lutDirty = true;
        private int kernel = -1;

        public float TopAltitude => topAltitude;

        private void OnEnable() { lutDirty = true; Setup(); }
        private void OnDisable() { ReleaseLut(); if (runtimeMaterial != null) DestroyImmediate(runtimeMaterial); runtimeMaterial = null; }
        private void OnValidate() { topAltitude = Mathf.Max(0f, topAltitude); rayleighScaleHeight = Mathf.Max(.01f, rayleighScaleHeight); mieScaleHeight = Mathf.Max(.01f, mieScaleHeight); mieAnisotropy = Mathf.Clamp(mieAnisotropy, -.999f, .999f); lutDirty = true; }

        private void Update()
        {
            Setup();
            if (lutDirty) GenerateLut();
            UploadFrameConstants();
        }

        private void Setup()
        {
            if (atmosphereMaterial == null)
            {
                Renderer renderer = GetComponent<Renderer>();
                if (renderer != null) atmosphereMaterial = renderer.sharedMaterial;
            }
            if (atmosphereMaterial != null && runtimeMaterial == null)
            {
                runtimeMaterial = new Material(atmosphereMaterial) { hideFlags = HideFlags.HideAndDontSave };
                GetComponent<Renderer>().sharedMaterial = runtimeMaterial;
            }
            if (opticalDepthLut == null)
            {
                opticalDepthLut = new RenderTexture(LutWidth, LutHeight, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
                { enableRandomWrite = true, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "Atmosphere Optical Depth LUT" };
                opticalDepthLut.Create();
                lutDirty = true;
            }
            if (transmittanceCompute != null && kernel < 0) kernel = transmittanceCompute.FindKernel("Generate");
        }

        private void GenerateLut()
        {
            if (transmittanceCompute == null || opticalDepthLut == null || kernel < 0) return;
            float radius = GetGroundRadius();
            transmittanceCompute.SetTexture(kernel, "_OpticalDepthLut", opticalDepthLut);
            transmittanceCompute.SetFloats("_Planet", radius, radius + topAltitude);
            transmittanceCompute.SetFloats("_ScaleHeights", rayleighScaleHeight, mieScaleHeight);
            transmittanceCompute.Dispatch(kernel, (LutWidth + 7) / 8, (LutHeight + 7) / 8, 1);
            lutDirty = false;
        }

        private void UploadFrameConstants()
        {
            if (runtimeMaterial == null) return;
            runtimeMaterial.SetVector("_PlanetCenter", transform.position);
            runtimeMaterial.SetFloat("_GroundRadius", GetGroundRadius());
            runtimeMaterial.SetFloat("_AtmosphereHeight", topAltitude);
            runtimeMaterial.SetVector("_SunDirection", sunDirection.normalized);
            runtimeMaterial.SetColor("_SunRadiance", sunRadiance);
            runtimeMaterial.SetVector("_RayleighScattering", rayleighScattering);
            runtimeMaterial.SetVector("_MieScattering", mieScattering);
            runtimeMaterial.SetVector("_MieAbsorption", mieAbsorption);
            runtimeMaterial.SetFloat("_RayleighScaleHeight", rayleighScaleHeight);
            runtimeMaterial.SetFloat("_MieScaleHeight", mieScaleHeight);
            runtimeMaterial.SetFloat("_MieAnisotropy", mieAnisotropy);
            runtimeMaterial.SetFloat("_ViewSamples", viewSamples);
            runtimeMaterial.SetFloat("_Exposure", Mathf.Max(0f, exposure));
            runtimeMaterial.SetTexture("_OpticalDepthLut", opticalDepthLut);
        }

        private float GetGroundRadius()
        {
            Celestial celestial = GetComponent<Celestial>();
            Body body = GetComponent<Body>();
            return celestial != null ? Mathf.Max(0f, celestial.radius) : body != null ? Mathf.Max(0f, body.bodyData.size) : 1f;
        }

        private void ReleaseLut()
        {
            if (opticalDepthLut == null) return;
            opticalDepthLut.Release();
            DestroyImmediate(opticalDepthLut);
            opticalDepthLut = null;
        }

        // Analytic intersection shared by CPU callers and the shader equation.
        public static bool RaySphere(Vector3 origin, Vector3 direction, float radius, out float nearHit, out float farHit)
        {
            float b = Vector3.Dot(origin, direction), c = Vector3.Dot(origin, origin) - radius * radius, d = b * b - c;
            if (d < 0f) { nearHit = farHit = 0f; return false; }
            float root = Mathf.Sqrt(d); nearHit = -b - root; farHit = -b + root; return true;
        }
    }
}
