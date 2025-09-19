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

        private void Start()
        {
            lightSource = GetComponent<Light>();
            audioSource = GetComponent<AudioSource>();
        }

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

                throttle = -1;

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
    }
}
