using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    public class PhysicsManager : MonoBehaviour
    {
        public static PhysicsManager Instance;
        [SerializeField] private Body _mainBody;
        [SerializeField] private float _deltaTime = 1f / 10;
        [SerializeField] private double _universeTime;
        [SerializeField] private float timeScale = 1;
        private List<Body> _bodies;
        [SerializeField] private List<BodyData> _bodyData;
        [SerializeField] private bool physicsState;
        [SerializeField] private int physicsRange = 1000;
        private int tightTimeScale;
        private float looseTimeScale;
        private bool hasInitalized;

        private void Awake()
        {
            Instance = this;
            Time.fixedDeltaTime = _deltaTime;
            FindBodies();
        }

        private void FixedUpdate()
        {
            if (!hasInitalized)
            {
                VelociyShift();
                PositionShift();
                hasInitalized = true;
            }

            timeScale = Mathf.Clamp(timeScale, 1, 100);

            tightTimeScale = (int)timeScale;
            looseTimeScale = 1 + timeScale - tightTimeScale;

            Time.timeScale = looseTimeScale;

            _deltaTime = Time.fixedDeltaTime * tightTimeScale * looseTimeScale;

            _universeTime += _deltaTime;

            Simulate(Time.fixedDeltaTime, tightTimeScale);
        }

        private void PhysicsState(int index)
        {
            if (!physicsState) { return; }

            if ((mainBody.bodyData.position - bodies[index].bodyData.position).magnitude < physicsRange)
            {
                if (bodies[index].isKinematic && !_bodies[index].celestial)
                {
                    bodies[index].Collision(true);
                }

                // if (bodies[index].bodyData.canLand)
                // {
                //     bodies[index].bodyData.landed = false;
                //     var position = bodies[index].bodyData.referenceBody.bodyData.position - bodies[index].bodyData.position;
                //     var radius = Mathd.Sqrt(position.x * position.x + position.y * position.y + position.z * position.z);
                //     var longitude = Mathd.Acos(position.z / radius);
                //     var latitude = position.y * Mathd.Acos(position.x / Mathd.Sqrt(position.x * position.x + position.y * position.y));
                //     bodies[index].bodyData.coordinates = new Vector3d(longitude, latitude, radius);
                // }
            }
            else
            {
                if (!bodies[index].isKinematic)
                {
                    bodies[index].Collision(false);
                }

                // if (bodies[index].bodyData.canLand)
                // {
                //     bodies[index].bodyData.landed = true;
                //     var coordinates = bodies[index].bodyData.coordinates;
                //     var x = coordinates.z * Mathd.Sin(coordinates.x) * Mathd.Cos(coordinates.y);
                //     var y = coordinates.z * Mathd.Sin(coordinates.x) * Mathd.Sin(coordinates.y);
                //     var z = coordinates.z * Mathd.Cos(coordinates.x);
                //     bodies[index].bodyData.position = new Vector3d(x, y, z) + bodies[index].bodyData.referenceBody.bodyData.position;
                // }
            }
        }

        private void Simulate(float deltaTime, int timeScale)
        {
            Physics.Simulate(deltaTime);

            for (int i = 0; i < timeScale; i++)
            {
                _mainBody.bodyData.acceleration += Acceleration(_mainBody.bodyData.index, _mainBody.bodyData.position);

                for (int j = 0; j < _bodies.Count; j++)
                {
                    PhysicsState(j);

                    if (!_bodies[j].isKinematic)
                    {
                        _bodyData[j].angularVelocity = _bodies[j].rigidbody.angularVelocity;
                    }

                    if (_bodies[j] == _mainBody) { continue; }

                    var acceleration = Acceleration(j, _bodyData[j].position) - _mainBody.bodyData.acceleration;
                    _bodyData[j].acceleration = acceleration;

                    if (!_bodies[j].isKinematic)
                    {
                        _bodies[j].rigidbody.AddForce((Vector3)acceleration, ForceMode.Acceleration);
                        _bodyData[j].position = (Vector3d)_bodies[j].rigidbody.position;
                        _bodyData[j].velocity = (Vector3d)_bodies[j].rigidbody.velocity;
                    }
                    else
                    {
                        var next = IntegrateMotion(j, deltaTime, acceleration);
                        _bodyData[j].position += next.position;
                        _bodyData[j].velocity += next.velocity;

                        _bodies[j].rigidbody.MovePosition((Vector3)_bodyData[j].position);
                        _bodies[j].rigidbody.MoveRotation(IntegrateRotatation(_bodies[j].rigidbody.rotation, _bodyData[j].angularVelocity, deltaTime));
                    }

                    if (bodies[j].scaledTransform)
                    {
                        bodies[j].scaledTransform.SetPositionAndRotation(bodies[j].rigidbody.position * Constant.INVERSE_SCALE, bodies[j].rigidbody.rotation);
                    }
                }
                _mainBody.bodyData.acceleration = Vector3d.zero;
            }
        }

        private Vector3d Acceleration(int index, Vector3d position)
        {
            Vector3d gravity = Vector3d.zero;
            for (int i = 0; i < _bodies.Count; i++)
            {
                if (i == index) { continue; }
                if (_bodyData[i].mass < 1e9) { continue; }
                Vector3d r1 = _bodyData[i].position - position;
                if (r1.magnitude == 0) { continue; }
                gravity += r1.normalized * Constant.G * _bodyData[i].mass / r1.sqrMagnitude;
            }
            return gravity;
        }

        private (Vector3d position, Vector3d velocity) IntegrateMotion(int index, float deltaTime, Vector3d acceleration)
        {
            Vector3d Velocity(Vector3d position, float deltaTime)
            {
                return _bodyData[index].velocity + (Acceleration(index, position) * deltaTime);
            }

            Vector3d NextAcceleration(Vector3d acceleration, Vector3d velocity, float deltaTime)
            {
                return acceleration + (Acceleration(index, _bodyData[index].position + (velocity * deltaTime)) * deltaTime);
            }

            Vector3d k1, k2, k3, k4, position, velocity;
            {
                k1 = NextAcceleration(acceleration, _bodyData[index].velocity, 0);
                k2 = NextAcceleration(acceleration, _bodyData[index].velocity + (deltaTime * 0.5f * k1), deltaTime * 0.5f);
                k3 = NextAcceleration(acceleration, _bodyData[index].velocity + (deltaTime * 0.5f * k2), deltaTime * 0.5f);
                k4 = NextAcceleration(acceleration, _bodyData[index].velocity + (deltaTime * -k3), deltaTime);
                velocity = deltaTime / 6 * (k1 + (2 * k2) + (2 * k3) + k4);
                k1 = Velocity(_bodyData[index].position, 0);
                k2 = Velocity(_bodyData[index].position + (deltaTime * 0.5f * k1), deltaTime * 0.5f);
                k3 = Velocity(_bodyData[index].position + (deltaTime * 0.5f * k2), deltaTime * 0.5f);
                k4 = Velocity(_bodyData[index].position + (deltaTime * -k3), deltaTime);
                position = deltaTime / 6 * (k1 + (2 * k2) + (2 * k3) + k4);
                return (position, velocity);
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

        public void VelociyShift()
        {
            var relitiveVelocity = mainBody.isKinematic ? mainBody.bodyData.velocity : (Vector3d)mainBody.rigidbody.velocity;

            if (relitiveVelocity.magnitude > 0)
            {
                for (int i = 0; i < bodies.Count; i++)
                {
                    if (i == mainBody.bodyData.index) { continue; }
                    if (bodies[i].isKinematic)
                    {
                        bodies[i].bodyData.velocity -= relitiveVelocity;
                    }
                    else
                    {
                        bodies[i].rigidbody.velocity -= (Vector3)relitiveVelocity;
                    }
                }

                mainBody.rigidbody.velocity = Vector3.zero;
                mainBody.bodyData.velocity = Vector3d.zero;
            }
        }

        public void PositionShift()
        {
            var relitivePosition = mainBody.rigidbody.position;

            if (relitivePosition.magnitude > 0)
            {
                for (int i = 0; i < bodies.Count; i++)
                {
                    if (i == mainBody.bodyData.index) { continue; }

                    bodies[i].bodyData.position = (Vector3d)(bodies[i].rigidbody.position - relitivePosition);
                    bodies[i].rigidbody.MovePosition(bodies[i].rigidbody.position - relitivePosition);
                }

                mainBody.bodyData.position = Vector3d.zero;
                mainBody.rigidbody.MovePosition(Vector3.zero);
            }
        }

        private void FindBodies()
        {
            _bodies = FindObjectsOfType<Body>().ToList();
            for (int i = 0; i < _bodies.Count; i++)
            {
                _bodies[i].bodyData.index = i;
                _bodyData.Add(_bodies[i].bodyData);
            }
        }

        public Body ClosestBody(Body currentBody)
        {
            Body bestTarget = null;
            double closestDistanceSqr = Mathf.Infinity;
            foreach (Body body in bodies)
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

        public double RaycastDistance(Body currentBody, Body closestBody)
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
            _bodyData.Remove(body.bodyData);
            bodies.Remove(body);
        }

        public void AddBody(Body body, Vector3d position, Vector3d velocity)
        {
            body.bodyData.position = position;

            if (body.isKinematic)
            {
                body.bodyData.velocity = velocity;
            }
            else
            {
                body.rigidbody.velocity = (Vector3)velocity;
            }
            bodies.Add(body);
            _bodyData.Add(body.bodyData);
        }

        public static Body mainBody
        {
            get { return Instance._mainBody; }
            set { Instance._mainBody = value; }
        }

        public static List<Body> bodies
        {
            get { return Instance._bodies; }
        }

        public static List<BodyData> bodyData
        {
            get { return Instance._bodyData; }
        }

        public static double universeTime
        {
            get { return Instance._universeTime; }
        }

        public static float deltaTime
        {
            get { return Instance._deltaTime; }
        }
    }
}