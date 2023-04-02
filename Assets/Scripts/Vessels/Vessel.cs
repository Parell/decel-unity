using UnityEngine;

[RequireComponent(typeof(Body))]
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
    public Vector3 localVelocity;
    public VesselData vesselData;
    [SerializeField] private Thruster[] thrusters;

    private Transform cameraTransform;
    private Body body;

    private void Start()
    {
        cameraTransform = Camera.main.transform;
        body = GetComponent<Body>();
        thrusters = GetComponentsInChildren<Thruster>();
    }

    private void Update()
    {
        localVelocity = transform.InverseTransformDirection((Vector3)body.bodyData.velocity);

        if (isPlayer)
        {
            Inputs();
        }

        Rotate();
        HandleThrusters();
    }

    private void Rotate()
    {
        var time = SimulationController.DeltaTime;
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

    private void FixedUpdate()
    {
        body.AddForce(moveInputs * vesselData.thrusterForce, SimulationController.DeltaTime);

        if (mainburn)
        {
            body.AddForce(Vector3.forward * vesselData.mainThrusterForce, SimulationController.DeltaTime);
            //vessel.BurnFuel(vessel.vesselData.mainThrusterMassFlowRate, SimulationController.Instance.deltaTime);
        }
    }

    private void HandleThrusters()
    {
        foreach (Thruster thruster in thrusters)
        {
            if (thruster.mainThruster)
            {
                if (mainburn == true)
                {
                    thruster.StartThruster();
                    continue;
                }
                else
                {
                    thruster.StopThruster();
                }
            }
            if (thruster.force.z != 0 && !thruster.mainThruster)
            {
                if (moveInputs.z >= 0.001f && thruster.force.z >= 0.001f)
                {
                    thruster.StartThruster();
                    continue;
                }
                else if (moveInputs.z <= -0.001f && thruster.force.z <= -0.001f)
                {
                    thruster.StartThruster();
                    continue;
                }
                else
                {
                    thruster.StopThruster();
                }
            }
            else if (thruster.force.x != 0)
            {
                if (moveInputs.x >= 0.001f && thruster.force.x <= -0.001f)
                {
                    thruster.StartThruster();
                    continue;
                }
                else if (moveInputs.x <= -0.001f && thruster.force.x >= 0.001f)
                {
                    thruster.StartThruster();
                    continue;
                }
                else
                {
                    thruster.StopThruster();
                }
            }
            else if (thruster.force.y != 0)
            {
                if (moveInputs.y >= 0.001f && thruster.force.y >= 0.001f)
                {
                    thruster.StartThruster();
                    continue;
                }
                else if (moveInputs.y <= -0.001f && thruster.force.y <= -0.001f)
                {
                    thruster.StartThruster();
                    continue;
                }
                else
                {
                    thruster.StopThruster();
                }
            }
        }
    }

    //public Hashtable torques;
    //public Hashtable forces;

    //void Start()
    //{
    //    torques = new Hashtable();
    //    forces = new Hashtable();
    //}

    //public void AddTorque(string identifier, Vector3 torque)
    //{
    //    if (torques.ContainsKey(identifier)) return;
    //    torques.Add(identifier, torque);
    //}

    //public void RemoveTorque(string identifier)
    //{
    //    if (!torques.ContainsKey(identifier)) return;
    //    torques.Remove(identifier);
    //}

    //public void AddForce(string identifier, Vector3 force)
    //{
    //    if (forces.ContainsKey(identifier)) return;
    //    forces.Add(identifier, force);
    //}

    //public void RemoveForce(string identifier)
    //{
    //    if (!forces.ContainsKey(identifier)) return;
    //    forces.Remove(identifier);
    //}

    //void HandleTorques()
    //{
    //    foreach (DictionaryEntry entry in torques)
    //    {
    //        Vector3 torque = (Vector3)entry.Value;
    //        //rigidbody.AddRelativeTorque(torque.normalized);
    //    }
    //}

    //void HandleForces()
    //{
    //    foreach (DictionaryEntry entry in forces)
    //    {
    //        Vector3 force = (Vector3)entry.Value;
    //        //rigidbody.AddRelativeForce(force);
    //    }
    //}
}