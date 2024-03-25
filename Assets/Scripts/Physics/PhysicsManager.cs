using System.Collections.Generic;
using Decel.UI;
using UnityEngine;

namespace Decel
{
    [DefaultExecutionOrder(-10)]
    public class PhysicsManager : MonoBehaviour
    {
        public static PhysicsManager Instance;
        [SerializeField] private Body _mainBody;
        [SerializeField] private float _deltaTime;
        [SerializeField] private double _universeTime;
        [SerializeField] private float _timeScale;
        [SerializeField] private float _physicsRange;
        [SerializeField] private List<BodyData> _bodyData;
        [SerializeField] private List<TrailRendererBody> _trailRendererBodies;
        private int tightTimeScale;
        private float looseTimeScale;
        private int _timeScaleIndex = 1;
        private float[] _timeScales = { 0, 1, 5, 10, 20, 100 };
        private bool atLeastOneInPhysicsRange;
        private List<Body> _bodies;
        private float[] _distances;

        public static Body mainBody
        {
            get { return Instance._mainBody; }
            set
            {
                Instance._mainBody = value;
                Instance.FloatingVelocity();
                Instance.FloatingPosition();
            }
        }

        public static List<Body> bodies
        {
            get { return Instance._bodies; }
        }

        public static List<BodyData> bodyData
        {
            get { return Instance._bodyData; }
        }

        public static float[] distances
        {
            get { return Instance._distances; }
        }

        public static double universeTime
        {
            get { return Instance._universeTime; }
        }

        public static float timeScale
        {
            get { return Instance._timeScale; }
            set { Instance._timeScale = value; }
        }

        public static int timeScaleIndex
        {
            get { return Instance._timeScaleIndex; }
            set { Instance._timeScaleIndex = value; }
        }

        public static float[] timeScales
        {
            get { return Instance._timeScales; }
            set { Instance._timeScales = value; }
        }

        private void Awake()
        {
            Instance = this;
            Time.fixedDeltaTime = _deltaTime;
            FindBodies();
            FloatingVelocity();
            FloatingPosition();
        }

        private void OnDestroy()
        {
            Time.timeScale = 1;
        }

        private void Update()
        {
            TimeScales();
            _timeScale = Mathf.Clamp(_timeScale, 0, 100);
            tightTimeScale = _timeScale < 1 ? 1 : (int)_timeScale;
            looseTimeScale = _timeScale < 1 ? _timeScale : 1 + _timeScale - tightTimeScale;
            Time.timeScale = looseTimeScale;
        }

        private void TimeScales()
        {
            if (Input.GetKeyDown(KeyCode.Slash))
            {
                _timeScaleIndex = 1;
                _timeScale = _timeScales[1];
            }

            if (Input.GetKeyDown(KeyCode.Comma))
            {
                if (_timeScaleIndex != 0)
                {
                    _timeScaleIndex--;
                }
            }

            if (Input.GetKeyDown(KeyCode.Period))
            {
                if (_timeScaleIndex != timeScales.Length - 1)
                {
                    if (_timeScale == 1 && atLeastOneInPhysicsRange)
                    {
                        return;
                    }
                    _timeScaleIndex++;
                }
            }

            _timeScale = Mathf.MoveTowards(_timeScale, timeScales[_timeScaleIndex], Time.unscaledDeltaTime * (Mathf.Sqrt(Mathf.Pow(timeScales[_timeScaleIndex] - _timeScale, 2)) + 1) * 2);
        }

        private void FixedUpdate()
        {
            _universeTime += Time.fixedDeltaTime;

            Simulate(Time.fixedDeltaTime);
        }

        private void UpdateState()
        {
            _distances = new float[_bodies.Count];

            for (int i = 0; i < _bodies.Count; i++)
            {
                if (_bodies[i] == _mainBody || _bodies[i].bodyType == BodyType.Bullet) { continue; }

                distances[i] = RaycastDistance(_mainBody, _bodies[i]);
            }

            atLeastOneInPhysicsRange = false;
            for (int j = 0; j < _bodies.Count; j++)
            {
                if (_bodies[j] == _mainBody || _bodies[j].bodyType == BodyType.Bullet || distances[j] == 0) { continue; }
                if (distances[j] < _physicsRange)
                {
                    atLeastOneInPhysicsRange = true;

                    if (_bodies[j].rigidbody.isKinematic && !_bodies[j].forceKinematic)
                    {
                        _bodies[j].Collision(true);
                    }
                }
                else
                {
                    if (!_bodies[j].rigidbody.isKinematic && !_bodies[j].forceKinematic)
                    {
                        _bodies[j].Collision(false);
                    }
                }
            }

            if (atLeastOneInPhysicsRange || _timeScale <= 1)
            {
                if (_timeScale > 1)
                {
                    _timeScaleIndex = 1;
                    _timeScale = _timeScales[1];
                }

                if (_mainBody.rigidbody.isKinematic)
                {
                    _mainBody.Collision(true);
                }
            }
            else if (!atLeastOneInPhysicsRange || _timeScale > 1)
            {
                if (!_mainBody.rigidbody.isKinematic)
                {
                    _mainBody.Collision(false);
                }
            }
        }

        private void Simulate(float fixedDeltaTime)
        {
            UpdateState();

            for (int k = 0; k < tightTimeScale; k++)
            {
                _mainBody.bodyData.acceleration = Acceleration(_mainBody.bodyData.index, _mainBody.bodyData.position);

                if (_mainBody.rigidbody.isKinematic)
                {
                    _mainBody.rigidbody.rotation = IntegrateRotatation(_mainBody.rigidbody.rotation, _mainBody.bodyData.angularVelocity, fixedDeltaTime);
                }

                for (int j = 0; j < _bodies.Count; j++)
                {
                    if (_bodies[j] != _mainBody)
                    {
                        _bodyData[j].acceleration = Acceleration(j, _bodyData[j].position) - _mainBody.bodyData.acceleration;

                        if (_bodies[j].rigidbody.isKinematic)
                        {
                            if (_bodies[j].lowQuality)
                            {
                                _bodyData[j].velocity += _bodyData[j].acceleration * fixedDeltaTime;
                                _bodyData[j].position += _bodyData[j].velocity * fixedDeltaTime;
                            }
                            else
                            {
                                var (position, velocity) = IntegrateMotion(j, _bodyData[j].acceleration, fixedDeltaTime);
                                _bodyData[j].velocity += velocity;
                                _bodyData[j].position += position;
                            }
                            _bodies[j].rigidbody.MovePosition((Vector3)_bodyData[j].position);

                            _bodies[j].rigidbody.rotation = IntegrateRotatation(_bodies[j].rigidbody.rotation, _bodyData[j].angularVelocity, fixedDeltaTime);
                        }
                        else
                        {
                            _bodies[j].rigidbody.AddForce((Vector3)_bodyData[j].acceleration);
                        }
                    }

                    if (!_bodies[j].rigidbody.isKinematic)
                    {
                        if (_bodies[j] == _mainBody) { continue; } // might be a fix testing needed

                        var predictedAcceleration = 0.5f * ((Vector3)_bodyData[j].acceleration + _bodyData[j].thrustAcceleration) * (fixedDeltaTime * fixedDeltaTime);

                        _bodyData[j].position = (Vector3d)(_bodies[j].rigidbody.position + _bodies[j].rigidbody.velocity * fixedDeltaTime + predictedAcceleration);
                        _bodyData[j].velocity = (Vector3d)(_bodies[j].rigidbody.velocity + predictedAcceleration);
                        _bodyData[j].angularVelocity = _bodies[j].rigidbody.angularVelocity;
                    }

                    if (_bodies[j].scaledTransform)
                    {
                        _bodies[j].scaledTransform.SetPositionAndRotation((Vector3)_bodies[j].bodyData.position * Constant.INVERSE_SCALE, _bodies[j].rigidbody.rotation);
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

        public void LoadState(Body[] bodies)
        {
            _timeScaleIndex = 0;
            _timeScale = 0;

            //make save data class holds all states

            // Remove everything
            // Add bodies to list
            _timeScaleIndex = 1;
        }

        public static Bounds FindBounds(Transform bodyTransform)
        {
            Transform parent = bodyTransform;

            Bounds bounds = new Bounds(parent.position, Vector3.zero);
            Renderer[] renderers = parent.GetComponentsInChildren<Renderer>();

            foreach (var renderer in renderers)
            {
                if (renderer.gameObject.activeSelf == false)
                {
                    continue;
                }

                Bounds nextBounds = renderer.bounds;
                Vector3 min = parent.TransformPoint(nextBounds.center - nextBounds.extents);
                Vector3 max = parent.TransformPoint(nextBounds.center + nextBounds.extents);
                bounds.Encapsulate(parent.InverseTransformPoint(min));
                bounds.Encapsulate(parent.InverseTransformPoint(max));
            }

            return bounds;
        }

        public void FloatingVelocity()
        {
            var relitiveVelocity = _mainBody.rigidbody.isKinematic ? _mainBody.bodyData.velocity : (Vector3d)_mainBody.rigidbody.velocity;

            if (relitiveVelocity.magnitude > 1)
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

                for (int j = 0; j < _trailRendererBodies.Count; j++)
                {
                    _trailRendererBodies[j].velocity -= (Vector3)relitiveVelocity;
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

                for (int j = 0; j < _trailRendererBodies.Count; j++)
                {
                    for (int k = 0; k < _trailRendererBodies[j].trailRenderer.positionCount; k++)
                    {
                        _trailRendererBodies[j].trailRenderer.SetPosition(k, _trailRendererBodies[j].trailRenderer.GetPosition(k) - relitivePosition);
                    }
                }
            }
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

        public void RemoveBody(Body body)
        {
            _bodyData.Remove(body.bodyData);
            _bodies.Remove(body);
        }

        public void AddBody(Body body)
        {
            body.rigidbody = body.GetComponent<Rigidbody>();
            body.Collision(false);
            _bodies.Add(body);
            _bodyData.Add(body.bodyData);
            body.bodyData.index = _bodies.IndexOf(body);
        }

        public float RaycastDistance(Body body, Body otherBody)
        {
            if (otherBody == null) { return Mathf.Infinity; }
            Vector3 currentPosition = body.rigidbody.position;
            Ray ray = new Ray(currentPosition, otherBody.rigidbody.position - currentPosition);
            RaycastHit hit;
            if (otherBody.GetComponentInChildren<Collider>().Raycast(ray, out hit, Mathf.Infinity))
            {
                return hit.distance;
            }
            return Mathf.Infinity;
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