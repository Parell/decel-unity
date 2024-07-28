using UnityEngine;

namespace Decel
{
    public class Thruster : MonoBehaviour
    {
        public Mover mover;
        public Body body;
        public bool mainDrive;
        public Vector3 force;
        public Vector3 torque;
        public Vector3 localPosition;
        private bool isOn;
        private GameObject lightObject;
        private ParticleSystem particle;
        //private AudioSource audioSource;

        private void Start()
        {
            mover = GetComponentInParent<Mover>();
            body = GetComponentInParent<Body>();
            particle = GetComponent<ParticleSystem>();

            //if (TryGetComponent<AudioSource>(out AudioSource newAudioSource))
            //{
            //    audioSource = newAudioSource;
            //}
        }

        // private void Update()
        // {
        //     CalculateThrustEffect();
        // }

        // private void CalculateThrustEffect()
        // {
        //     force = transform.localRotation * Vector3.back * mover.controlThruster.force;
        //     localPosition = transform.localPosition - body.rigidbody.centerOfMass;
        //     torque = Vector3.Cross(force, localPosition);
        // }

        public void StartThruster()
        {
            if (!isOn)
            {
                if (lightObject)
                {
                    lightObject.SetActive(true);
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
                if (lightObject)
                {
                    lightObject.SetActive(false);
                }
                //if (audioSource)
                //{
                //    audioSource.Stop();
                //}
                particle.Stop();
                isOn = false;
            }
        }
    }
}
