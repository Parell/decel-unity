using UnityEngine;

namespace Decel
{
    public class ThrusterEffect : MonoBehaviour
    {
        [SerializeField] private GameObject[] plumeMeshs;
        [SerializeField] private GameObject lightPlumeMesh;
        [SerializeField] private int length;
        [SerializeField] private Vector2 radius;
        [SerializeField] private float slope;
        [SerializeField] private Vector3 error;
        [SerializeField] private float errorSpeed;
        private float[] generatedNoise = new float[10];

        private int noiseIndex;
        private Vector3 noise;

        private void Start()
        {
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
            if (noise == generatedNoise[noiseIndex] * error)
            {
                noiseIndex++;
                if (noiseIndex > generatedNoise.Length - 1) { noiseIndex = 0; }
            }

            noise = Vector3.MoveTowards(noise, generatedNoise[noiseIndex] * error, errorSpeed * generatedNoise.Length * Time.deltaTime);
            Vector2 randomRadius = radius + new Vector2(noise.x, noise.y);

            slope = (randomRadius.x - randomRadius.y) / plumeMeshs.Length;

            for (int i = 0; i < plumeMeshs.Length; i++)
            {
                float parentScale = 1;
                float parentScaleLength = 1;
                if (i > 0)
                {
                    parentScale = plumeMeshs[i - 1].transform.lossyScale.x;
                    parentScaleLength = plumeMeshs[i - 1].transform.lossyScale.y;
                }

                Vector3 newScale = new Vector3(1, 0, 1) * ((randomRadius.x - (i * slope)) / parentScale) + Vector3.up * ((length + noise.z) / parentScaleLength);

                plumeMeshs[i].transform.localScale = newScale;
            }

            lightPlumeMesh.transform.localScale = new Vector3(1, 0, 1) * ((randomRadius.x - slope) * 7) + Vector3.up * ((length + noise.z) * 7);
        }
    }
}
