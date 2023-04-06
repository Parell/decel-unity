using UnityEngine;

[RequireComponent(typeof(Body))]
public class Vessel : MonoBehaviour
{
    private void Start()
    {
        
    }

    private void Update()
    {
        
    }

    private void FixedUpdate()
    {
        
    }


    //private void Inputs()
    //{
    //    if (Input.GetKey(KeyCode.W))
    //    {
    //        moveInputs.z = 1;
    //    }
    //    else if (Input.GetKey(KeyCode.S))
    //    {
    //        moveInputs.z = -1;
    //    }
    //    else
    //    {
    //        moveInputs.z = 0;
    //    }

    //    if (Input.GetKey(KeyCode.D))
    //    {
    //        moveInputs.x = 1;
    //    }
    //    else if (Input.GetKey(KeyCode.A))
    //    {
    //        moveInputs.x = -1;
    //    }
    //    else
    //    {
    //        moveInputs.x = 0;
    //    }

    //    if (Input.GetKey(KeyCode.R))
    //    {
    //        moveInputs.y = 1;
    //    }
    //    else if (Input.GetKey(KeyCode.F))
    //    {
    //        moveInputs.y = -1;
    //    }
    //    else
    //    {
    //        moveInputs.y = 0;
    //    }

    //    if (Input.GetKey(KeyCode.E))
    //    {
    //        rollInputs = 1;
    //    }
    //    else if (Input.GetKey(KeyCode.Q))
    //    {
    //        rollInputs = -1;
    //    }
    //    else
    //    {
    //        rollInputs = 0;
    //    }

    //    if (Input.GetKeyDown(KeyCode.X))
    //    {
    //        retro = !retro;
    //    }

    //    if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift))
    //    {
    //        if (thrustLevel < thrustLevels.Length)
    //        {
    //            thrustLevel++;
    //        }
    //        else
    //        {
    //            thrustLevel = thrustLevels.Length;
    //        }
    //    }
    //    else if (Input.GetKeyDown(KeyCode.LeftControl) || Input.GetKeyDown(KeyCode.RightControl))
    //    {
    //        if (thrustLevel > 0)
    //        {
    //            thrustLevel--;
    //        }
    //        else
    //        {
    //            thrustLevel = 0;
    //        }
    //    }
    //}

    //private void FixedUpdate()
    //{
    //    body.AddForce(moveInputs * vesselData.thrusterForce, SimulationController.DeltaTime);

    //    if (mainEngine)
    //    {
    //        body.AddForce(Vector3.forward * vesselData.mainThrusterForce, SimulationController.DeltaTime);
    //        //vessel.BurnFuel(vessel.vesselData.mainThrusterMassFlowRate, SimulationController.Instance.deltaTime);
    //    }
    //}

    //private void HandleThrusters()
    //{
    //    foreach (Thruster thruster in thrusters)
    //    {
    //        if (thruster.mainThruster)
    //        {
    //            if (mainEngine == true)
    //            {
    //                thruster.StartThruster();
    //                continue;
    //            }
    //            else
    //            {
    //                thruster.StopThruster();
    //            }
    //        }
    //        if (thruster.force.z != 0 && !thruster.mainThruster)
    //        {
    //            if (moveInputs.z >= 0.001f && thruster.force.z >= 0.001f)
    //            {
    //                thruster.StartThruster();
    //                continue;
    //            }
    //            else if (moveInputs.z <= -0.001f && thruster.force.z <= -0.001f)
    //            {
    //                thruster.StartThruster();
    //                continue;
    //            }
    //            else
    //            {
    //                thruster.StopThruster();
    //            }
    //        }
    //        else if (thruster.force.x != 0)
    //        {
    //            if (moveInputs.x >= 0.001f && thruster.force.x <= -0.001f)
    //            {
    //                thruster.StartThruster();
    //                continue;
    //            }
    //            else if (moveInputs.x <= -0.001f && thruster.force.x >= 0.001f)
    //            {
    //                thruster.StartThruster();
    //                continue;
    //            }
    //            else
    //            {
    //                thruster.StopThruster();
    //            }
    //        }
    //        else if (thruster.force.y != 0)
    //        {
    //            if (moveInputs.y >= 0.001f && thruster.force.y >= 0.001f)
    //            {
    //                thruster.StartThruster();
    //                continue;
    //            }
    //            else if (moveInputs.y <= -0.001f && thruster.force.y <= -0.001f)
    //            {
    //                thruster.StartThruster();
    //                continue;
    //            }
    //            else
    //            {
    //                thruster.StopThruster();
    //            }
    //        }
    //    }
    //}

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