using UnityEngine;

public class Missile : MonoBehaviour
{
    [SerializeField] private Mover target;
    private Vector3 predictedPosition;
    private Mover mover;

    private void Start()
    {
        mover = GetComponent<Mover>();
    }

    private void FixedUpdate()
    {
        mover.mainEngine = true;

        float distance = Vector3.Distance(target._rigidbody.position, mover._rigidbody.position);

        float predictedSpeed = mover._rigidbody.velocity.magnitude + mover.acceleration.magnitude * Mathf.Sqrt(2 * distance / mover.acceleration.magnitude);
        float timeToImpact = distance / predictedSpeed;

        predictedPosition = target._rigidbody.position + target._rigidbody.velocity * timeToImpact + (0.5f * -target.acceleration * (timeToImpact * timeToImpact));

        Vector3 relitivePosition = predictedPosition - transform.position;
        mover.targetRotation = Quaternion.LookRotation(relitivePosition, transform.up);
    }

    private void OnCollisionEnter(Collision collision)
    {
        //if (_explosionPrefab) Instantiate(_explosionPrefab, transform.position, Quaternion.identity);
        //if (collision.transform.TryGetComponent<IExplode>(out var ex)) ex.Explode();

        //Destroy(gameObject);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawLine(transform.position, predictedPosition); 
    }
}
