using UnityEngine;

public class Thruster : MonoBehaviour
{
    private GameObject lightObject;
    private ParticleSystem particle;
    public bool mainDrive;
    private bool isOn;
    public float thrusterForwardAngle;
    public float thrusterBackwardAngle;
    public float thrusterLeftAngle;
    public float thrusterRightAngle;
    public float thrusterDownAngle;
    public float thrusterUpAngle;

    private void Start()
    {
        particle = GetComponent<ParticleSystem>();
    }

    public void StartThruster()
    {
        if (!isOn)
        {
            if (lightObject)
            {
                lightObject.SetActive(true);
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
            particle.Stop();
            isOn = false;
        }
    }
}