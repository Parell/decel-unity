using UnityEngine;

public class Rotate : MonoBehaviour
{
    [SerializeField] private Vector3 rotationPerSecond;

    private void Update()
    {
        transform.Rotate(rotationPerSecond * Time.deltaTime);
    }
}
