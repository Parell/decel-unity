using System;
using System.Collections.Generic;
using UnityEngine;

public class PhysicsController : MonoBehaviour
{
    public static PhysicsController Instance;

    [SerializeField] private double currentTime;
    [SerializeField] private int timeScale = 1;
    [SerializeField] private float deltaTime = 0.001f;
    private List<Body> bodies;
    private BodyData[] bodyData;

    private void Awake()
    {
        Instance = this;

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

                var data = Constants.Integrate(j, bodyData, Time.deltaTime);

                bodies[j].bodyData.position += data.Item1;
                bodies[j].bodyData.velocity += data.Item2;
            }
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

    public static string ConvertTimeToString(double time)
    {
        long timeCode = Convert.ToInt64(time);

        int years = (int)(timeCode / 31536000);
        int days = (int)(timeCode / 86400) % (31536000 / 86400);
        int hours = (int)(timeCode / 3600) % (86400 / 3600);
        int minutes = (int)(timeCode / 60) % 60;
        int seconds = (int)(timeCode % 60);

        return years.ToString("D3") + "y " + days.ToString("D3") + "d " + hours.ToString("D2") + ":" + minutes.ToString("D2") + ":" + seconds.ToString("D2");
    }

    public void IncreaseTimeScale()
    {
        timeScale++;
    }

    public void DecreaseTimeScale()
    {
        timeScale--;
    }

    public static List<Body> Bodies
    {
        get { return Instance.bodies; }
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
