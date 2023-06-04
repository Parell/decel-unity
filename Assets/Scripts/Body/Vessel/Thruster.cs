using UnityEngine;

public class Thruster : MonoBehaviour
{
    public bool mainDrive;
    public float forwardAngle;
    public float backwardAngle;
    public float leftAngle;
    public float thrusterRightAngle;
    public float thrusterDownAngle;
    public float thrusterUpAngle;
    public float thrusterVerticalPosition;
    private bool isOn;
    private GameObject lightObject;
    private ParticleSystem particle;
    private AudioSource audioSource;

    private void Start()
    {
        particle = GetComponent<ParticleSystem>();
        if (TryGetComponent<AudioSource>(out AudioSource newAudioSource))
        {
            audioSource = newAudioSource;
        }
    }

    public void StartThruster()
    {
        if (!isOn)
        {
            if (lightObject)
            {
                lightObject.SetActive(true);
            }
            if (audioSource)
            {
                audioSource.Play();
            }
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
            if (audioSource)
            {
                audioSource.Stop();
            }
            particle.Stop();
            isOn = false;
        }
    }
}