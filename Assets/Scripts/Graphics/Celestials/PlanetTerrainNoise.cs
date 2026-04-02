using UnityEngine;

namespace Decel
{
    public class PlanetTerrainNoise : MonoBehaviour
    {
        [Header("Continents")]
        [SerializeField] private float continentFrequency = 0.008f;
        [SerializeField] private float continentAmplitude = 0.035f;
        [SerializeField] private int continentOctaves = 5;

        [Header("Ridges")]
        [SerializeField] private float ridgeFrequency = 0.03f;
        [SerializeField] private float ridgeAmplitude = 0.012f;
        [SerializeField] private int ridgeOctaves = 4;

        [Header("Details")]
        [SerializeField] private float detailFrequency = 0.11f;
        [SerializeField] private float detailAmplitude = 0.004f;
        [SerializeField] private int detailOctaves = 3;

        [Header("Overall")]
        [SerializeField] private float globalOffset = 1f;
        [SerializeField] private float maxDisplacement = 0.09f;

        private FastNoiseLite continentNoise;
        private FastNoiseLite ridgeNoise;
        private FastNoiseLite detailNoise;

        private void Awake()
        {
            ConfigureNoises();
        }

        private void OnValidate()
        {
            ConfigureNoises();
        }

        public float SampleHeightMultiplier(Vector3 point)
        {
            float continents = Mathf.Max(0f, continentNoise.GetNoise(point.x, point.y, point.z)) * continentAmplitude;
            float ridges = (1f - Mathf.Abs(ridgeNoise.GetNoise(point.x, point.y, point.z))) * ridgeAmplitude;
            float details = detailNoise.GetNoise(point.x, point.y, point.z) * detailAmplitude;
            float displacement = Mathf.Clamp(continents + ridges + details, -maxDisplacement, maxDisplacement);
            return globalOffset + displacement;
        }

        private void ConfigureNoises()
        {
            continentNoise ??= new FastNoiseLite();
            ridgeNoise ??= new FastNoiseLite();
            detailNoise ??= new FastNoiseLite();

            SetupFractalNoise(continentNoise, continentFrequency, continentOctaves);
            SetupFractalNoise(ridgeNoise, ridgeFrequency, ridgeOctaves);
            SetupFractalNoise(detailNoise, detailFrequency, detailOctaves);
        }

        private void SetupFractalNoise(FastNoiseLite fastNoise, float frequency, int octaves)
        {
            fastNoise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            fastNoise.SetFractalType(FastNoiseLite.FractalType.FBm);
            fastNoise.SetFractalLacunarity(2f);
            fastNoise.SetFractalGain(0.5f);
            fastNoise.SetFractalOctaves(Mathf.Max(1, octaves));
            fastNoise.SetFrequency(Mathf.Max(0.00001f, frequency));
        }
    }
}
