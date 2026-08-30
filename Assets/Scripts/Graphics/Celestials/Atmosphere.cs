using UnityEngine;

namespace Decel
{
    // CPU representation of the atmospheric model from:
    // S. Hillaire, "A Scalable and Production Ready Sky and Atmosphere
    // Rendering Technique", EGSR 2020.
    public class Atmosphere : MonoBehaviour
    {
        private const int MaxRayMarchSamples = 256;

        [SerializeField, Min(0f)] private float topAltitude = 100000f;
        [SerializeField, Min(0f)] private float surfaceDensity = 1.225f;
        [SerializeField, Min(0.01f)] private float densityScaleHeight = 8000f;
        [SerializeField] private Vector3 windVelocity = Vector3.zero;

        [Header("Scattering coefficients (m^-1 at sea level)")]
        [SerializeField] private Vector3 rayleighScattering = new Vector3(5.8e-6f, 13.5e-6f, 33.1e-6f);
        [SerializeField] private Vector3 mieScattering = new Vector3(3.996e-6f, 3.996e-6f, 3.996e-6f);
        [SerializeField] private Vector3 mieAbsorption = new Vector3(4.40e-6f, 4.40e-6f, 4.40e-6f);
        [SerializeField] private Vector3 ozoneAbsorption = new Vector3(0.65e-6f, 1.881e-6f, 0.085e-6f);
        [SerializeField, Min(0.01f)] private float rayleighScaleHeight = 8000f;
        [SerializeField, Min(0.01f)] private float mieScaleHeight = 1200f;
        [SerializeField, Min(0f)] private float ozoneLayerCenter = 25000f;
        [SerializeField, Min(0.01f)] private float ozoneLayerHalfWidth = 15000f;
        [SerializeField, Range(-0.999f, 0.999f)] private float mieAnisotropy = 0.8f;
        [SerializeField, Min(1)] private int defaultViewSamples = 32;
        [SerializeField, Min(1)] private int defaultLightSamples = 8;

        private Celestial celestial;
        private Body body;

        public float TopAltitude => topAltitude;

        private void Awake() { CacheReferences(); }
        private void OnEnable() { CacheReferences(); }

        private void OnValidate()
        {
            SanitizeConfiguration();
            topAltitude = SanitizeNonNegative(topAltitude);
            surfaceDensity = SanitizeNonNegative(surfaceDensity);
            densityScaleHeight = SanitizePositive(densityScaleHeight);
            rayleighScaleHeight = SanitizePositive(rayleighScaleHeight);
            mieScaleHeight = SanitizePositive(mieScaleHeight);
            ozoneLayerCenter = SanitizeNonNegative(ozoneLayerCenter);
            ozoneLayerHalfWidth = SanitizePositive(ozoneLayerHalfWidth);
            defaultViewSamples = Mathf.Max(1, defaultViewSamples);
            defaultLightSamples = Mathf.Max(1, defaultLightSamples);
        }

        public float GetAltitude(Vector3d worldPosition)
        {
            CacheReferences();
            if (body == null) return float.PositiveInfinity;
            Vector3d relativePosition = worldPosition - body.bodyData.position;
            float surfaceRadius = celestial != null ? Mathf.Max(0f, celestial.radius) : Mathf.Max(0f, body.bodyData.size);
            return Mathf.Max(0f, (float)relativePosition.magnitude - surfaceRadius);
        }

        // Legacy mass-density API retained for aerodynamics.
        public float GetDensity(float altitude)
        {
            if (altitude < 0f || altitude > topAltitude) return 0f;
            return surfaceDensity * Mathf.Exp(-altitude / densityScaleHeight);
        }

        public float GetDensity(Vector3d worldPosition) { return GetDensity(GetAltitude(worldPosition)); }

        public Vector3 GetVelocityAtPosition(Vector3d worldPosition)
        {
            CacheReferences();
            if (body == null) return Vector3.zero;
            Vector3d relativePosition = worldPosition - body.bodyData.position;
            Vector3 rotationalVelocity = Vector3.Cross(body.bodyData.angularVelocity, (Vector3)relativePosition);
            return (Vector3)body.bodyData.velocity + rotationalVelocity + windVelocity;
        }

        public float GetRayleighDensity(Vector3d worldPosition)
        {
            float altitude = GetAltitude(worldPosition);
            return altitude >= 0f && altitude <= topAltitude ? Mathf.Exp(-altitude / rayleighScaleHeight) : 0f;
        }

        public float GetMieDensity(Vector3d worldPosition)
        {
            float altitude = GetAltitude(worldPosition);
            return altitude >= 0f && altitude <= topAltitude ? Mathf.Exp(-altitude / mieScaleHeight) : 0f;
        }

        // Compact piecewise-linear ozone density profile used by the model.
        public float GetOzoneDensity(Vector3d worldPosition)
        {
            float altitude = GetAltitude(worldPosition);
            if (altitude < 0f || altitude > topAltitude) return 0f;
            return Mathf.Clamp01(1f - Mathf.Abs(altitude - ozoneLayerCenter) / ozoneLayerHalfWidth);
        }

        public Vector3 GetScatteringCoefficient(Vector3d worldPosition)
        {
            float altitude = GetAltitude(worldPosition);
            if (altitude < 0f || altitude > topAltitude) return Vector3.zero;
            return rayleighScattering * GetRayleighDensity(worldPosition) + mieScattering * GetMieDensity(worldPosition);
        }

        public Vector3 GetExtinctionCoefficient(Vector3d worldPosition)
        {
            float altitude = GetAltitude(worldPosition);
            if (altitude < 0f || altitude > topAltitude) return Vector3.zero;
            return rayleighScattering * GetRayleighDensity(worldPosition)
                 + (mieScattering + mieAbsorption) * GetMieDensity(worldPosition)
                 + ozoneAbsorption * GetOzoneDensity(worldPosition);
        }

        public bool TryGetAtmosphereSegment(Vector3d worldPosition, Vector3 direction, out float start, out float end)
        {
            return TryGetAtmosphereSegment(worldPosition, direction, out start, out end, out _);
        }

        private bool TryGetAtmosphereSegment(Vector3d worldPosition, Vector3 direction,
            out float start, out float end, out bool groundOccluded)
        {
            start = end = 0f;
            groundOccluded = false;
            CacheReferences();
            if (body == null || topAltitude <= 0f || !IsFinite(direction) || direction.sqrMagnitude < 1e-12f) return false;
            float ground = GetSurfaceRadius();
            float top = ground + topAltitude;
            Vector3d origin = worldPosition - body.bodyData.position;
            direction.Normalize();
            if (origin.sqrMagnitude < (double)ground * ground) return false;
            if (!RaySphere(origin, direction, top, out double near, out double far) || far <= 0d) return false;
            double segmentStart = System.Math.Max(0d, near);
            double segmentEnd = far;
            if (RaySphere(origin, direction, ground, out double groundNear, out _)
                && groundNear > segmentStart)
            {
                segmentEnd = System.Math.Min(segmentEnd, groundNear);
                groundOccluded = true;
            }
            start = (float)segmentStart;
            end = (float)segmentEnd;
            return end > start;
        }

        public Vector3 GetOpticalDepth(Vector3d worldPosition, Vector3 direction, float distance, int sampleCount = -1)
        {
            if (float.IsNaN(distance) || float.IsInfinity(distance) || distance <= 0f) return Vector3.zero;
            if (!TryGetAtmosphereSegment(worldPosition, direction, out float start, out float end)) return Vector3.zero;
            // distance is the ray parameter measured from the supplied origin.
            // This matters when the origin is outside the atmosphere and the
            // shell entry point is therefore greater than zero.
            end = Mathf.Min(end, Mathf.Max(0f, distance));
            if (end <= start) return Vector3.zero;
            int count = ClampSampleCount(sampleCount > 0 ? sampleCount : defaultLightSamples);
            Vector3 opticalDepth = Vector3.zero;
            float step = (end - start) / count;
            Vector3 ray = direction.normalized;
            for (int i = 0; i < count; i++)
            {
                float t = start + (i + 0.5f) * step;
                opticalDepth += GetExtinctionCoefficient(worldPosition + (Vector3d)(ray * t)) * step;
            }
            return opticalDepth;
        }

        public Vector3 GetTransmittance(Vector3d worldPosition, Vector3 direction, float distance, int sampleCount = -1)
        {
            Vector3 tau = GetOpticalDepth(worldPosition, direction, distance, sampleCount);
            return new Vector3(Mathf.Exp(-tau.x), Mathf.Exp(-tau.y), Mathf.Exp(-tau.z));
        }

        public Vector3 GetTransmittanceToAtmosphere(Vector3d worldPosition, Vector3 direction, int sampleCount = -1)
        {
            if (!TryGetAtmosphereSegment(worldPosition, direction, out float start, out float end, out bool groundOccluded)) return Vector3.one;
            if (groundOccluded) return Vector3.zero;
            return GetTransmittance(worldPosition + (Vector3d)(direction.normalized * start), direction, end - start, sampleCount);
        }

        public Vector3 GetSingleScattering(Vector3d worldPosition, Vector3 viewDirection, Vector3 lightDirection,
            Vector3 lightRadiance, int viewSamples = -1, int lightSamples = -1)
        {
            if (!IsFinite(lightRadiance) || lightRadiance.x < 0f || lightRadiance.y < 0f || lightRadiance.z < 0f
                || !IsFinite(viewDirection) || !IsFinite(lightDirection)) return Vector3.zero;
            if (!TryGetAtmosphereSegment(worldPosition, viewDirection, out float start, out float end)) return Vector3.zero;
            int count = ClampSampleCount(viewSamples > 0 ? viewSamples : defaultViewSamples);
            Vector3 view = viewDirection.normalized;
            Vector3 light = lightDirection.normalized;
            float cos = Vector3.Dot(view, light);
            float phaseRayleigh = 3f / (16f * Mathf.PI) * (1f + cos * cos);
            float g = mieAnisotropy;
            float mieDenominator = Mathf.Pow(1f + g * g - 2f * g * cos, 1.5f);
            float phaseMie = 3f / (8f * Mathf.PI) * ((1f - g * g) * (1f + cos * cos))
                / ((2f + g * g) * mieDenominator);
            Vector3 result = Vector3.zero;
            float step = (end - start) / count;
            for (int i = 0; i < count; i++)
            {
                float t = start + (i + 0.5f) * step;
                Vector3d sample = worldPosition + (Vector3d)(view * t);
                Vector3 viewT = GetTransmittance(worldPosition, view, t, lightSamples);
                Vector3 lightT = GetTransmittanceToAtmosphere(sample, light, lightSamples);
                Vector3 rayleighPart = rayleighScattering * GetRayleighDensity(sample) * phaseRayleigh;
                Vector3 miePart = mieScattering * GetMieDensity(sample) * phaseMie;
                result += Vector3.Scale(Vector3.Scale(viewT, lightT), rayleighPart + miePart) * step;
            }
            return Vector3.Scale(result, lightRadiance);
        }

        private float GetSurfaceRadius() { return celestial != null ? Mathf.Max(0f, celestial.radius) : Mathf.Max(0f, body.bodyData.size); }

        private static bool RaySphere(Vector3d origin, Vector3 direction, double radius, out double near, out double far)
        {
            double b = origin.x * direction.x + origin.y * direction.y + origin.z * direction.z;
            double c = origin.sqrMagnitude - radius * radius;
            double discriminant = b * b - c;
            if (discriminant < 0d) { near = far = 0d; return false; }
            double root = System.Math.Sqrt(discriminant);
            near = -b - root;
            far = -b + root;
            return true;
        }

        private static int ClampSampleCount(int count) { return Mathf.Clamp(count, 1, MaxRayMarchSamples); }

        private void SanitizeConfiguration()
        {
            rayleighScattering = ClampFiniteNonNegative(rayleighScattering);
            mieScattering = ClampFiniteNonNegative(mieScattering);
            mieAbsorption = ClampFiniteNonNegative(mieAbsorption);
            ozoneAbsorption = ClampFiniteNonNegative(ozoneAbsorption);
            if (!IsFinite(windVelocity)) windVelocity = Vector3.zero;
            mieAnisotropy = Mathf.Clamp(mieAnisotropy, -0.999f, 0.999f);
        }

        private static Vector3 ClampFiniteNonNegative(Vector3 value)
        {
            return new Vector3(Sanitize(value.x), Sanitize(value.y), Sanitize(value.z));
        }

        private static float Sanitize(float value) { return float.IsNaN(value) || float.IsInfinity(value) ? 0f : Mathf.Max(0f, value); }
        private static float SanitizeNonNegative(float value) { return Sanitize(value); }
        private static float SanitizePositive(float value) { return float.IsNaN(value) || float.IsInfinity(value) ? 0.01f : Mathf.Max(0.01f, value); }
        private static bool IsFinite(Vector3 value) { return !float.IsNaN(value.x) && !float.IsInfinity(value.x) && !float.IsNaN(value.y) && !float.IsInfinity(value.y) && !float.IsNaN(value.z) && !float.IsInfinity(value.z); }

        private void CacheReferences()
        {
            if (celestial == null) celestial = GetComponent<Celestial>();
            if (body == null) body = GetComponent<Body>();
        }
    }
}
