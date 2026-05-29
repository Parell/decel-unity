using System;
using UnityEngine;

namespace Decel
{
    [CreateAssetMenu(fileName = "ThrusterConfig", menuName = "Decel/Thruster Config")]
    public class ThrusterConfig : ScriptableObject
    {
        [Serializable]
        public class Layer
        {
            public GameObject segmentPrefab;
            public Material thrusterMaterial;
            public Color[] colors;
            public float offset;
            public Vector2 length;
            public Vector2 minRadius;
            public Vector2 maxRadius;
            public Vector3 minError;
            public Vector3 maxError;
            public float errorSpeed = 10f;
            public int noiseSamples = 10;
        }

        [SerializeField] private Layer[] layers = new Layer[0];
        [SerializeField][Min(0.01f)] private float pulsePeriod = 0.5f;

        [SerializeField][Range(0f, 1f)] private float pulseDutyCycle = 1f;

        public Layer[] Layers
        {
            get { return layers; }
        }

        public float PulsePeriod
        {
            get { return pulsePeriod; }
        }

        public float PulseDutyCycle
        {
            get { return pulseDutyCycle; }
        }
    }
}
