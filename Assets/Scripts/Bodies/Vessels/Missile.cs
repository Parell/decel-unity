using UnityEngine;

[RequireComponent(typeof(Mover))]
public class Missile : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private float maxSpeed;
    [SerializeField] private float interceptMultiplier;
    [SerializeField] private Rigidbody targetRigidbody;
    [SerializeField] private Rigidbody rb;
    [SerializeField] private Mover mover;

    private void Start()
    {
        rb = GetComponent<Rigidbody>();
        mover = GetComponent<Mover>();
    }

    private void Update()
    {
        mover.UpdateLogic();
    }

    private void FixedUpdate()
    {
        SimplifiedPN();
        mover.FixedUpdateLogic();
    }

    void SimplifiedPN()
    {
        maxSpeed = targetRigidbody.velocity.magnitude + 30;
        Vector3 los = target.position - transform.position;

        float navigationTime = los.magnitude / maxSpeed;
        Vector3 targetRelativeInterceptPosition = los + (targetRigidbody.velocity * navigationTime);

        Vector3 desiredHeading = targetRelativeInterceptPosition.normalized;

        targetRelativeInterceptPosition *= interceptMultiplier;   //multiply the relative intercept pos so the missile will lead a bit more

        var target_rotation = Quaternion.LookRotation((target.position + targetRelativeInterceptPosition) - transform.position);
        mover.targetRotation = target_rotation;

        if (Quaternion.Angle(transform.rotation, mover.targetRotation) < 2)
        {
            mover.mainDrive = true;
            mover.moveInput.z = 0;
        }
        else
        {
            mover.mainDrive = false;
            mover.moveInput.z = 1;
        }
        rb.velocity = transform.forward * maxSpeed;
    }

    public void SetTarget(Transform targetT, Rigidbody targetRb)
    {
        target = targetT;
        targetRigidbody = targetRb;
    }

    void OnTriggerEnter(Collider collider)
    {
        Debug.Log(collider.name);
        //if (c.gameObject.CompareTag("Dummy"))
        //{
        //    Instantiate(explosionPrefab, transform.position, Quaternion.identity);
        //    Destroy(gameObject);
        //}
    }
}
