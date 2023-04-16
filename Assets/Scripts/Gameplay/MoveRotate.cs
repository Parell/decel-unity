using UnityEngine;

public class MoveRotate : MonoBehaviour
{
    [SerializeField] private Vector3 moveAmount;
    [SerializeField] private Vector3 rotateAmount;

    private void Update()
    {
        transform.Translate(moveAmount * Time.deltaTime);
        transform.Rotate(rotateAmount * Time.deltaTime);
    }
}
