using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    [DefaultExecutionOrder(-10)]
    public class PhysicsManager : MonoBehaviour
    {
        public static PhysicsManager Instance;
        [SerializeField] private Body _mainBody;
        [SerializeField] private float _deltaTime;
        [SerializeField] private float deltaTimeMultiplier;
        [SerializeField] private double _currentTime;
        [SerializeField] private float _timeScale;
        [SerializeField] private float _physicsRange;
        [SerializeField] private List<BodyData> _bodyData = new List<BodyData>();
        private List<Body> _bodies = new List<Body>();
        private int tightTimeScale;
        private float looseTimeScale;
        private int _timeScaleIndex = 1;
        private float[] _timeScales = { 0, 1, 5, 10, 20 };
        private bool oneInPhysicsRange;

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

        public static float deltaTime
        {
            get { return Instance._deltaTime; }
        }

        public static double currentTime
        {
            get { return Instance._currentTime; }
        }

        public static float physicsRange
        {
            get { return Instance._physicsRange; }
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
            FindAllBodies();
        }

        private void Start()
        {
            Instance = this;
            Time.fixedDeltaTime = _deltaTime;
            ResetVelocity();
            ResetPosition();
        }

        private void Update()
        {
            _timeScale = Mathf.Clamp(_timeScale, 0, 100);
            tightTimeScale = _timeScale < 1 ? 1 : (int)_timeScale;
            looseTimeScale = _timeScale < 1 ? _timeScale : 1 + _timeScale - tightTimeScale;
            Time.timeScale = looseTimeScale;

            TimeScales();
        }

        private void FixedUpdate()
        {
            UpdateStates();
            Simulate(Time.fixedDeltaTime);
        }

        private void UpdateStates()
        {
            oneInPhysicsRange = false;
            for (int j = 0; j < _bodies.Count; j++)
            {
                float distance;
                if (_bodies[j] == _mainBody || _bodyData[j].type == BodyType.Bullet) { continue; }

                if (_bodyData[j].type == BodyType.Celestial)
                {
                    distance = RaycastDistance(_mainBody.rigidbody.position, _bodies[j]);
                }
                else
                {
                    distance = (_mainBody.rigidbody.position - _bodies[j].rigidbody.position).magnitude;
                }

                if (distance <= _physicsRange)
                {
                    oneInPhysicsRange = true;

                    if (_bodies[j].rigidbody.isKinematic && !_bodies[j].bodyData.forceKinematic)
                    {
                        _bodies[j].Collisions(true);
                    }
                }
                else
                {
                    if (!_bodies[j].rigidbody.isKinematic && !_bodies[j].bodyData.forceKinematic)
                    {
                        _bodies[j].Collisions(false);
                    }
                }
            }

            if (oneInPhysicsRange)
            {
                // if (_mainBody.bodyData.localBody != null) // needs to check rotational velocity is small
                // {
                //     if (_timeScale > 1)
                //     {
                //         if (!_mainBody.rigidbody.isKinematic && !mainBody.bodyData.forceKinematic)
                //         {
                //             _mainBody.Collisions(false);
                //         }
                //     }
                //     else
                //     {
                //         if (_mainBody.rigidbody.isKinematic && !mainBody.bodyData.forceKinematic)
                //         {
                //             _mainBody.Collisions(true);
                //         }
                //     }
                // }
                // else
                // {
                if (_timeScale > 1)
                {
                    _timeScaleIndex = 1;
                    _timeScale = _timeScales[1];
                }

                if (_mainBody.rigidbody.isKinematic && !mainBody.bodyData.forceKinematic)
                {
                    _mainBody.Collisions(true);
                }
                // }
            }
            else
            {
                if (_timeScale > 1)
                {
                    if (!_mainBody.rigidbody.isKinematic && !mainBody.bodyData.forceKinematic)
                    {
                        _mainBody.Collisions(false);
                    }
                }
                else
                {
                    if (_mainBody.rigidbody.isKinematic && !mainBody.bodyData.forceKinematic)
                    {
                        _mainBody.Collisions(true);
                    }
                }
            }
        }

        private void Simulate(float fixedDeltaTime)
        {
            fixedDeltaTime /= deltaTimeMultiplier;

            for (int i = 0; i < tightTimeScale * deltaTimeMultiplier; i++)
            {
                _currentTime += fixedDeltaTime;

                for (int j = 0; j < _bodies.Count; j++)
                {
                    _bodyData[j].acceleration = Acceleration(j, _bodyData[j].position);
                }

                var offsetAcceleration = _mainBody.bodyData.acceleration;

                for (int k = 0; k < _bodies.Count; k++)
                {
                    _bodyData[k].acceleration -= offsetAcceleration;

                    if (_bodies[k].rigidbody.isKinematic)
                    {
                        if (!_bodyData[k].forceKinematic)
                        {
                            _bodyData[k].velocity += _bodyData[k].acceleration * fixedDeltaTime;
                            _bodyData[k].position += _bodyData[k].velocity * fixedDeltaTime;
                        }
                        else
                        {
                            var (position, velocity) = Integrate(k, _bodyData[k].acceleration, fixedDeltaTime);
                            _bodyData[k].velocity += velocity;
                            _bodyData[k].position += position;
                        }

                        _bodies[k].rigidbody.MoveRotation(IntegrateRotatation(_bodies[k].rigidbody.rotation, _bodyData[k].angularVelocity, fixedDeltaTime));
                        _bodies[k].rigidbody.MovePosition((Vector3)_bodyData[k].position);
                    }
                    else
                    {
                        _bodies[k].rigidbody.AddForce((Vector3)_bodyData[k].acceleration, ForceMode.Acceleration);

                        _bodyData[k].position = (Vector3d)(_bodies[k].rigidbody.position + _bodies[k].rigidbody.velocity * fixedDeltaTime);
                        _bodyData[k].velocity = (Vector3d)_bodies[k].rigidbody.velocity;
                        _bodyData[k].angularVelocity = _bodies[k].rigidbody.angularVelocity;
                    }

                    if (_bodies[k].scaledTransform)
                    {
                        _bodies[k].scaledTransform.SetPositionAndRotation((Vector3)_bodies[k].bodyData.position * Constant.INVERSE_SCALE, _bodies[k].rigidbody.rotation);
                    }
                }
            }

            Physics.Simulate(Time.fixedDeltaTime);
        }

        public Vector3d Acceleration(int index, Vector3d position)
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

        public (Vector3d position, Vector3d velocity) Integrate(int index, Vector3d acceleration, float deltaTime)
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
                velocity = deltaTime * 0.16666666666f * (k1 + (2 * k2) + (2 * k3) + k4);

                k1 = Velocity(_bodyData[index].position, 0);
                k2 = Velocity(_bodyData[index].position + (deltaTime * 0.5f * k1), deltaTime * 0.5f);
                k3 = Velocity(_bodyData[index].position + (deltaTime * 0.5f * k2), deltaTime * 0.5f);
                k4 = Velocity(_bodyData[index].position + (deltaTime * -k3), deltaTime);
                position = deltaTime * 0.16666666666f * (k1 + (2 * k2) + (2 * k3) + k4);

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

        public void TimeScales()
        {
            if (Input.GetKeyDown(KeyCode.X))
            {
                if (_timeScaleIndex != 0)
                {
                    _timeScaleIndex--;
                }
            }

            if (Input.GetKeyDown(KeyCode.C))
            {
                if (_timeScaleIndex != _timeScales.Length - 1)
                {
                    if (_timeScale == 1 && oneInPhysicsRange)
                    {
                        return;
                    }
                    _timeScaleIndex++;
                }
            }

            var maxDelta = 1 + Mathf.Abs(_timeScales[_timeScaleIndex] - _timeScale) * 2 * Time.unscaledDeltaTime;
            _timeScale = Mathf.MoveTowards(_timeScale, _timeScales[_timeScaleIndex], maxDelta);
        }

        public void ResetVelocity()
        {
            var offset = _mainBody.bodyData.velocity;

            if (offset.magnitude > 10)
            {
                for (int i = 0; i < _bodies.Count; i++)
                {
                    _bodyData[i].velocity -= offset;
                    _bodies[i].rigidbody.velocity -= (Vector3)offset;
                }
            }
        }

        public void ResetPosition()
        {
            var offset = _mainBody.bodyData.position;

            if (offset.magnitude > 1000)
            {
                for (int i = 0; i < _bodies.Count; i++)
                {
                    _bodyData[i].position -= offset;
                    _bodies[i].rigidbody.position -= (Vector3)offset;
                }
            }
        }

        public void FindAllBodies()
        {
            _bodies.Clear();
            _bodyData.Clear();
            _bodies = FindObjectsOfType<Body>().ToList();

            for (int i = 0; i < _bodies.Count; i++)
            {
                _bodies[i].bodyData.index = i;
                _bodyData.Add(_bodies[i].bodyData);
                _bodies[i].rigidbody = _bodies[i].GetComponent<Rigidbody>();
                _bodies[i].Collisions(false);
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
            body.Collisions(false);
            _bodies.Add(body);
            _bodyData.Add(body.bodyData);
            body.bodyData.index = _bodies.IndexOf(body);
        }

        public float RaycastDistance(Vector3 currentPosition, Body otherBody)
        {
            if (otherBody == null) { return Mathf.Infinity; }
            Ray ray = new Ray(currentPosition, (otherBody.rigidbody.position - currentPosition).normalized);
            RaycastHit hit;

            var collider = otherBody.GetComponentInChildren<Collider>();
            if (collider == null)
            {
                Debug.Log(otherBody.gameObject.GetInstanceID() + " has no collider");
                return Mathf.Infinity;
            }
            if (otherBody.GetComponentInChildren<Collider>().Raycast(ray, out hit, Mathf.Infinity))
            {
                return hit.distance;
            }
            return Mathf.Infinity;
        }

        public void SavePhysicsState()
        {
            timeScale = 0;

            var copyOfBodyData = new List<BodyData>();

            for (int i = 0; i < bodyData.Count; i++)
            {
                copyOfBodyData.Add(bodyData[i]);
            }

            //private string path => $"{Application.dataPath}/Data/Config.json";

            // Two options. Save and move positions of main objects and spawners, or two make a registry of objects in the world and spawn them in. 

            timeScale = timeScales[timeScaleIndex];
        }

        [ContextMenu("Center")]
        private void ResetToCenter()
        {
            FindAllBodies();
            ResetPosition();

            foreach (var body in _bodies)
            {
                body.rigidbody = null;
            }
            _bodies.Clear();
            _bodyData.Clear();
        }
    }
}