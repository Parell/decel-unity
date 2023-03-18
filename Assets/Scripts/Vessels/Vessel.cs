using UnityEditor.Experimental.GraphView;
using UnityEngine;

public class Vessel : MonoBehaviour
{
    [SerializeField] private bool isPlayer;
    public Vector3 moveInputs;
    public Quaternion targetRotation;
    [SerializeField] private float turnSpeed = 1.5f;
    [SerializeField] private float turnMultiplier = 2;
    public bool mainburn;
    [SerializeField] private bool retroburn;
    [SerializeField] private float retroBurnAngleMargin = 10;
    [SerializeField] private float tapSpeed = 0.25f;
    private float lastTapTime = 0f;
    [SerializeField] private bool lockRotation;
    public VesselData vesselData;

    private Transform cameraTransform;

    private void Start()
    {
        cameraTransform = Camera.main.transform;
    }

    private void Update()
    {
        if (isPlayer)
        {
            Inputs();
        }

        Rotate();
    }

    private void Rotate()
    {
        var time = Time.deltaTime;
        time = Mathf.Sin(time * Mathf.PI * 0.8f);

        Vector3 direction = Vector3.zero;

        if (isPlayer)
        {
            direction = cameraTransform.TransformDirection(Vector3.forward);
        }

        if (!lockRotation) 
        {
            if (retroburn)
            {
                var oppositeRotation = Quaternion.LookRotation(-direction, Vector3.down);
                targetRotation = oppositeRotation;

                if (Quaternion.Angle(transform.rotation, oppositeRotation) < retroBurnAngleMargin)
                {
                    mainburn = true;
                }
            }
            else if (isPlayer)
            {
                targetRotation = cameraTransform.rotation;
            }
        }

        transform.rotation = Quaternion.Lerp(transform.rotation, targetRotation, time * turnSpeed * (retroburn ? turnMultiplier : 1));
    }

    private void Inputs()
    {
        if (Input.GetKey(KeyCode.W))
        {
            if (Input.GetKeyDown(KeyCode.W))
            {
                moveInputs.z = 1;

                if ((Time.time - lastTapTime) < tapSpeed)
                {
                    mainburn = true;

                    moveInputs.z = 0;
                }
                lastTapTime = Time.time;
            }
        }
        else if (Input.GetKey(KeyCode.S))
        {
            if (Input.GetKeyDown(KeyCode.S))
            {
                moveInputs.z = -1;
                if ((Time.time - lastTapTime) < tapSpeed)
                {
                    retroburn = true;

                    moveInputs.z = 0;
                }
                lastTapTime = Time.time;
            }
        }
        else
        {
            moveInputs.z = 0;
            retroburn = false;
            mainburn = false;
        }

        if (Input.GetKey(KeyCode.D))
        {
            moveInputs.x = 1;
        }
        else if (Input.GetKey(KeyCode.A))
        {
            moveInputs.x = -1;
        }
        else
        {
            moveInputs.x = 0;
        }

        if (Input.GetKey(KeyCode.R))
        {
            moveInputs.y = 1;
        }
        else if (Input.GetKey(KeyCode.F))
        {
            moveInputs.y = -1;
        }
        else
        {
            moveInputs.y = 0;
        }

        lockRotation = Input.GetKey(KeyCode.C); // cmaera resets posion on release
    }
}