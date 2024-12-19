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

        public void StartThruster()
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
                particle.Play();
                isOn = true;

                // body.rigidbody.AddTorque(torque);
                // body.AddForce(transform.TransformVector(force));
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

                particleData.constant = maxStartSpeed * throttle * PhysicsManager.timeScale;
                particle.Play();
                isOn = true;
            }
        }
    }
}
