using UnityEngine;

namespace Decel
{
    public class Laser : MonoBehaviour
    {
        [SerializeField] private LineRenderer lineRenderer;
        [SerializeField] private LayerMask rayHitLayers = -1;
        private static RaycastHit[] raycastHits = new RaycastHit[1];

        public void FireSingleShot()
        {
            int hitCount = Physics.RaycastNonAlloc(
                origin: transform.position,
                direction: transform.forward,
                maxDistance: 10000,
                layerMask: rayHitLayers,
                results: raycastHits);

            lineRenderer.SetPosition(0, transform.position);
            lineRenderer.SetPosition(1, raycastHits[0].point);
        }
    }
}