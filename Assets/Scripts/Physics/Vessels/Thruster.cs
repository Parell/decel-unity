using UnityEngine;

namespace Decel
{
    public class Thruster : MonoBehaviour
    {
        public Mover mover;
        public Body body;
        public bool mainDrive;
        public Vector3 vesselDirection;
        public Vector3 direction;
        public Vector3 force;
        public Vector3 torque;
        public float forceAngle;
        public Vector3 centerOfMass;
        public Vector3 localPosition;
        public float aligned;
        public float torqueAliged;
        private bool isOn;
        private GameObject lightObject;
        private ParticleSystem particle;

        //private AudioSource audioSource;

        private void Start()
        {
            body = GetComponentInParent<Body>();
            particle = GetComponent<ParticleSystem>();


            //if (TryGetComponent<AudioSource>(out AudioSource newAudioSource))
            //{
            //    audioSource = newAudioSource;
            //}
        }

        private void Update()
        {
            vesselDirection = body.transform.forward;
            direction = transform.forward;

            force = body.transform.InverseTransformDirection(-direction) * mover.controlThruster.force;

            centerOfMass = body.rigidbody.centerOfMass;
            localPosition = centerOfMass - transform.localPosition;

            forceAngle = Vector3.Angle(force, localPosition);

            //torque = force * localPosition.magnitude * Mathf.Sin(forceAngle);

            //var campledTorque = mover.torque; //mover.torque.magnitude < torque.magnitude * 0.3f ? Vector3.zero : 

            // Dont check alignment check if out come force is simular to wanted force

            aligned = Vector3.Dot(mover.force.normalized, force.normalized);
            //torqueAliged = Vector3.Dot(campledTorque.normalized, torque.normalized);

            if (mainDrive == false)
            {
                if (aligned > 0.7f)
                {
                    StartThruster();
                }
                else
                {
                    StopThruster();
                }
            }
            if (mainDrive == true)
            {
                if (mover.mainEngine == true)
                {
                    StartThruster();

                }
                else
                {
                    StopThruster();
                }
            }

            // if (torqueAliged > 0.7f || torqueAliged < -0.7f)
            // {
            //     StartThruster();
            // }
            // else
            // {
            //     StopThruster();
            // }
        }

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
