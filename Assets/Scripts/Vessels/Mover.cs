using UnityEngine;

[RequireComponent(typeof(Vessel), typeof(Body))]
public class Mover : MonoBehaviour
{
    [SerializeField] private Thruster[] thrusters;
    private Vessel vessel;
    private Body body;

    private void OnEnable()
    {
        vessel = GetComponent<Vessel>();
        body = GetComponent<Body>();

        thrusters = GetComponentsInChildren<Thruster>();
    }

    private void Update()
    {
        HandleThrusters();
    }

    private void FixedUpdate()
    {
        body.AddForce(vessel.moveInputs * vessel.vesselData.thrusterForce, PhysicsController.DeltaTime);

        if (vessel.mainburn)
        {
            body.AddForce(Vector3.forward * vessel.vesselData.mainThrusterForce, PhysicsController.DeltaTime);
            //vessel.BurnFuel(vessel.vesselData.mainThrusterMassFlowRate, SimulationController.Instance.deltaTime);
        }
    }

    private void HandleThrusters()
    {
        foreach (Thruster thruster in thrusters)
        {
            if (thruster.mainThruster)
            {
                if (vessel.mainburn == true)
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
                if (vessel.moveInputs.z >= 0.001f && thruster.force.z >= 0.001f)
                {
                    thruster.StartThruster();
                    continue;
                }
                else if (vessel.moveInputs.z <= -0.001f && thruster.force.z <= -0.001f)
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
                if (vessel.moveInputs.x >= 0.001f && thruster.force.x <= -0.001f)
                {
                    thruster.StartThruster();
                    continue;
                }
                else if (vessel.moveInputs.x <= -0.001f && thruster.force.x >= 0.001f)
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
                if (vessel.moveInputs.y >= 0.001f && thruster.force.y >= 0.001f)
                {
                    thruster.StartThruster();
                    continue;
                }
                else if (vessel.moveInputs.y <= -0.001f && thruster.force.y <= -0.001f)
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