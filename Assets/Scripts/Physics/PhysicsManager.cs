using System.Collections.Generic;
using System.Linq;
using Mirror;
using UnityEngine;

namespace Decel
{
    public class PhysicsManager : NetworkBehaviour
    {
        public static PhysicsManager Instance { get; private set; }
        [SerializeField] private Body mainBody;
        [SerializeField] private float deltaTime = 1f / 20f;
        [SerializeField] private float maximumDeltaTime = 1f / 2f;
        [SerializeField] private double time; //move to time manager?
        [SerializeField] private int timeScale = 1;
        [SerializeField] private double loosyTimeScale = 1;
        private int bodiesLength;
        private List<Body> bodies;
        [SerializeField] private BodyData[] bodyData;
        private List<bool> timeSkipResponses = new List<bool>();

        private void Awake()
        {
            Instance = this;
            Physics.autoSimulation = false;
            Time.timeScale = 1;
            Time.fixedDeltaTime = deltaTime;
            Time.maximumDeltaTime = maximumDeltaTime;
            Time.maximumParticleDeltaTime = maximumDeltaTime;
            FindBodies();
        }

        private void Update()
        {
            // for (int k = 0; k < bodiesLength; k++)
            // {
            //     if (bodies[k].scaledTransform != null)
            //     {
            //         Vector3 newPosition = (bodies[k].rb.position + (Vector3)OriginManager.LocalOrigin) * Constant.SCALE - (Vector3)OriginManager.ScaledOrigin;
            //         bodies[k].scaledTransform.SetPositionAndRotation(newPosition, bodies[k].rb.rotation);
            //     }
            // }

            if (Input.GetKeyUp(KeyCode.Space))
            {
                RequestTimeSkip(50);
            }
        }

        private void FixedUpdate()
        {
            Simulate(Time.fixedDeltaTime);
        }

        public void Simulate(float fixedDeltaTime)
        {
            //Physics.Simulate(fixedDeltaTime);

            //var loosyFixedDeltaTime = fixedDeltaTime * loosyTimeScale;

            // deltaTime = (float)loosyFixedDeltaTime * timeScale;
            // for (int i = 0; i < timeScale; i++)
            // {
            //     currentTime += loosyFixedDeltaTime;
            //     for (int j = 0; j < bodiesLength; j++)
            //     {
            //         IntegrationData integrationData = Integrate(j, bodyData, loosyFixedDeltaTime);
            //         bodyData[j].position += integrationData.position;
            //         bodyData[j].velocity += integrationData.velocity;
            //         bodyData[j].acceleration = integrationData.acceleration;
            //     }
            // }

            //for (int k = 0; k < bodiesLength; k++)
            //{
            // if (bodies[k].physicsMode == PhysicsModes.Low)
            // {
            //     bodyData[k].position = (Vector3d)bodies[k].rb.position;
            //     bodyData[k].velocity = bodies[k].rb.velocity;
            //     if (bodies[k].celestialBody == false)
            //     {
            //         bodyData[k].angularVelocity = bodies[k].rb.angularVelocity;
            //     }

            //     bodies[k].rb.AddForce(bodyData[k].acceleration, ForceMode.Acceleration);
            // }
            // else
            // {
            //     bodies[k].rb.MovePosition((Vector3)bodyData[k].position);
            //     bodies[k].rb.MoveRotation(IntegrateRotatation(bodies[k].rb.rotation, bodyData[k].angularVelocity, deltaTime));
            // }
            //}
        }

        private void RequestTimeSkip(double timeToSkipTo)
        {
            timeSkipResponses.Clear();
            CmdSendTimeSkipRequest(timeToSkipTo);
        }

        [Command(requiresAuthority = false)]
        private void CmdSendTimeSkipRequest(double timeToSkipTo)
        {
            RpcReceiveTimeSkipRequest(timeToSkipTo);
        }

        [ClientRpc]
        private void RpcReceiveTimeSkipRequest(double timeToSkipTo)
        {
            TimePrompt.Instance.timeSkipPrompt.SetActive(true);
            TimePrompt.Instance.RequestTimeSkipPrompt(timeToSkipTo);
        }

        [Command(requiresAuthority = false)]
        public void CmdSendTimeSkipResponse(bool clientResponse)
        {
            if (clientResponse == false)
            {
                RpcSendCancelTimeSkip();
            }
            else
            {
                timeSkipResponses.Add(clientResponse);
                if (timeSkipResponses.Count != NetworkServer.connections.Count) { return; }

                var response = true;
                for (int i = 0; i < timeSkipResponses.Count; i++)
                {
                    if (clientResponse == true) { response = true; }
                    else { response = false; }
                }

                if (response == true)
                {
                    RpcSendExexuteTimeSkip();
                }
            }
        }

        [ClientRpc]
        private void RpcSendCancelTimeSkip()
        {
            TimePrompt.Instance.timeSkipPrompt.SetActive(false);
            Debug.Log("Cancel");
        }

        [ClientRpc]
        private void RpcSendExexuteTimeSkip()
        {
            Debug.Log("Execute");
        }

        public static IntegrationData Integrate(int index, BodyData[] bodyData, float deltaTime)
        {
            Vector3d NextAcceleration(Vector3d position)
            {
                Vector3d gravityAcceleration = Vector3d.zero;
                for (int i = 0; i < bodyData.Length; i++)
                {
                    if (i == index) { continue; }
                    Vector3d r1 = bodyData[i].position - position;

                    if (bodyData[i].mascons.Length > 0)
                    {
                        for (int j = 0; j < bodyData[i].mascons.Length; j++)
                        {
                            double mass = bodyData[i].mascons[j].density * bodyData[i].mascons[j].volume;
                            Vector3d r = (Vector3d)bodyData[i].mascons[j].position + bodyData[i].position - position;
                            gravityAcceleration += r.normalized * Constant.G * mass / r.sqrMagnitude;
                        }
                    }
                    else
                    {
                        if (bodyData[i].mass < 1e9) { continue; }
                        if (r1.magnitude == 0) { continue; }
                        gravityAcceleration += r1.normalized * Constant.G * bodyData[i].mass / r1.sqrMagnitude;
                    }
                }
                return gravityAcceleration;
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
                k2 = Acceleration(previousAcceleration, bodyData[index].velocity + (deltaTime * 0.5f * k1), deltaTime * 0.5f);
                k3 = Acceleration(previousAcceleration, bodyData[index].velocity + (deltaTime * 0.5f * k2), deltaTime * 0.5f);
                k4 = Acceleration(previousAcceleration, bodyData[index].velocity + (deltaTime * -k3), deltaTime);
                velocity = deltaTime / 6 * (k1 + (2 * k2) + (2 * k3) + k4);
                k1 = Velocity(bodyData[index].position, 0);
                k2 = Velocity(bodyData[index].position + (deltaTime * 0.5f * k1), deltaTime * 0.5f);
                k3 = Velocity(bodyData[index].position + (deltaTime * 0.5f * k2), deltaTime * 0.5f);
                k4 = Velocity(bodyData[index].position + (deltaTime * -k3), deltaTime);
                position = deltaTime / 6 * (k1 + (2 * k2) + (2 * k3) + k4);
                return new IntegrationData(position, (Vector3)velocity, (Vector3)previousAcceleration);
            }
        }

        public static Quaternion IntegrateRotatation(Quaternion rotation, Vector3 angularVelocity, float deltaTime)
        {
            Vector3 deltaAngularVelocity = angularVelocity * deltaTime;
            float magnitude = deltaAngularVelocity.magnitude;
            if (magnitude < 1e-6f)
            {
                return rotation;
            }

            float half = 0.5f * magnitude;
            float sin = Mathf.Sin(half);
            float cos = Mathf.Cos(half);
            Quaternion quaternion = new Quaternion(deltaAngularVelocity.x * sin, deltaAngularVelocity.y * sin, deltaAngularVelocity.z * sin, magnitude * cos);

            quaternion *= rotation;
            quaternion.Normalize();
            return quaternion;
        }

        private void ManagePhysicsRange()
        {
            //if planet, high physics
            //if body not in range high physics
            //else low physics and if on ground and stopped then lock position

            //physics level diecides network position quality, if gun rotations are updated basically network lod.
        }

        // public static Bounds FindBounds(GameObject parentObject)
        // {
        //     List<MeshFilter> meshs = new List<MeshFilter>();
        //     meshs.AddRange(parentObject.GetComponentsInChildren<MeshFilter>());

        //     Debug.Log(meshs.Count);

        //     Bounds finalBounds = new Bounds();
        //     for (int i = 0; i < meshs.Count; i++)
        //     {
        //         var meshTransform = meshs[i].transform;
        //         var bounds = meshs[i].mesh.bounds;
        //         var size = bounds.size;
        //         size.x *= meshTransform.localScale.x;
        //         size.y *= meshTransform.localScale.y;
        //         size.z *= meshTransform.localScale.z;
        //         bounds.size = size + 2 * meshTransform.localPosition;
        //         finalBounds.Encapsulate(bounds);
        //     }
        //     Debug.Log(finalBounds.size);
        //     Debug.Log(finalBounds.extents);
        //     Debug.Log(finalBounds.center);
        //     return finalBounds;
        // }

        // match types: 1v1 duel

        // test connection

        // get spawn locations

        // get player ids

        // put objects in and out of low physics range

        // end game

        // manage time scale, check if player is manuvering (mouse triger, turning or in map screen) if so then stop time else if someone time warps and your not manuvering and not near a vessel time speeds up slowly to 2 times then 4...
        // lossy time scale is used to catch up players that are slightly behind "time scale initiator."

        // time scale initiator is the games true time.

        // public static GameStateManager instance;
        // [SerializeField] private double minPhysicsRange = 1000;
        // [SerializeField] private double distanceToNearestBody;
        // [SerializeField] private float lastResponseTime;
        // [SerializeField] private float responseMinTime = 10f;
        // [SerializeField] private bool missileInScene;

        // private void Start()
        // {
        //     instance = this;
        // }

        // public void InputHappened()
        // {
        //     lastResponseTime = 0f;

        //     if (missileInScene == false && PhysicsManager.MainBody.physicsMode == Body.PhysicsModes.High)
        //     {
        //         StartCoroutine(ToLowPhysics(true));
        //     }
        // }

        // private void FixedUpdate()
        // {
        //     Body closestBody = Body.ClosestBody(PhysicsManager.MainBody);
        //     distanceToNearestBody = Body.RaycastDistance(PhysicsManager.MainBody, closestBody);

        //     lastResponseTime += Time.deltaTime;

        //     missileInScene = FindObjectOfType<Missile>() != null ? true : false;

        //     if (missileInScene == true && PhysicsManager.MainBody.physicsMode == Body.PhysicsModes.High)
        //     {
        //         StartCoroutine(ToLowPhysics(true));
        //     }

        //     if (lastResponseTime > responseMinTime && PhysicsManager.MainBody.physicsMode == Body.PhysicsModes.Low
        //         && distanceToNearestBody > minPhysicsRange && missileInScene == false)
        //     {
        //         StartCoroutine(ToLowPhysics(false));
        //     }

        //     if (distanceToNearestBody < minPhysicsRange && PhysicsManager.MainBody.physicsMode == Body.PhysicsModes.High && missileInScene == false)
        //     {
        //         StartCoroutine(ToLowPhysics(true));
        //     }
        // }

        // public IEnumerator ToLowPhysics(bool state)
        // {
        //     yield return new WaitForFixedUpdate();

        //     if (state == true)
        //     {
        //         PhysicsManager.TimeScale = 1;

        //         foreach (Body body in PhysicsManager.Bodies)
        //         {
        //             body.PhysicsMode(Body.PhysicsModes.Low);
        //         }
        //     }
        //     else
        //     {
        //         foreach (Body body in PhysicsManager.Bodies)
        //         {
        //             body.PhysicsMode(Body.PhysicsModes.High);
        //         }
        //     }
        // }

        public void AddBody(Body body, Vector3d position, Vector3d velocity)
        {
            body.bodyData.position = position;

            if (body.physicsMode == PhysicsModes.Low)
            {
                body.rb.velocity = (Vector3)velocity;
            }
            else
            {
                body.bodyData.velocity = velocity;
            }
            bodies.Add(body);
            UpdateBodyData();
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
            UpdateBodyData();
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
            UpdateBodyData();
        }

        public void FindBodies()
        {
            bodies = FindObjectsOfType<Body>().ToList();
            UpdateBodyData();
        }

        public void UpdateBodyData()
        {
            bodiesLength = bodies.Count;
            bodyData = new BodyData[bodiesLength];
            for (int i = 0; i < bodiesLength; i++)
            {
                bodies[i].bodyData.index = i;
                bodyData[i] = bodies[i].bodyData;
            }
        }

        public static Bounds LocalBounds(Transform transform)
        {
            Transform parent = transform.Find("Visuals");
            Bounds bounds = new Bounds(parent.position, Vector3.zero);
            Renderer[] renderers = parent.GetComponentsInChildren<Renderer>();
            foreach (Renderer renderer in renderers)
            {
                if (renderer.gameObject.activeSelf == false) { continue; }
                Bounds nextBounds = renderer.bounds;
                Vector3 min = parent.TransformPoint(nextBounds.center - nextBounds.extents);
                Vector3 max = parent.TransformPoint(nextBounds.center + nextBounds.extents);
                bounds.Encapsulate(parent.InverseTransformPoint(min));
                bounds.Encapsulate(parent.InverseTransformPoint(max));
            }
            return bounds;
        }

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

        public static double MasconsTotalMass(BodyData bodyData)
        {
            if (bodyData.mascons.Length == 0) { return bodyData.mass; }
            double mass = 0;
            for (int i = 0; i < bodyData.mascons.Length; i++)
            {
                bodyData.mascons[i].volume = 4f / 3f * Mathf.PI * Mathf.Pow(bodyData.mascons[i].radius, 3f);
                mass += bodyData.mascons[i].density * bodyData.mascons[i].volume;
            }
            return mass;
        }

        public static double MassOfSphere(float surfaceGravity, float radius)
        {
            return surfaceGravity * (radius * radius) / Constant.G;
        }

        public static Body MainBody
        {
            get
            {
                if (Instance.mainBody == null)
                {
                    Debug.Log("Missing main body");
                    Instance.mainBody = NetworkClient.localPlayer.GetComponent<Body>();
                    return null;
                }
                return Instance.mainBody;
            }
            set
            {
                Instance.mainBody = value;
            }
        }

        public static int BodiesLength
        {
            get { return Instance.bodiesLength; }
        }

        public static List<Body> Bodies
        {
            get { return Instance.bodies; }
        }

        public static BodyData[] BodyData
        {
            get { return Instance.bodyData; }
        }

        public static double CurrentTime
        {
            get { return Instance.time; }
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

        public static double LoosyTimeScale
        {
            get { return Instance.loosyTimeScale; }
            set { Instance.loosyTimeScale = value; }
        }

        public struct IntegrationData
        {
            public Vector3d position;
            public Vector3 velocity;
            public Vector3 acceleration;

            public IntegrationData(Vector3d position, Vector3 velocity, Vector3 acceleration)
            {
                this.position = position;
                this.velocity = velocity;
                this.acceleration = acceleration;
            }
        }
    }
}