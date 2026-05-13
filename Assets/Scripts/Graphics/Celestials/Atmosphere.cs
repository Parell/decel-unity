using UnityEngine;

namespace Decel
{
    public class Atmosphere : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float topAltitude = 100000f;
        [SerializeField, Min(0f)] private float surfaceDensity = 1.225f;
        [SerializeField, Min(0.01f)] private float densityScaleHeight = 8000f;
        [SerializeField] private Vector3 windVelocity = Vector3.zero;

        private Celestial celestial;
        private Body body;

        public float TopAltitude => topAltitude;

        private void Awake()
        {
            CacheReferences();
        }

        private void OnEnable()
        {
            CacheReferences();
        }

        private void OnValidate()
        {
            topAltitude = Mathf.Max(0f, topAltitude);
            surfaceDensity = Mathf.Max(0f, surfaceDensity);
            densityScaleHeight = Mathf.Max(0.01f, densityScaleHeight);
        }

        public float GetAltitude(Vector3d worldPosition)
        {
            CacheReferences();

            if (body == null)
            {
                return float.PositiveInfinity;
            }

            Vector3d relativePosition = worldPosition - body.bodyData.position;
            float surfaceRadius = celestial != null ? Mathf.Max(0f, celestial.radius) : Mathf.Max(0f, body.bodyData.size);
            return Mathf.Max(0f, (float)relativePosition.magnitude - surfaceRadius);
        }

        public float GetDensity(float altitude)
        {
            if (altitude < 0f || altitude > topAltitude)
            {
                return 0f;
            }

            return surfaceDensity * Mathf.Exp(-altitude / densityScaleHeight);
        }

        public float GetDensity(Vector3d worldPosition)
        {
            return GetDensity(GetAltitude(worldPosition));
        }

        public Vector3 GetVelocityAtPosition(Vector3d worldPosition)
        {
            CacheReferences();

            if (body == null)
            {
                return Vector3.zero;
            }

            Vector3d relativePosition = worldPosition - body.bodyData.position;
            Vector3 rotationalVelocity = Vector3.Cross(body.bodyData.angularVelocity, (Vector3)relativePosition);
            return (Vector3)body.bodyData.velocity + rotationalVelocity + windVelocity;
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
    }
}
