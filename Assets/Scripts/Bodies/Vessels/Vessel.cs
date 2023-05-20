using UnityEngine;

[RequireComponent(typeof(Mover))]
public class Vessel : MonoBehaviour
{
    [SerializeField] private bool controllable;
    [SerializeField] private bool retroMode;
    [SerializeField] private bool mainDrive;
    private Quaternion targetRotation;
    private Transform cameraTransform;
    private Mover mover;

    private void Start()
    {
        mover = GetComponent<Mover>();
        cameraTransform = Camera.main.transform;
    }

    private void Update()
    {
        HandleInputs();
        mover.targetRotation = targetRotation;
        mover.UpdateLogic();
    }

    private void FixedUpdate()
    {
        mover.FixedUpdateLogic();
    }

    private void HandleInputs()
    {
        if (!controllable) { return; }

        if (Input.GetKey(KeyCode.Mouse1))
        {
            if (retroMode)
            {
                targetRotation = Quaternion.LookRotation
                    (cameraTransform.TransformDirection(Vector3.back), Vector3.up);
            }
            else { targetRotation = cameraTransform.rotation; }
        }

        if (Input.GetKey(KeyCode.D)) { mover.moveInput.x = 1; }
        else if (Input.GetKey(KeyCode.A)) { mover.moveInput.x = -1; }
        else { mover.moveInput.x = 0; }

        if (Input.GetKey(KeyCode.R)) { mover.moveInput.y = 1; }
        else if (Input.GetKey(KeyCode.F)) { mover.moveInput.y = -1; }
        else { mover.moveInput.y = 0; }

        if (Input.GetKey(KeyCode.W)) { mover.moveInput.z = 1; }
        else if (Input.GetKey(KeyCode.S)) { mover.moveInput.z = -1; }
        else { mover.moveInput.z = 0; }

        if (Input.GetKeyDown(KeyCode.LeftShift))
        {
            mainDrive = !mainDrive;

            mover.mainDrive = mainDrive;
        }

        if (Input.GetKeyDown(KeyCode.X))
        {
            retroMode = !retroMode;
        }
    }
}
