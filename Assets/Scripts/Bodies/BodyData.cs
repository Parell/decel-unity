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
    public double masconDistance;
    public MasconData[] masconData;

    public BodyData(int index, double mass, Vector3d position, Vector3d velocity)
    {
        this.index = index;
        this.mass = mass;
        this.position = position;
        this.velocity = velocity;
    }
}
