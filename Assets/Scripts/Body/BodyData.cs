using UnityEngine;

[System.Serializable]
public class BodyData
{
    public int index;
    public double mass;
    public Vector3d position;
    public Vector3d velocity;
    public Vector3d acceleration;
    public Vector3d absolutePosition;
    public Vector3d absoluteVelocity;
    public ManuverData[] manuverData;
    public float masconDistance;
    public MasconData[] masconData;
    public Body parentBody;
    public Vector3d relitiveVelocity;

    public BodyData()
    {
    }

    public BodyData(int index, double mass, Vector3d position, 
        Vector3d velocity, float masconDistance, MasconData[] masconData)
    {
        this.index = index;
        this.mass = mass;
        this.position = position;
        this.velocity = velocity;
        this.masconDistance = masconDistance;
        this.masconData = masconData;
    }
}
