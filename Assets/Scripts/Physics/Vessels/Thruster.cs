using UnityEngine;

namespace Decel
{
    public class Thruster : MonoBehaviour
    {
        public float throttle;
        public float maxThrust;
        public Vector3 posBody;
        public Vector3 dirBody;
        private bool toggle;
        private Light lightSource;
        private AudioSource audioSource;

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
        }

        private void Update()
        {
            if (throttle > 0)
            {
                transform.localScale = Vector3.one;
            }
            else
            {
                transform.localScale = Vector3.zero;
            }
        }
    }
}
