using UnityEngine;

public class Spinner : MonoBehaviour
{
    [SerializeField] private Vector3 rotations;

    private void Update()
    {
        transform.Rotate(rotations * Time.deltaTime); 
    }
}
