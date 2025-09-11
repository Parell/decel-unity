using UnityEngine;

namespace Decel
{
    public class Thruster : MonoBehaviour
    {
        public Mover mover;
        public Body body;
        public bool mainEngine;
        public Vector3 force;
        public Vector3 torque;
        private bool isOn;
        [SerializeField] private GameObject lightSource;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private bool useShake;
        [SerializeField] private PerlinShake.Parameters shakeParams;
        private ParticleSystem particle;
        private ParticleSystem.MinMaxCurve particleData;
        private float maxStartSpeed;

        private void Start()
        {
            mover = GetComponentInParent<Mover>();
            body = GetComponentInParent<Body>();
            particle = GetComponent<ParticleSystem>();
            particleData = particle.main.startSpeed;
            maxStartSpeed = particleData.constant;

            if (TryGetComponent(out AudioSource _audioSource))
            {
                audioSource = _audioSource;
            }
        }

        public void StopThruster()
        {
            if (isOn)
            {
                if (lightSource)
                {
                    lightSource.SetActive(false);
                }
                //if (audioSource)
                //{
                //    audioSource.Stop();
                //}
                if (useShake)
                {
                    CameraShaker.Shake(new PerlinShake(shakeParams, 1));
                }
                particle.Stop();
                isOn = false;
            }
        }

        public void SetThrottle(float throttle)
        {
            if (!isOn)
            {
                if (lightSource)
                {
                    lightSource.SetActive(true);
                }
                //if (audioSource)
                //{
                //    audioSource.Play();
                //}
                if (useShake)
                {
                    CameraShaker.Shake(new PerlinShake(shakeParams, 1));
                }

                particleData.constant = maxStartSpeed * throttle * PhysicsManager.timeScale;
                particle.Play();
                isOn = true;
            }
        }
    }
}
