using UnityEngine;

namespace Decel
{
    public class Thruster : MonoBehaviour
    {
        public float throttle;
        public float maxThrust;
        public Vector3 position;
        public Vector3 direction;
        private Light lightSource;
        private AudioSource audioSource;

        private void Start()
        {
            lightSource = GetComponent<Light>();
            audioSource = GetComponent<AudioSource>();
        }

        private void Update()
        {
            if (throttle > 0)
            {
                transform.localScale = Vector3.one * throttle * 1;
            }
            else
            {
                transform.localScale = Vector3.zero;
            }
        }
    }
}
