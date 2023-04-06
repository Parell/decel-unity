using UnityEngine;

[System.Serializable]
public class VesselData
{
    public float turnSpeed = 1.5f;
    public float turnMultiplier = 2;
    public double totalMass;
    public double emptyMass;
    public float thrusterForce;
    public float mainThrusterForce;
    public double thrusterIsp;
    public double mainThrusterIsp;
    public double thrusterMassFlowRate;
    public double mainThrusterMassFlowRate;

    public void Calculate()
    {
        thrusterForce = (float)(thrusterMassFlowRate * thrusterIsp * 9.81f);
        mainThrusterForce = (float)(mainThrusterMassFlowRate * mainThrusterIsp * 9.81f);
    }
}
