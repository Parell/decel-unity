using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    [DefaultExecutionOrder(-100)]
    public class PhysicsManager : MonoBehaviour
    {
        public static PhysicsManager instance;
        [SerializeField] private double currentTime;
        [SerializeField] private int timeScale = 1;
        [SerializeField] private int loosyTimeScale = 1;
        [SerializeField] private float deltaTime = 0.01f;
        [SerializeField] private Body mainBody;
        [SerializeField] private List<Body> bodies;
        [SerializeField] private BodyData[] bodyData;
        private static float massThreshold = 1e9f;
        private float timer;

        private void Awake()
        {
            Time.fixedDeltaTime = deltaTime;
            instance = this;
            FindBodies();
        }

        private void FixedUpdate()
        {
            deltaTime = Time.deltaTime * timeScale * loosyTimeScale;

            for (int i = 0; i < timeScale; i++)
            {
                currentTime += Time.deltaTime * loosyTimeScale;
                for (int j = 0; j < bodies.Count; j++)
                {
                    bodyData[j] = bodies[j].bodyData;
                    IntegrationData integrationData = Integrate(j, bodyData, Time.deltaTime * loosyTimeScale);
                    bodies[j].bodyData.position += integrationData.position;
                    bodies[j].bodyData.velocity += integrationData.velocity;
                    bodies[j].bodyData.acceleration = integrationData.acceleration;
                }
            }

            timer += Time.deltaTime;
            while (timer >= Time.fixedDeltaTime)
            {
                timer -= Time.fixedDeltaTime;
                Physics.Simulate(Time.fixedDeltaTime);
            }
        }

        public static IntegrationData Integrate(int index, BodyData[] bodyData, float stepSize)
        {
            Vector3d NextAcceleration(Vector3d position)
            {
                Vector3d gravityAcceleration = Vector3d.zero;
                for (int i = 0; i < bodyData.Length; i++)
                {
                    if (bodyData[index].noGravity == true) { continue; }
                    if (i == index) { continue; }
                    Vector3d r1 = bodyData[i].position - position;

                    if (bodyData[i].masconData.Length > 0)
                    {
                        for (int j = 0; j < bodyData[i].masconData.Length; j++)
                        {
                            double mass = bodyData[i].masconData[j].density * bodyData[i].masconData[j].volume;
                            Vector3d r = (Vector3d)bodyData[i].masconData[j].position + bodyData[i].position - position;
                            gravityAcceleration += r.normalized * Constant.G * mass / r.sqrMagnitude;
                        }
                    }
                    else
                    {
                        if (bodyData[i].mass < massThreshold) { continue; }
                        if (r1.magnitude == 0) { continue; }
                        gravityAcceleration += r1.normalized * Constant.G * bodyData[i].mass / r1.sqrMagnitude;
                    }
                }
                return gravityAcceleration + Vector3d.zero + Vector3d.zero;
            }

            Vector3d Velocity(Vector3d position, float stepSize)
            {
                return bodyData[index].velocity + (NextAcceleration(position) * stepSize);
            }

            Vector3d Acceleration(Vector3d previousAcceleration, Vector3d velocity, float stepSize)
            {
                return previousAcceleration + (NextAcceleration(bodyData[index].position + (velocity * stepSize)) * stepSize);
            }

            Vector3d k1, k2, k3, k4, position, velocity, previousAcceleration;
            {
                previousAcceleration = NextAcceleration(bodyData[index].position);

                k1 = Acceleration(previousAcceleration, bodyData[index].velocity, 0);
                k2 = Acceleration(previousAcceleration, bodyData[index].velocity + (stepSize * 0.5f * k1), stepSize * 0.5f);
                k3 = Acceleration(previousAcceleration, bodyData[index].velocity + (stepSize * 0.5f * k2), stepSize * 0.5f);
                k4 = Acceleration(previousAcceleration, bodyData[index].velocity + (stepSize * -k3), stepSize);

                velocity = stepSize / 6 * (k1 + (2 * k2) + (2 * k3) + k4);

                k1 = Velocity(bodyData[index].position, 0);
                k2 = Velocity(bodyData[index].position + (stepSize * 0.5f * k1), stepSize * 0.5f);
                k3 = Velocity(bodyData[index].position + (stepSize * 0.5f * k2), stepSize * 0.5f);
                k4 = Velocity(bodyData[index].position + (stepSize * -k3), stepSize);

                position = stepSize / 6 * (k1 + (2 * k2) + (2 * k3) + k4);

                return new IntegrationData(position, velocity, previousAcceleration);
            }
        }

        public void AddBody(Body body)
        {
            bodies.Add(body);
            UpdateIndexes();
        }

        public void AddBody(Body body, Vector3d position, Vector3d velocity)
        {
            body.bodyData.position = position;

            if (body.lowPhysics == true)
            {
                body._rigidbody.velocity = (Vector3)velocity;
            }
            else
            {
                body.bodyData.velocity = velocity;
            }
            bodies.Add(body);
            UpdateIndexes();
        }

        public void RemoveBody(Body body, bool destroyObject)
        {
            if (destroyObject)
            {
                if (body.scaledTransform != null)
                {
                    Destroy(body.scaledTransform.gameObject);
                }
                Destroy(body.gameObject);
            }

            bodies.Remove(body);
            UpdateIndexes();
        }

        public void RemoveBodyAt(int index, bool destroyObject)
        {
            if (destroyObject)
            {
                if (bodies[index].scaledTransform != null)
                {
                    Destroy(bodies[index].scaledTransform.gameObject);
                }
                Destroy(bodies[index].gameObject);
            }

            bodies.RemoveAt(index);
            UpdateIndexes();
        }

        public void CreateBody(GameObject newObject, float mass, Vector3d position, Vector3d velocity)
        {
            Body body = Instantiate(newObject).AddComponent<Body>();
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

        public static Body MainBody
        {
            get { return instance.mainBody; }
            set { instance.mainBody = value; }
        }

        public class IntegrationData
        {
            public Vector3d position;
            public Vector3d velocity;
            public Vector3d acceleration;

            public IntegrationData(Vector3d position, Vector3d velocity, Vector3d acceleration)
            {
                this.position = position;
                this.velocity = velocity;
                this.acceleration = acceleration;
            }
        }
    }
}
