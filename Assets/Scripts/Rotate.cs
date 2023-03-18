using UnityEngine;

public class Rotate : MonoBehaviour
{
    [SerializeField] Vector3 rotate;

    private void Update()
    {
        transform.Rotate(rotate * Time.deltaTime);
    }
}
