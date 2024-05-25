using UnityEngine;

namespace Decel
{
    public class DeallocateParticleSystem : MonoBehaviour
    {
        private void OnParticleSystemStopped()
        {
            var body = GetComponent<Body>();
            PhysicsManager.Instance.RemoveBody(body);
            PoolManager.Deallocate(gameObject);
        }
    }
}
