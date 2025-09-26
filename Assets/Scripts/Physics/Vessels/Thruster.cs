using UnityEngine;

namespace Decel
{
    public class Thruster : MonoBehaviour
    {
        [Range(0, 1)] public float throttle;
        public bool mainEngine;
        public Vector3 force;
        public Vector3 torque;
        private bool toggle;
        private Light lightSource;
        private AudioSource audioSource;

        [SerializeField] private GameObject[] plumeMeshs;
        [SerializeField] private GameObject lightPlumeMesh;
        [SerializeField] private Vector2 length;
        [SerializeField] private Vector2 minRadius;
        [SerializeField] private Vector2 maxRadius;
        [SerializeField] private Vector3 minError;
        [SerializeField] private Vector3 maxError;
        [SerializeField] private float errorSpeed;
        private float[] generatedNoise = new float[10];

        private int noiseIndex;
        private Vector3 noise;


        public void StopThruster()
        {
            if (toggle)
            {
                if (lightSource)
                {
                    lightSource.enabled = false;
                }

                if (audioSource)
                {
                    audioSource.Stop();
                }

                //throttle = -1;

                toggle = false;
            }
        }

        public void SetThrottle(float value)
        {
            if (!toggle)
            {
                if (lightSource)
                {
                    lightSource.enabled = true;
                }

                if (audioSource)
                {
                    audioSource.Play();
                }

                throttle = value;

                toggle = true;
            }
        }

        private void Start()
        {
            lightSource = GetComponent<Light>();
            audioSource = GetComponent<AudioSource>();

            FastNoiseLite noise = new FastNoiseLite();
            noise.SetNoiseType(FastNoiseLite.NoiseType.Perlin);

            float ratio = 2 * Mathf.PI / generatedNoise.Length;
            for (int i = 0; i < generatedNoise.Length; i++)
            {
                float x = 10 * Mathf.Cos(ratio * (i + 1));
                float y = 10 * Mathf.Sin(ratio * (i + 1));

                generatedNoise[i] = noise.GetNoise(x, y);
            }
        }

        private void Update()
        {
            var currentError = Vector3.Lerp(minError, maxError, throttle);
            var currentRadius = Vector2.Lerp(minRadius, maxRadius, throttle);
            var currentLength = Mathf.Lerp(length.x, length.y, throttle);
            var slope = (currentRadius.x - currentRadius.y) / plumeMeshs.Length;

            if (noise == generatedNoise[noiseIndex] * currentError)
            {
                noiseIndex++;
                if (noiseIndex > generatedNoise.Length - 1) { noiseIndex = 0; }
            }

            noise = Vector3.MoveTowards(noise, generatedNoise[noiseIndex] * currentError, errorSpeed * generatedNoise.Length * PhysicsManager.deltaTime);
            currentRadius.x += noise.x;
            currentRadius.y += noise.y;

            for (int i = 0; i < plumeMeshs.Length; i++)
            {
                float parentScale = 1;
                float parentScaleLength = 1;
                if (i > 0)
                {
                    parentScale = plumeMeshs[i - 1].transform.lossyScale.x;
                    parentScaleLength = plumeMeshs[i - 1].transform.lossyScale.y;
                }

                Vector3 newScale = new Vector3(1, 0, 1) * ((currentRadius.x - (i * slope)) / parentScale) + Vector3.up * ((currentLength + noise.z) / parentScaleLength);

                plumeMeshs[i].transform.localScale = newScale;
            }

            lightPlumeMesh.transform.localScale = new Vector3(1, 0, 1) * ((currentRadius.x - slope) * 7) + Vector3.up * ((currentLength + noise.z) * 7);

            if (throttle == 0)
            {
                for (int i = 0; i < plumeMeshs.Length; i++)
                {
                    plumeMeshs[i].SetActive(false);
                }
                lightPlumeMesh.SetActive(false);
            }
            else
            {
                for (int i = 0; i < plumeMeshs.Length; i++)
                {
                    plumeMeshs[i].SetActive(true);
                }
                lightPlumeMesh.SetActive(true);
            }
        }
    }
}
