using System.Collections.Generic;
using UnityEngine;

public class SimulationController : MonoBehaviour
{
    public static SimulationController Instance;
    [SerializeField] private double currentTime;
    [SerializeField] private int timeScale = 1;
    [SerializeField] private float deltaTime = 0.001f;
    public List<Body> bodies;
    private BodyData[] bodyData;

    public void Start()
    {
        if (Instance == null) { Instance = this; }
        else { DestroyImmediate(Instance); }

        Time.fixedDeltaTime = deltaTime;
        FindBodies();
    }

    private void FixedUpdate()
    {
        deltaTime = Time.deltaTime * timeScale;

        for (int i = 0; i < timeScale; i++)
        {
            currentTime += Time.deltaTime;

            for (int j = 0; j < bodies.Count; j++)
            {
                bodyData[j] = bodies[j].bodyData;

                var data = Integrate(j, bodyData, Time.deltaTime);

                bodies[j].bodyData.position += data.Item1;
                bodies[j].bodyData.velocity += data.Item2;
            }
        }
    }

    private (Vector3d, Vector3d) Integrate(int index, BodyData[] bodyData, float stepSize)
    {
        Vector3d Gravity(Vector3d position)
        {
            var acceleration = Vector3d.zero;

            for (int i = 0; i < bodyData.Length; i++)
            {
                if (i == index) { continue; }

                var r = bodyData[i].position - position;

                acceleration += r * (Constants.G * bodyData[i].mass) / Mathd.Pow(r.magnitude, 3);
            }

            return acceleration;
        }

        Vector3d Velocity(Vector3d position, float stepSize)
        {
            return bodyData[index].velocity + Gravity(position) * stepSize;
        }

        Vector3d Acceleration(Vector3d velocity, float stepSize)
        {
            return Gravity(bodyData[index].position) + Gravity(bodyData[index].position + velocity * stepSize) * stepSize;
        }

        Vector3d k1, k2, k3, k4, position, velocity;
        {
            k1 = Acceleration(bodyData[index].velocity, 0);
            k2 = Acceleration(bodyData[index].velocity + stepSize * 0.5f * k1, stepSize * 0.5f);
            k3 = Acceleration(bodyData[index].velocity + stepSize * 0.5f * k2, stepSize * 0.5f);
            k4 = Acceleration(bodyData[index].velocity + stepSize * -k3, stepSize);

            velocity = stepSize / 6 * (k1 + 2 * k2 + 2 * k3 + k4);
        }
        {
            k1 = Velocity(bodyData[index].position, 0);
            k2 = Velocity(bodyData[index].position + stepSize * 0.5f * k1, stepSize * 0.5f);
            k3 = Velocity(bodyData[index].position + stepSize * 0.5f * k2, stepSize * 0.5f);
            k4 = Velocity(bodyData[index].position + stepSize * -k3, stepSize);

            position = stepSize / 6 * (k1 + 2 * k2 + 2 * k3 + k4);

            return (position, velocity);
        }
    }

    public void AddBody(Body body)
    {
        bodies.Add(body);

        UpdateIndexes();
    }

    public void RemoveBody(Body body, bool destroyObject)
    {
        if (destroyObject)
        {
            Destroy(body.gameObject);
        }

        bodies.Remove(body);

        UpdateIndexes();
    }

    public void RemoveBodyAt(int index, bool destroyObject)
    {
        if (destroyObject)
        {
            Destroy(bodies[index].gameObject);
        }

        bodies.RemoveAt(index);

        UpdateIndexes();
    }

    public void CreateBody(GameObject newObject, float mass, Vector3d position, Vector3d velocity)
    {
        var body = Instantiate(newObject).AddComponent<Body>();
        body.bodyData.mass = mass;
        body.bodyData.position = position;
        body.bodyData.velocity = velocity;

        AddBody(body);
    }

    public void FindBodies()
    {
        bodies = FindObjectsOfType<Body>().ToList();
        UpdateIndexes();
    }

    public void UpdateIndexes()
    {
        bodyData = new BodyData[bodies.Count];

        for (int i = 0; i < bodies.Count; i++)
        {
            bodies[i].bodyData.index = i;

            bodyData[i] = bodies[i].bodyData;
        }
    }

    public static double CurrentTime
    {
        get { return Instance.currentTime; }
    }

    public static float DeltaTime
    {
        get { return Instance.deltaTime; }
    }

    public static int TimeScale
    {
        get { return Instance.timeScale; }
        set { Instance.timeScale = value; }
    }
}