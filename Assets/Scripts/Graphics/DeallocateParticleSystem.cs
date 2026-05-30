using UnityEngine;

namespace Decel
{
    public class DeallocateParticleSystem : MonoBehaviour
    {
        private Body body;

        private void Start()
        {
            body = GetComponent<Body>();

            if (body == null)
            {
                Debug.LogWarning(name + ": DeallocateParticleSystem requires a Body for cleanup.");
            }
        }

        private void OnParticleSystemStopped()
        {
            if (PhysicsManager.Instance != null && body != null)
            {
                PhysicsManager.Instance.RemoveBody(body);
            }

            PoolManager.Deallocate(gameObject);
        }
    }
}
