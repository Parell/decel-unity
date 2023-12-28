using System.Collections;
using System.Collections.Generic;
using Unity.Jobs;
using UnityEngine;

namespace Decel
{
    public class PhysicsManager : MonoBehaviour
    {
        public static PhysicsManager Instance;
        [SerializeField] private Body mainBody;
        [SerializeField] private float deltaTime = 1f / 10;
        [SerializeField] private double currentTime;
        [SerializeField] private int timeScale = 1;
        private List<Body> bodies;
        [SerializeField] private List<BodyData> bodyData;
        [SerializeField] private bool aboutToCollide;
        [SerializeField] private int velocityThreshold;
        [SerializeField] private Vector3d velocityFrame;
        [SerializeField] private int positionThreshold;
        [SerializeField] private Vector3d positionFrame;
        [SerializeField] private bool physicsStates;
        [SerializeField] private int physicsRange = 10000;

        private void Awake()
        {
            Instance = this;
            Time.fixedDeltaTime = deltaTime;
            FindBodies();
        }

        private void FixedUpdate()
        {
            Physics.Simulate(Time.fixedDeltaTime);

            deltaTime = Time.fixedDeltaTime;

            for (int i = 0; i < timeScale; i++)
            {
                currentTime += deltaTime;
                for (int j = 0; j < bodies.Count; j++)
                {
                    if (physicsStates)
                    {
                        if (!bodies[j].celestial && (mainBody.bodyData.position - bodies[j].bodyData.position).magnitude < physicsRange)
                        {
                            if (bodies[j].bodyData.landed)
                            {
                                bodies[j].bodyData.landedLock = false;

                                var position = bodies[j].bodyData.landedBody.bodyData.position - bodies[j].bodyData.position;

                                var radius = Mathd.Sqrt(position.x * position.x + position.y * position.y + position.z * position.z);
                                var longitude = Mathd.Acos(position.z / radius);
                                var latitude = position.y * Mathd.Acos(position.x / Mathd.Sqrt(position.x * position.x + position.y * position.y));

                                bodies[j].bodyData.coordinates = new Vector3d(longitude, latitude, radius);
                            }

                            if (bodies[j].highPhysics)
                            {
                                bodies[j].PhysicsMode(false);
                            }
                        }
                        else
                        {
                            if (bodies[j].bodyData.landed)
                            {
                                bodies[j].bodyData.landedLock = true;
                                var coordinates = bodies[j].bodyData.coordinates;

                                var x = coordinates.z * Mathd.Sin(coordinates.x) * Mathd.Cos(coordinates.y);
                                var y = coordinates.z * Mathd.Sin(coordinates.x) * Mathd.Sin(coordinates.y);
                                var z = coordinates.z * Mathd.Cos(coordinates.x);

                                bodies[j].bodyData.position = new Vector3d(x, y, z) + bodies[j].bodyData.landedBody.bodyData.position;
                            }

                            if (bodyData[j].landedLock)
                            {
                                bodies[j].rigidbody.MovePosition((Vector3)bodyData[j].position);
                            }

                            if (!bodies[j].highPhysics)
                            {
                                bodies[j].PhysicsMode(true);
                            }
                        }
                    }

                    if (bodies[j].bodyData.landedLock) { continue; }

                    UpdateVelocityFrame();
                    UpdatePositionFrame();

                    var next = Integrate(j, bodyData, deltaTime);
                    bodyData[j].position += next.position;
                    bodyData[j].velocity += next.velocity;
                    bodyData[j].acceleration = next.acceleration;

                    if (bodies[j].highPhysics)
                    {
                        bodies[j].rigidbody.MovePosition((Vector3)bodyData[j].position);
                        var nextRotation = IntegrateRotatation(bodies[j].rigidbody.rotation,
                        bodyData[j].angularVelocity, deltaTime);
                        bodies[j].rigidbody.MoveRotation(nextRotation);
                    }
                    else
                    {
                        bodyData[j].position = (Vector3d)bodies[j].rigidbody.position;
                        bodyData[j].velocity = (Vector3d)bodies[j].rigidbody.velocity;
                        bodyData[j].angularVelocity = bodies[j].rigidbody.angularVelocity;
                        bodies[j].rigidbody.AddForce((Vector3)bodyData[j].acceleration, ForceMode.Acceleration);
                    }

                    // if (bodies[j].scaledTransform)
                    // {
                    //     //var newPosition = (bodies[k].rigidbody.position + (Vector3)OriginManager.LocalOrigin) * Constant.SCALE - (Vector3)OriginManager.ScaledOrigin;
                    //     //bodies[k].scaledTransform.SetPositionAndRotation(newPosition, bodies[k].rigidbody.rotation);
                    // }
                }
            }
        }

        private void UpdateVelocityFrame()
        {
            var relitiveVelocity = mainBody.highPhysics ? mainBody.bodyData.velocity
            : (Vector3d)mainBody.rigidbody.velocity;

            if (relitiveVelocity.magnitude >= velocityThreshold && !aboutToCollide)
            {
                for (int i = 0; i < bodies.Count; i++)
                {
                    if (i == mainBody.bodyData.index) { continue; }
                    if (bodies[i].highPhysics == false)
                    {
                        bodies[i].rigidbody.velocity -= (Vector3)relitiveVelocity;
                    }
                    else
                    {
                        bodies[i].bodyData.velocity -= relitiveVelocity;
                    }
                }

                velocityFrame += relitiveVelocity;
                mainBody.rigidbody.velocity = Vector3.zero;
                mainBody.bodyData.velocity = Vector3d.zero;
            }
        }

        private void UpdatePositionFrame()
        {
            var relitivePosition = mainBody.rigidbody.position;

            if (relitivePosition.magnitude >= positionThreshold)
            {
                for (int i = 0; i < bodies.Count; i++)
                {
                    if (i == mainBody.bodyData.index) { continue; }

                    bodies[i].bodyData.position = (Vector3d)(bodies[i].rigidbody.position - relitivePosition);
                    bodies[i].rigidbody.MovePosition(bodies[i].rigidbody.position - relitivePosition);
                }

                positionFrame += (Vector3d)relitivePosition;
                mainBody.bodyData.position = Vector3d.zero;
                mainBody.rigidbody.MovePosition(Vector3.zero);
            }
        }

        private (Vector3d position, Vector3d velocity, Vector3d acceleration) Integrate(int index, List<BodyData> bodyData, float deltaTime)
        {
            Vector3d NextAcceleration(Vector3d position)
            {
                Vector3d gravityAcceleration = Vector3d.zero;
                for (int i = 0; i < bodyData.Count; i++)
                {
                    if (i == index) { continue; }
                    Vector3d r1 = bodyData[i].position - position;

                    if (r1.magnitude == 0) { continue; }
                    if (bodyData[i].mass < 1e9) { continue; }
                    gravityAcceleration += r1.normalized * Constant.G * bodyData[i].mass / r1.sqrMagnitude;
                }
                return gravityAcceleration;
            }

            Vector3d Velocity(Vector3d position, float deltaTime)
            {
                return bodyData[index].velocity + (NextAcceleration(position) * deltaTime);
            }

            Vector3d Acceleration(Vector3d acceleration, Vector3d velocity, float deltaTime)
            {
                return acceleration + (NextAcceleration(bodyData[index].position + (velocity * deltaTime)) * deltaTime);
            }

            Vector3d k1, k2, k3, k4, position, velocity, acceleration;
            {
                acceleration = NextAcceleration(bodyData[index].position);
                k1 = Acceleration(acceleration, bodyData[index].velocity, 0);
                k2 = Acceleration(acceleration, bodyData[index].velocity + (deltaTime * 0.5f * k1), deltaTime * 0.5f);
                k3 = Acceleration(acceleration, bodyData[index].velocity + (deltaTime * 0.5f * k2), deltaTime * 0.5f);
                k4 = Acceleration(acceleration, bodyData[index].velocity + (deltaTime * -k3), deltaTime);
                velocity = deltaTime / 6 * (k1 + (2 * k2) + (2 * k3) + k4);
                k1 = Velocity(bodyData[index].position, 0);
                k2 = Velocity(bodyData[index].position + (deltaTime * 0.5f * k1), deltaTime * 0.5f);
                k3 = Velocity(bodyData[index].position + (deltaTime * 0.5f * k2), deltaTime * 0.5f);
                k4 = Velocity(bodyData[index].position + (deltaTime * -k3), deltaTime);
                position = deltaTime / 6 * (k1 + (2 * k2) + (2 * k3) + k4);
                return (position, velocity, acceleration);
            }
        }

        private Quaternion IntegrateRotatation(Quaternion rotation, Vector3 angularVelocity, float deltaTime)
        {
            Vector3 deltaAngularVelocity = angularVelocity * deltaTime;
            float magnitude = deltaAngularVelocity.magnitude;
            if (magnitude < 1e-6f) { return rotation; }

            float half = 0.5f * magnitude;
            float sin = Mathf.Sin(half);
            float cos = Mathf.Cos(half);
            Quaternion quaternion = new Quaternion(deltaAngularVelocity.x * sin, deltaAngularVelocity.y * sin, deltaAngularVelocity.z * sin, magnitude * cos);

            quaternion *= rotation;
            quaternion.Normalize();
            return quaternion;
        }

        // public static double MassOfSphere(float surfaceGravity, float radius)
        // {
        //     return surfaceGravity * (radius * radius) / Constant.G;
        // }

        // public static Bounds LocalBounds(Transform transform)
        // {
        //     Transform parent = transform.Find("Visuals");
        //     Bounds bounds = new Bounds(parent.position, Vector3.zero);
        //     Renderer[] renderers = parent.GetComponentsInChildren<Renderer>();
        //     foreach (Renderer renderer in renderers)
        //     {
        //         if (renderer.gameObject.activeSelf == false) { continue; }
        //         Bounds nextBounds = renderer.bounds;
        //         Vector3 min = parent.TransformPoint(nextBounds.center - nextBounds.extents);
        //         Vector3 max = parent.TransformPoint(nextBounds.center + nextBounds.extents);
        //         bounds.Encapsulate(parent.InverseTransformPoint(min));
        //         bounds.Encapsulate(parent.InverseTransformPoint(max));
        //     }
        //     return bounds;
        // }

        public static Body ClosestBody(Body currentBody)
        {
            Body bestTarget = null;
            double closestDistanceSqr = Mathf.Infinity;
            foreach (Body body in Bodies)
            {
                if (currentBody == body) { continue; }
                Vector3d currentPosition = currentBody.bodyData.position;
                Vector3d directionToTarget = body.bodyData.position - currentPosition;
                double sqrToTarget = directionToTarget.sqrMagnitude;
                if (sqrToTarget < closestDistanceSqr)
                {
                    closestDistanceSqr = sqrToTarget;
                    bestTarget = body;
                }
            }
            return bestTarget;
        }

        public static double RaycastDistance(Body currentBody, Body closestBody)
        {
            if (closestBody == null) { return Mathf.Infinity; }
            Vector3 currentPosition = (Vector3)currentBody.bodyData.position;
            Ray ray = new Ray(currentPosition, (Vector3)closestBody.bodyData.position - currentPosition);
            RaycastHit hit;
            if (closestBody.GetComponentInChildren<Collider>().Raycast(ray, out hit, Mathf.Infinity))
            {
                return (double)hit.distance;
            }
            return Mathf.Infinity;
        }

        public void AddBody(Body body, Vector3d position, Vector3d velocity)
        {
            body.bodyData.position = position;

            if (body.highPhysics == false)
            {
                body.rigidbody.velocity = (Vector3)velocity;
            }
            else
            {
                body.bodyData.velocity = velocity;
            }
            bodies.Add(body);
            bodyData.Add(body.bodyData);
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
            bodyData.Remove(body.bodyData);
            bodies.Remove(body);
        }

        public void FindBodies()
        {
            bodies = FindObjectsOfType<Body>().ToList();
            for (int i = 0; i < bodies.Count; i++)
            {
                bodies[i].bodyData.index = i;
                bodyData.Add(bodies[i].bodyData);
            }
        }

        public static Body MainBody
        {
            get { return Instance.mainBody ? Instance.mainBody : null; }
            set { Instance.mainBody = value; }
        }

        public static List<Body> Bodies
        {
            get { return Instance.bodies; }
        }

        public static List<BodyData> BodyData
        {
            get { return Instance.bodyData; }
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

        public static Vector3d PositionFrame
        {
            get { return Instance.positionFrame; }
        }

        public static Vector3d VelocityFrame
        {
            get { return Instance.velocityFrame; }
        }
    }
}
