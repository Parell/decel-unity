using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class PhysicsManager : MonoBehaviour
{
    public static PhysicsManager instance;
    [SerializeField] private float startYear = 2400;
    [SerializeField] private double currentTime;
    [SerializeField] private int timeScale = 1;
    [SerializeField] private float deltaTime = 0.01f;
    private List<Body> bodies;
    private BodyData[] bodyData;

    private void Awake()
    {
        instance = this;

        var startYearToSeconds = startYear * 31536000d;
        currentTime = startYearToSeconds;

        FindBodies();
        Time.fixedDeltaTime = deltaTime;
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
                bodies[j].bodyData.acceleration = data.Item3;
            }
        }
    }

    public static (Vector3d, Vector3d, Vector3d) Integrate(int index, BodyData[] bodyData, float stepSize)
    {
        Vector3d NextAcceleration(Vector3d position)
        {
            var acceleration = Vector3d.zero;
            double mass;
            for (int i = 0; i < bodyData.Length; i++)
            {
                if (i == index) { continue; }
                var r1 = bodyData[i].position - position;

                if (bodyData[i].masconData.Length > 0 && r1.magnitude < bodyData[i].masconDistance)
                {
                    //https://www.researchgate.net/publication/312383591_Comparing_the_Computational_Efficiency_of_Polyhedral_and_Mascon_Gravity_Models
                    for (int j = 0; j < bodyData[i].masconData.Length; j++)
                    {
                        mass = bodyData[i].masconData[j].density * bodyData[i].masconData[j].volume;
                        var r = (Vector3d)bodyData[i].masconData[j].position + bodyData[i].position - position;
                        acceleration += r.normalized * Constant.G * mass / r.sqrMagnitude;
                    }
                }
                else
                {
                    if (bodyData[i].mass < 100000000) { continue; }
                    if (r1.magnitude == 0) { continue; }
                    acceleration += r1.normalized * Constant.G * bodyData[i].mass / r1.sqrMagnitude;
                }
            }
            //Drag
            //https://courses.lumenlearning.com/suny-physics/chapter/5-2-drag-forces/
            //var airVelocity = bodyData.Velocity - parentBody;

            //if (i is a celestial with an atmosphere) then 
            // q = airVelocity.normalized * ((density * (airVelocity.sqrMagnitude)) / 0.5f );
            //acceleration += dragCoefficent * area * q;

            //SRP
            //http://www.ub.edu/wai/wp-content/uploads/2021/07/congress_presentation.pdf
            //acceleration += psrp (1 - ps) Area / mass * r.normalized;

            return acceleration;
        }

        Vector3d Velocity(Vector3d position, float stepSize)
        {
            return bodyData[index].velocity + NextAcceleration(position) * stepSize;
        }

        Vector3d Acceleration(Vector3d previousAcceleration, Vector3d velocity, float stepSize)
        {
            return previousAcceleration + NextAcceleration(bodyData[index].position + velocity * stepSize) * stepSize;
        }

        Vector3d k1, k2, k3, k4, position, velocity, previousAcceleration;
        {
            previousAcceleration = NextAcceleration(bodyData[index].position);

            k1 = Acceleration(previousAcceleration, bodyData[index].velocity, 0);
            k2 = Acceleration(previousAcceleration, bodyData[index].velocity + stepSize * 0.5f * k1, stepSize * 0.5f);
            k3 = Acceleration(previousAcceleration, bodyData[index].velocity + stepSize * 0.5f * k2, stepSize * 0.5f);
            k4 = Acceleration(previousAcceleration, bodyData[index].velocity + stepSize * -k3, stepSize);

            velocity = stepSize / 6 * (k1 + 2 * k2 + 2 * k3 + k4);

            k1 = Velocity(bodyData[index].position, 0);
            k2 = Velocity(bodyData[index].position + stepSize * 0.5f * k1, stepSize * 0.5f);
            k3 = Velocity(bodyData[index].position + stepSize * 0.5f * k2, stepSize * 0.5f);
            k4 = Velocity(bodyData[index].position + stepSize * -k3, stepSize);

            position = stepSize / 6 * (k1 + 2 * k2 + 2 * k3 + k4);

            return (position, velocity, previousAcceleration);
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

    public static List<Body> Bodies
    {
        get { return instance.bodies; }
    }


    public static BodyData[] BodyData
    {
        get { return instance.bodyData; }
    }

    public static double CurrentTime
    {
        get { return instance.currentTime; }
    }

    public static float DeltaTime
    {
        get { return instance.deltaTime; }
    }

    public static int TimeScale
    {
        get { return instance.timeScale; }
        set { instance.timeScale = value; }
    }
}
