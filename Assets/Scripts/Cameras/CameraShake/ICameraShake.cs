using UnityEngine;

namespace Decel
{
    public interface ICameraShake
    {
        public Displacement CurrentDisplacement { get; }
        public bool IsFinished { get; }

        public void Initialize(Vector3 cameraPosition, Quaternion cameraRotation);
        public void Update(float deltaTime, Vector3 cameraPosition, Quaternion cameraRotation);
    }
}
