using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    [DefaultExecutionOrder(100)]
    public class PhysicsManager : MonoBehaviour
    {
        public static PhysicsManager Instance;
        [SerializeField] private Body _mainBody;
        [SerializeField] private float _deltaTime = 1f / 10;
        [SerializeField] private double _universeTime;
        [SerializeField] private float _timeScale = 1;
        [SerializeField] private int physicsRange = 1000;
        private List<Body> _bodies;
        [SerializeField] private List<BodyData> _bodyData;
        private int tightTimeScale;
        private float looseTimeScale;

        private void Awake()
        {
            Instance = this;
            Time.fixedDeltaTime = _deltaTime;
            FindBodies();
            FloatingVelocity();
            FloatingPosition();
        }

        private void FixedUpdate()
        {
            _timeScale = Mathf.Clamp(_timeScale, 1, 100);

            tightTimeScale = (int)_timeScale;
            looseTimeScale = 1 + _timeScale - tightTimeScale;

            Time.timeScale = looseTimeScale;

            _deltaTime = Time.fixedDeltaTime * tightTimeScale * looseTimeScale;

            _universeTime += _deltaTime;

            Simulate(Time.fixedDeltaTime, tightTimeScale);
        }

        private void Simulate(float deltaTime, int timeScale)
        {
            for (int i = 0; i < timeScale; i++)
            {
                // All body scripts running AddForce add to the acceleration before pertibation accelerations are added last

                // Has to happen first to multithread cause it's passed in
                _mainBody.bodyData.acceleration += Acceleration(_mainBody.bodyData.index, _mainBody.bodyData.position);
                for (int j = 0; j < _bodies.Count; j++)
                {
                    // SimulationState(j);
                    if (_mainBody == _bodies[j]) { continue; }

                    // Calculate acceleration
                    _bodies[j].bodyData.acceleration += Acceleration(j, _bodyData[j].position) - _mainBody.bodyData.acceleration;
                }
                _mainBody.bodyData.acceleration = Vector3d.zero;

                for (int k = 0; k < _bodies.Count; k++)
                {
                    // Apply acceleration
                    if (_bodies[k].rigidBody.isKinematic)
                    {
                        // Adds a bit of perterbated acceleration in integration
                        if (_mainBody != _bodies[k])
                        {
                            var motion = IntegrateMotion(k, deltaTime, _bodies[k].bodyData.acceleration);
                            _bodyData[k].velocity += motion.velocity;
                            _bodyData[k].position += motion.position;
                        }

                        _bodies[k].rigidBody.MovePosition((Vector3)_bodyData[k].position);
                        _bodies[k].rigidBody.MoveRotation(IntegrateRotatation(_bodies[k].rigidBody.rotation, _bodyData[k].angularVelocity, deltaTime));
                    }
                    else
                    {
                        _bodies[k].rigidBody.AddForce((Vector3)_bodies[k].bodyData.acceleration, ForceMode.Acceleration);

                        // Sync between rigidbody and body
                        _bodyData[k].position = (Vector3d)_bodies[k].rigidBody.position;
                        _bodyData[k].velocity = (Vector3d)_bodies[k].rigidBody.velocity;
                        _bodyData[k].angularVelocity = _bodies[k].rigidBody.angularVelocity;
                    }

                    if (_bodies[k].scaledTransform)
                    {
                        _bodies[k].scaledTransform.SetPositionAndRotation(_bodies[k].rigidBody.position * Constant.INVERSE_SCALE, _bodies[k].rigidBody.rotation);
                    }
                }
            }
        }

        // private void SimulationState(int index)
        // {
        //     if (_bodies[index].celestial) { return; }

        //     if (_timeScale < 2)
        //     {
        //         if ((_mainBody.bodyData.position - _bodies[index].bodyData.position).magnitude < physicsRange)
        //         {
        //             if (_bodies[index].rb.isKinematic)
        //             {
        //                 _bodies[index].Collision(true);
        //             }
        //         }
        //         else
        //         {
        //             if (!_bodies[index].rb.isKinematic)
        //             {
        //                 _bodies[index].Collision(false);
        //             }
        //         }
        //     }
        //     else
        //     {
        //         if (!_bodies[index].rb.isKinematic)
        //         {
        //             _bodies[index].Collision(false);
        //         }
        //     }
        // }

        // private void ApplyForces()
        // {

        // }

        private Vector3d Acceleration(int index, Vector3d position)
        {
            var acceleration = Vector3d.zero;
            for (int i = 0; i < _bodies.Count; i++)
            {
                if (i == index) { continue; }
                if (_bodyData[i].mass < 1e9) { continue; }
                var r1 = _bodyData[i].position - position;
                if (r1.magnitude == 0) { continue; }
                acceleration += r1.normalized * Constant.G * _bodyData[i].mass / r1.sqrMagnitude;
            }

            //acceleration += (0.5f * _bodyData[index].atmosphereicDesity * (_bodyData[index].airSpeed * _bodyData[index].airSpeed) 
            //* _bodyData[index].dragCoefficent * _bodyData[index].crossSectionalArea) / _bodyData[index].mass

            //acceleration += (0.5f * _bodyData[index].atmosphereicDesity * (_bodyData[index].airSpeed * _bodyData[index].airSpeed) * _bodyData[index].liftCoefficent 
            //* _bodyData[index].wingCrossSectionalArea) / _bodyData[index].mass

            return acceleration;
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

        private void FindBodies()
        {
            _bodies = FindObjectsOfType<Body>().ToList();
            for (int i = 0; i < _bodies.Count; i++)
            {
                _bodies[i].rigidBody = _bodies[i].GetComponent<Rigidbody>();
                _bodies[i].bodyData.index = i;
                _bodyData.Add(_bodies[i].bodyData);
                _bodies[i].Collision(false);
            }

            _mainBody.rigidBody.solverVelocityIterations = 128;
        }

        public void FloatingVelocity()
        {
            var relitiveVelocity = _mainBody.rigidBody.isKinematic ? _mainBody.bodyData.velocity : (Vector3d)_mainBody.rigidBody.velocity;

            if (relitiveVelocity.magnitude > 0)
            {
                for (int i = 0; i < _bodies.Count; i++)
                {
                    if (_bodies[i].rigidBody.isKinematic)
                    {
                        _bodies[i].bodyData.velocity -= relitiveVelocity;
                    }
                    else
                    {
                        _bodies[i].rigidBody.velocity -= (Vector3)relitiveVelocity;
                    }
                }
            }
        }

        public void FloatingPosition()
        {
            var relitivePosition = _mainBody.rigidBody.position;

            if (relitivePosition.magnitude > 0)
            {
                for (int i = 0; i < _bodies.Count; i++)
                {
                    _bodies[i].bodyData.position = (Vector3d)(_bodies[i].rigidBody.position - relitivePosition);
                    _bodies[i].rigidBody.position = _bodies[i].rigidBody.position - relitivePosition;
                }
            }
        }

        public void RemoveBody(Body body)
        {
            _bodyData.Remove(body.bodyData);
            _bodies.Remove(body);
        }

        public void AddBody(Body body)
        {
            body.rigidBody = body.GetComponent<Rigidbody>();
            _bodies.Add(body);
            _bodyData.Add(body.bodyData);
            body.Collision(false);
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

        public static float timeScale
        {
            get { return Instance._timeScale; }
        }
    }
}