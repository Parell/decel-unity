using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    [DefaultExecutionOrder(-10)]
    public class PhysicsManager : MonoBehaviour
    {
        public static PhysicsManager Instance;
        [SerializeField] private Body _mainBody;
        [SerializeField] private double _universeTime;
        [SerializeField] private float _deltaTime;
        [SerializeField] private float _timeScale;
        [SerializeField] private float _physicsRange;
        private int tightTimeScale;
        private float looseTimeScale;
        private List<Body> _bodies;
        [SerializeField] private List<BodyData> _bodyData;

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
            _deltaTime = Time.fixedDeltaTime * _timeScale;
            _universeTime += _deltaTime;

            Simulate(Time.fixedDeltaTime);
        }

        private void Simulate(float fixedDeltaTime)
        {
            if (_timeScale == 1)
            {
                if (_mainBody.rigidbody.isKinematic)
                {
                    _mainBody.Collision(true);
                }
            }
            else
            {
                if (!_mainBody.rigidbody.isKinematic)
                {
                    _mainBody.Collision(false);
                }
            }

            for (int i = 0; i < _bodies.Count; i++)
            {
                if (_bodies[i] == _mainBody || _bodies[i].celestial) { continue; }

                if ((_mainBody.bodyData.position - _bodyData[i].position).magnitude > _physicsRange)
                {
                    if (!_bodies[i].rigidbody.isKinematic)
                    {
                        _bodies[i].Collision(false);
                    }
                }
                else
                {
                    if (_timeScale > 1) { _timeScale = 1; }

                    if (_bodies[i].rigidbody.isKinematic)
                    {
                        _bodies[i].Collision(true);
                    }
                }
            }

            for (int k = 0; k < tightTimeScale; k++)
            {
                _mainBody.bodyData.acceleration = Acceleration(_mainBody.bodyData.index, _mainBody.bodyData.position);

                if (_mainBody.rigidbody.isKinematic)
                {
                }
                else
                {
                    _mainBody.bodyData.position = (Vector3d)(_mainBody.rigidbody.position + _mainBody.rigidbody.velocity * fixedDeltaTime + (0.5f * (Vector3)_mainBody.bodyData.acceleration * (fixedDeltaTime * fixedDeltaTime)));
                    _mainBody.bodyData.velocity = (Vector3d)(_mainBody.rigidbody.velocity + (0.5f * (Vector3)_mainBody.bodyData.acceleration * (fixedDeltaTime * fixedDeltaTime)));
                    _mainBody.bodyData.angularVelocity = _mainBody.rigidbody.angularVelocity;
                }

                for (int j = 0; j < _bodies.Count; j++)
                {
                    if (_bodies[j].scaledTransform)
                    {
                        _bodies[j].scaledTransform.SetPositionAndRotation((Vector3)_bodies[j].bodyData.position * Constant.INVERSE_SCALE, _bodies[j].scaledTransform.rotation);
                    }

                    if (_bodies[j] == _mainBody) { continue; }

                    _bodyData[j].acceleration = Acceleration(j, _bodyData[j].position) - _mainBody.bodyData.acceleration;

                    if (_bodies[j].rigidbody.isKinematic)
                    {
                        var nextMotion = IntegrateMotion(j, _bodyData[j].acceleration, fixedDeltaTime);
                        _bodyData[j].velocity += nextMotion.velocity;
                        _bodyData[j].position += nextMotion.position;
                        // Backwards Euler
                        // _bodyData[j].velocity += _bodyData[j].acceleration * fixedDeltaTime;
                        // _bodyData[j].position += _bodyData[j].velocity * fixedDeltaTime;
                        _bodies[j].rigidbody.MovePosition((Vector3)_bodyData[j].position);

                        var nextRotation = IntegrateRotatation(_bodies[j].rigidbody.rotation, _bodyData[j].angularVelocity, fixedDeltaTime);
                        _bodies[j].rigidbody.MoveRotation(nextRotation);
                    }
                    else
                    {
                        _bodies[j].rigidbody.AddForce((Vector3)_bodyData[j].acceleration);

                        _bodyData[j].position = (Vector3d)(_bodies[j].rigidbody.position + _bodies[j].rigidbody.velocity * fixedDeltaTime + (0.5f * (Vector3)_bodyData[j].acceleration * (fixedDeltaTime * fixedDeltaTime)));
                        _bodyData[j].velocity = (Vector3d)(_bodies[j].rigidbody.velocity + (0.5f * (Vector3)_bodyData[j].acceleration * (fixedDeltaTime * fixedDeltaTime)));
                        _bodyData[j].angularVelocity = _bodies[j].rigidbody.angularVelocity;
                    }

                }
            }

            Physics.Simulate(fixedDeltaTime);
        }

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

        private (Vector3d position, Vector3d velocity) IntegrateMotion(int index, Vector3d acceleration, float deltaTime)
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

        public void FindBodies()
        {
            _bodyData.Clear();
            _bodies = FindObjectsOfType<Body>().ToList();
            for (int i = 0; i < _bodies.Count; i++)
            {
                _bodies[i].rigidbody = _bodies[i].GetComponent<Rigidbody>();
                _bodies[i].bodyData.index = i;
                _bodyData.Add(_bodies[i].bodyData);
                _bodies[i].Collision(false);
            }

            _mainBody.rigidbody.solverVelocityIterations = 128;
        }

        public void FloatingVelocity()
        {
            var relitiveVelocity = _mainBody.rigidbody.isKinematic ? _mainBody.bodyData.velocity : (Vector3d)_mainBody.rigidbody.velocity;

            if (relitiveVelocity.magnitude > 100)
            {
                for (int i = 0; i < _bodies.Count; i++)
                {
                    if (_bodies[i].rigidbody.isKinematic)
                    {
                        _bodies[i].bodyData.velocity -= relitiveVelocity;
                    }
                    else
                    {
                        _bodies[i].rigidbody.velocity -= (Vector3)relitiveVelocity;
                    }
                }
            }
        }

        public void FloatingPosition()
        {
            var relitivePosition = _mainBody.rigidbody.position;

            if (relitivePosition.magnitude > 1000)
            {
                for (int i = 0; i < _bodies.Count; i++)
                {
                    _bodies[i].bodyData.position = (Vector3d)(_bodies[i].rigidbody.position - relitivePosition);
                    _bodies[i].rigidbody.position = _bodies[i].rigidbody.position - relitivePosition;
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
            body.rigidbody = body.GetComponent<Rigidbody>();
            _bodies.Add(body);
            _bodyData.Add(body.bodyData);
            body.bodyData.index = _bodies.IndexOf(body);
            body.Collision(false);
        }

        [ContextMenu("Center")]
        private void MainBodyToCenter()
        {
            FindBodies();
            FloatingPosition();
            _bodyData.Clear();
        }
    }
}